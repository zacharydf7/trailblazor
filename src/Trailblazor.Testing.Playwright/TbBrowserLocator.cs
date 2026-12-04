using System.Text.Json;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>What the page did with the browser, and what the browser answers, while
/// <see cref="FakeBrowser.UseFakeBrowserAsync"/> stands in for it. Each member throws when the page has no fake
/// browser.</summary>
public sealed class TbBrowserLocator(ILocator document)
{
    /// <summary>The text the page copied to the clipboard, oldest first.</summary>
    public async Task<IReadOnlyList<string>> CopiedAsync() =>
        await document.EvaluateAsync<string[]?>("() => window.trailblazorFakeBrowser?.copied ?? null")
            ?? throw NotFaked();

    /// <summary>The files the page saved through the save dialog, oldest first, each with the kinds of file the dialog
    /// offered. A saved file keeps its name and bytes, but not the content type it was saved with.</summary>
    public Task<IReadOnlyList<SavedFile>> SavesAsync() => ReadSavesAsync("saves");

    /// <summary>The files the page saved in a folder the user picked in the folder dialog, oldest first.</summary>
    public Task<IReadOnlyList<SavedFile>> FolderSavesAsync() => ReadSavesAsync("folderSaves");

    /// <summary>Sets whether the user cancels the save dialog from now on, which they don't at the start. While they
    /// do, nothing is saved and the app is told the save was canceled.</summary>
    public Task SetCancelsSaveAsync(bool cancels) => SetAsync("cancelsSave", cancels);

    /// <summary>Sets the name of the folder the user picks in the folder dialog from now on, which is Exports at the
    /// start. Null makes the user cancel it.</summary>
    public Task SetFolderNameAsync(string? name) => SetAsync("folderName", name);

    /// <summary>Sets the color the user picks with the eyedropper from now on, as <c>#rrggbb</c>. Null, the value at
    /// the start, makes the user cancel it.</summary>
    public Task SetPickedColorAsync(string? color) => SetAsync("pickedColor", color);

    private async Task<IReadOnlyList<SavedFile>> ReadSavesAsync(string list)
    {
        var saves = await document.EvaluateAsync<string[][]?>(
            "(_, list) => window.trailblazorFakeBrowser?.[list] ?? null", list) ?? throw NotFaked();
        return [.. saves.Select(save => new SavedFile(save[0], Convert.FromBase64String(save[1]))
            {
                Types = JsonSerializer.Deserialize<SaveFileType[]>(save[2], JsonSerializerOptions.Web)!,
                ExcludeAcceptAll = save[3] == "true"
            })];
    }

    private async Task SetAsync(string answer, object? value)
    {
        var faked = await document.EvaluateAsync<bool>("""
            (_, [answer, value]) => {
                const fake = window.trailblazorFakeBrowser;
                if (fake) {
                    fake[answer] = value;
                }
                return fake !== undefined;
            }
            """, new object?[] { answer, value });
        if (!faked)
        {
            throw NotFaked();
        }
    }

    private static InvalidOperationException NotFaked() => new("This page has no fake browser; call "
        + "page.UseFakeBrowserAsync() before the page opens the app, or reload the page after.");
}
