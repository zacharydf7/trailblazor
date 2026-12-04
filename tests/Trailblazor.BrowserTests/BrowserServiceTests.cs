using System.Globalization;

namespace Trailblazor.BrowserTests;

public class BrowserServiceTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Notes = "Pack water and a map.";

    // Stands in for the browser's save dialog, which a test can't drive, and keeps what was written.
    private const string SavePicker = """
        failure => {
            window.saved = null;
            window.showSaveFilePicker = async options => {
                if (failure) {
                    throw new DOMException('', failure);
                }

                window.suggestedName = options.suggestedName;
                window.pickerOptions =
                    JSON.stringify({ types: options.types, exclude: options.excludeAcceptAllOption });
                const chunks = [];
                return {
                    createWritable: async () => new WritableStream({
                        write: chunk => { chunks.push(chunk); },
                        close: async () => { window.saved = await new Blob(chunks).text(); },
                    }),
                };
            };
        }
        """;

    // Stands in for the browser's folder dialog, and keeps each file written in the folder by name.
    private const string FolderPicker = """
        failure => {
            window.folder = {};
            window.showDirectoryPicker = async options => {
                if (failure) {
                    throw new DOMException('', failure);
                }

                window.folderMode = options.mode;
                return {
                    name: 'Exports',
                    getFileHandle: async (name, { create }) => ({
                        createWritable: async () => {
                            const chunks = [];
                            return new WritableStream({
                                write: chunk => { chunks.push(chunk); },
                                close: async () => { window.folder[name] = create && await new Blob(chunks).text(); },
                            });
                        },
                    }),
                };
            };
        }
        """;

    private static ILocator Button(IPage page, string name) => page.GetByRole(AriaRole.Button,
        new() { Name = name, Exact = true });

    private static ILocator Result(IPage page) => page.GetByTestId("result");

    // WebKit on Windows pastes from the system's clipboard rather than the one its own writes go to.
    [Theory]
    [InlineData("chromium")]
    [InlineData("firefox")]
    public async Task CopyText_ShouldPutTheTextOnTheClipboard_WhenCalledFromAClick(string browser)
    {
        // Only Chromium asks for permission; Firefox allows writing after a click.
        var page = await OpenAsync(browser, "/browser", browser == "chromium"
            ? new() { Permissions = ["clipboard-read", "clipboard-write"] } : null);

        await Button(page, "Copy").ClickAsync();
        await Expect(Result(page)).ToHaveTextAsync("copied True");
        var paste = page.GetByRole(AriaRole.Textbox, new() { Name = "Paste here" });
        await paste.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+V");

        await Expect(paste).ToHaveValueAsync(Notes);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CopyText_ShouldReturnFalse_WhenTheBrowserRefusesTheClipboard(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        await page.EvaluateAsync("""
            () => { navigator.clipboard.writeText = () => Promise.reject(new DOMException('', 'NotAllowedError')); }
            """);

        await Button(page, "Copy").ClickAsync();

        await Expect(Result(page)).ToHaveTextAsync("copied False");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Download_ShouldDownloadTheStreamUnderTheFileName_WhenCalled(string browser)
    {
        var page = await OpenAsync(browser, "/browser");

        var download = await page.RunAndWaitForDownloadAsync(() => Button(page, "Download").ClickAsync());

        Assert.Equal("notes.txt", download.SuggestedFilename);
        Assert.Equal(Notes, await File.ReadAllTextAsync(await download.PathAsync(),
            TestContext.Current.CancellationToken));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Save_ShouldWriteToTheChosenFile_WhenTheBrowserHasASaveDialog(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        await page.EvaluateAsync(SavePicker, null);

        await Button(page, "Save").ClickAsync();

        await Expect(Result(page)).ToHaveTextAsync("saved True");
        Assert.Equal(Notes, await page.EvaluateAsync<string>("window.saved"));
        Assert.Equal("notes.txt", await page.EvaluateAsync<string>("window.suggestedName"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Save_ShouldReturnFalse_WhenTheUserCancelsTheSaveDialog(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        await page.EvaluateAsync(SavePicker, "AbortError");

        await Button(page, "Save").ClickAsync();

        await Expect(Result(page)).ToHaveTextAsync("saved False");
    }

    [Theory]
    [InlineData("Save", """{"types":[{"accept":{"text/plain":[".txt"]}}],"exclude":false}""")]
    [InlineData("Save as UTF-8", """{"types":[{"accept":{"text/plain":[".txt"]}}],"exclude":false}""")]
    [InlineData("Save without an extension", """{"types":[],"exclude":false}""")]
    [InlineData("Save a spreadsheet",
        """{"types":[{"description":"Spreadsheet","accept":{"text/csv":[".csv"]}}],"exclude":true}""")]
    public async Task Save_ShouldOfferTheKindsOfFileInTheDialog_WhenGivenAContentTypeOrOptions(string button,
        string offered)
    {
        var page = await OpenAsync("chromium", "/browser");
        await page.EvaluateAsync(SavePicker, null);

        await Button(page, button).ClickAsync();

        await Expect(Result(page)).ToHaveTextAsync("saved True");
        Assert.Equal(offered, await page.EvaluateAsync<string>("window.pickerOptions"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PickFolder_ShouldSaveEachFileInTheFolder_WhenTheUserPicksOne(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        await page.EvaluateAsync(FolderPicker, null);

        await Button(page, "Save to a folder").ClickAsync();

        await Expect(Result(page)).ToHaveTextAsync("saved in Exports");
        Assert.Equal("""{"one.txt":"Day one","two.txt":"Day two"}""",
            await page.EvaluateAsync<string>("JSON.stringify(window.folder)"));
        Assert.Equal("readwrite", await page.EvaluateAsync<string>("window.folderMode"));
    }

    [Theory]
    [InlineData("chromium", "AbortError", true)]
    [InlineData("chromium", "delete window.showDirectoryPicker", false)]
    [InlineData("firefox", "", false)]
    [InlineData("webkit", "", false)]
    public async Task PickFolder_ShouldReturnNull_WhenTheUserCancelsOrTheBrowserCantOpenAFolderDialog(string browser,
        string setup, bool canPick)
    {
        var page = await OpenAsync(browser, "/browser");
        if (setup.StartsWith("delete", StringComparison.Ordinal))
        {
            await page.EvaluateAsync(setup);
        }
        else if (setup != "")
        {
            await page.EvaluateAsync(FolderPicker, setup);
        }

        await Button(page, "Save to a folder").ClickAsync();

        await Expect(Result(page)).ToHaveTextAsync($"can pick {canPick}, no folder");
    }

    [Fact]
    public async Task PickFolder_ShouldRefuseToSaveAFile_WhenGivenAPath()
    {
        var page = await OpenAsync("chromium", "/browser");
        await page.EvaluateAsync(FolderPicker, null);

        await Button(page, "Save a path to a folder").ClickAsync();

        await Expect(Result(page)).ToHaveTextAsync("not a file name");
        Assert.Equal("{}", await page.EvaluateAsync<string>("JSON.stringify(window.folder)"));
    }

    [Fact]
    public async Task PickFolder_ShouldThrow_WhenTheBrowserRefusesToOpenTheFolderDialog()
    {
        var page = await OpenAsync("chromium", "/browser");
        await page.EvaluateAsync(FolderPicker, "SecurityError");

        await Button(page, "Save to a folder").ClickAsync();

        await Expect(Result(page)).ToHaveTextAsync("folder refused");
    }

    [Theory]
    [InlineData("chromium", "delete window.showSaveFilePicker")]
    [InlineData("firefox", "delete window.showSaveFilePicker")]
    [InlineData("webkit", "delete window.showSaveFilePicker")]
    [InlineData("chromium", "SecurityError")]
    public async Task Save_ShouldDownloadTheFile_WhenTheBrowserCantOpenASaveDialog(string browser, string setup)
    {
        var page = await OpenAsync(browser, "/browser");
        await (setup.StartsWith("delete", StringComparison.Ordinal) ? page.EvaluateAsync(setup)
            : page.EvaluateAsync(SavePicker, setup));

        var download = await page.RunAndWaitForDownloadAsync(() => Button(page, "Save").ClickAsync());

        Assert.Equal("notes.txt", download.SuggestedFilename);
        await Expect(Result(page)).ToHaveTextAsync("saved True");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PickColor_ShouldReturnTheColor_WhenTheUserPicksOne(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        await page.EvaluateAsync("""
            () => { window.EyeDropper = class { open() { return Promise.resolve({ sRGBHex: '#336699' }); } }; }
            """);

        await Button(page, "Pick a color").ClickAsync();

        await Expect(Result(page)).ToHaveTextAsync("can pick True, picked #336699");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PickColor_ShouldReturnNull_WhenTheUserCancels(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        await page.EvaluateAsync("""
            () => {
                window.EyeDropper = class { open() { return Promise.reject(new DOMException('', 'AbortError')); } };
            }
            """);

        await Button(page, "Pick a color").ClickAsync();

        await Expect(Result(page)).ToHaveTextAsync("can pick True, picked nothing");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PickColor_ShouldReturnNull_WhenTheBrowserHasNoEyedropper(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        await page.EvaluateAsync("delete window.EyeDropper");

        await Button(page, "Pick a color").ClickAsync();

        await Expect(Result(page)).ToHaveTextAsync("can pick False, picked nothing");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollIntoView_ShouldBringTheElementIntoView_WhenCalled(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        var end = page.GetByText("The end", new() { Exact = true });
        await Expect(end).Not.ToBeInViewportAsync();

        await Button(page, "Scroll to the end").ClickAsync();

        await Expect(end).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollTo_ShouldBringTheMatchIntoViewAndSayWhetherOneMatched_WhenCalled(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        var note = page.GetByText("The note at the end", new() { Exact = true });

        await Button(page, "Scroll to nothing").ClickAsync();
        await Expect(page.GetByTestId("result")).ToHaveTextAsync("found False");
        await Button(page, "Scroll to the note").ClickAsync();

        await Expect(page.GetByTestId("result")).ToHaveTextAsync("found True");
        await Expect(note).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollToTop_ShouldTakeThePageBackToItsTop_WhenCalled(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        await Button(page, "Scroll to the end").ClickAsync();
        await Expect(page.GetByText("The end", new() { Exact = true })).ToBeInViewportAsync();

        await Button(page, "Back to the top").ClickAsync();

        await page.WaitForFunctionAsync("() => scrollY === 0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LockScroll_ShouldStopThePageScrollingUntilEveryLockIsDisposed_WhenCalled(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        var root = page.Locator("html");

        var result = page.GetByTestId("result");

        await Button(page, "Lock the page").ClickAsync();
        await Expect(result).ToHaveTextAsync("locks 1");
        await Button(page, "Lock the page").ClickAsync();
        await Expect(result).ToHaveTextAsync("locks 2");
        await Expect(root).ToHaveCSSAsync("overflow-y", "hidden");
        await Button(page, "Free the page").ClickAsync();
        await Expect(result).ToHaveTextAsync("locks 1");
        await Expect(root).ToHaveCSSAsync("overflow-y", "hidden");
        await Button(page, "Free the page").ClickAsync();
        await Expect(result).ToHaveTextAsync("locks 0");

        await Expect(root).ToHaveCSSAsync("overflow-y", "visible");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ObserveViewport_ShouldReportTheSize_WhenTheViewportIsResized(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        await Expect(page.GetByTestId("viewport")).ToHaveTextAsync("1280x720 Xl");

        await page.SetViewportSizeAsync(700, 500);

        await Expect(page.GetByTestId("viewport")).ToHaveTextAsync("700x500 Sm");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ObserveBreakpoint_ShouldChangeAtEachBreakpointToken_WhenTheViewportIsResized(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        var breakpoint = page.GetByTestId("breakpoint");
        var names = new[] { "sm", "md", "lg", "xl" };
        var widths = await page.EvaluateAsync<string[]>("""
            names => names.map(name =>
                getComputedStyle(document.documentElement).getPropertyValue(`--tb-breakpoint-${name}`))
            """, names);

        for (var index = 0; index < names.Length; index++)
        {
            var width = int.Parse(widths[index].Trim().TrimEnd('p', 'x'), CultureInfo.InvariantCulture);
            await page.SetViewportSizeAsync(width - 1, 600);
            await Expect(breakpoint).ToHaveTextAsync(((Breakpoint)index).ToString());
            await page.SetViewportSizeAsync(width, 600);
            await Expect(breakpoint).ToHaveTextAsync(((Breakpoint)index + 1).ToString());
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ObserveBreakpoint_ShouldReportOnce_WhenTheViewportCrossesSeveralBreakpointsAtOnce(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        var reports = page.GetByTestId("breakpoint-reports");
        await Expect(reports).ToHaveTextAsync("1");

        await page.SetViewportSizeAsync(400, 600);
        await Expect(page.GetByTestId("breakpoint")).ToHaveTextAsync("Xs");
        await page.SetViewportSizeAsync(500, 600);
        await Expect(page.GetByTestId("viewport")).ToHaveTextAsync("500x600 Xs");

        await Expect(reports).ToHaveTextAsync("2");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ObserveMediaQuery_ShouldReportWhetherItMatches_WhenTheViewportChangesShape(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        var portrait = page.GetByTestId("portrait");
        await Expect(portrait).ToHaveTextAsync("False");

        await page.SetViewportSizeAsync(500, 800);
        await Expect(portrait).ToHaveTextAsync("True");
        await page.SetViewportSizeAsync(800, 500);

        await Expect(portrait).ToHaveTextAsync("False");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Observe_ShouldStopReporting_WhenTheObservationIsDisposed(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        var errors = new List<string>();
        page.Console += (_, message) => { if (message.Type == "error") { errors.Add(message.Text); } };
        page.PageError += (_, error) => errors.Add(error);
        await Expect(page.GetByTestId("viewport")).ToHaveTextAsync("1280x720 Xl");

        await Button(page, "Stop observing").ClickAsync();
        await Expect(Result(page)).ToHaveTextAsync("stopped");
        await page.SetViewportSizeAsync(500, 700);
        await Expect(page.GetByTestId("viewport-control")).ToHaveTextAsync("500x700");

        await Expect(page.GetByTestId("viewport")).ToHaveTextAsync("1280x720 Xl");
        await Expect(page.GetByTestId("breakpoint")).ToHaveTextAsync("Xl");
        await Expect(page.GetByTestId("portrait")).ToHaveTextAsync("False");
        Assert.Empty(errors);
    }
}
