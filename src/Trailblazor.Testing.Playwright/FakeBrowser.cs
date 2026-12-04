using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>Stands in for the browser's clipboard, which Chromium writes to only with permission and other browsers
/// give a test no way to read back, and for its save dialog and eyedropper, which a test can't answer. A test reads
/// what the app copied and saved, and says how the user answers, with <c>page.Tb().Browser</c>, as a bUnit test does
/// with <c>FakeBrowserService</c>. Downloads still go through Playwright's own download events.</summary>
public static class FakeBrowser
{
    // What the page records lives in window.trailblazorFakeBrowser until the page loads again. A page that isn't
    // secure has no clipboard, so the fake gives it one.
    private const string Script = """
        (() => {
            const fake = window.trailblazorFakeBrowser =
                { copied: [], saves: [], cancelsSave: false, folderSaves: [], folderName: 'Exports',
                    pickedColor: null };
            if (!navigator.clipboard) {
                Object.defineProperty(navigator, 'clipboard', { value: {}, configurable: true });
            }
            navigator.clipboard.writeText = async text => { fake.copied.push(String(text)); };
            navigator.clipboard.write = async items => {
                for (const item of items) {
                    if (item.types.includes('text/plain')) {
                        fake.copied.push(await (await item.getType('text/plain')).text());
                    }
                }
            };
            // A save keeps its file's name, its bytes as base64 and what the dialog offered, for the test to read.
            const savedFile = (fileName, saves, offered) => ({
                kind: 'file',
                name: fileName,
                async createWritable() {
                    const chunks = [];
                    return new WritableStream({
                        write(chunk) { chunks.push(chunk); },
                        async close() {
                            let binary = '';
                            new Uint8Array(await new Blob(chunks).arrayBuffer())
                                .forEach(byte => { binary += String.fromCharCode(byte); });
                            saves.push([fileName, btoa(binary), ...offered]);
                        },
                    });
                },
            });
            window.showSaveFilePicker = async options => {
                if (fake.cancelsSave) {
                    throw new DOMException('The user canceled the save dialog.', 'AbortError');
                }
                const types = (options?.types ?? [])
                    .map(type => ({ description: type.description ?? '', accept: type.accept }));
                return savedFile(options?.suggestedName ?? '', fake.saves,
                    [JSON.stringify(types), String(options?.excludeAcceptAllOption === true)]);
            };
            window.showDirectoryPicker = async () => {
                if (fake.folderName === null) {
                    throw new DOMException('The user canceled the folder dialog.', 'AbortError');
                }
                return {
                    kind: 'directory',
                    name: fake.folderName,
                    async getFileHandle(fileName) { return savedFile(fileName, fake.folderSaves, ['[]', 'false']); },
                };
            };
            window.EyeDropper = class {
                async open() {
                    if (fake.pickedColor === null) {
                        throw new DOMException('The user canceled the eyedropper.', 'AbortError');
                    }
                    return { sRGBHex: fake.pickedColor };
                }
            };
        })();
        """;

    /// <summary>Replaces this page's clipboard, in every browser, with one that keeps the text the app copies for
    /// <see cref="TbBrowserLocator.CopiedAsync"/>, so copying needs no permission. It also gives every browser a save
    /// dialog that saves each file for <see cref="TbBrowserLocator.SavesAsync"/>, or cancels after
    /// <see cref="TbBrowserLocator.SetCancelsSaveAsync"/>, a folder dialog whose folder keeps each file for
    /// <see cref="TbBrowserLocator.FolderSavesAsync"/>, or cancels after
    /// <see cref="TbBrowserLocator.SetFolderNameAsync"/> sets the name to null, and an eyedropper that picks the color
    /// <see cref="TbBrowserLocator.SetPickedColorAsync"/> sets. Call it before the page opens the app, or reload the
    /// page after. What the page copied and saved, and the answers set, are forgotten when it loads again.</summary>
    public static Task UseFakeBrowserAsync(this IPage page) => InitScript.AddAsync(page, Script);

    // The text the press copied through the fake clipboard, or null when it copied nothing or the page has no fake.
    internal static async Task<string?> CopiedByAsync(ILocator element, Func<Task> press)
    {
        const string Copied = "() => window.trailblazorFakeBrowser?.copied ?? null";
        var before = await element.EvaluateAsync<string[]?>(Copied);
        await press();
        var after = await element.EvaluateAsync<string[]?>(Copied);
        return before is not null && after!.Length > before.Length ? after[^1] : null;
    }
}
