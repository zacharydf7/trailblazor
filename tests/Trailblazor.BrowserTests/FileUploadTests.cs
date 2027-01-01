using System.Text;
using Deque.AxeCore.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class FileUploadTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static FilePayload File(string name, string text = "trail", string type = "application/pdf") =>
        new() { Name = name, MimeType = type, Buffer = Encoding.UTF8.GetBytes(text) };

    private static ILocator Field(IPage page, string label) =>
        page.Locator(".tb-file-upload").Filter(new() { Has = page.GetByLabel(label, new() { Exact = true }) });

    public static TheoryData<string, string> BrowsersAndPickerKeys => new(
        from browser in AllBrowsers.Names from key in new[] { "Enter", "Space" } select (browser, key));

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldReturnWithTheListKept_WhenAnAppendingFieldRefusesTheWholeChoice(string browser)
    {
        var page = await OpenAsync(browser, "/examples/file-upload");
        var photos = page.Tb().FileUpload("Album photos");
        await photos.ChooseAsync(File("ridge.png", type: "image/png"), File("lake.png", type: "image/png"));

        await photos.ChooseAsync(File("camp.png", type: "image/png"), File("trail.png", type: "image/png"));

        Assert.Equal(["ridge.png", "lake.png"], await photos.FilesAsync());
        await Expect(Field(page, "Album photos").Locator("[data-part=rejected]"))
            .ToHaveTextAsync("Choose at most 3 files.");
    }

    // Reached with Tab from the top of the page, so the input has to be in the tab order, not only focusable.
    [Theory, MemberData(nameof(BrowsersAndPickerKeys))]
    public async Task Input_ShouldOpenTheBrowsersPicker_WhenTabbedToAndAKeyIsPressed(string browser, string key)
    {
        var page = await OpenAsync(browser, "/examples/file-upload");
        var input = page.Locator("main input[type=file]").First;
        await Expect(input).ToHaveAttributeAsync("data-ready", "");
        // Starts waiting before tabbing: Playwright's interception isn't awaited, and Enter opens on key down.
        var chooser = page.WaitForFileChooserAsync();

        for (var stop = 0; stop < 20 && !await input.EvaluateAsync<bool>("input => input === document.activeElement");
            stop++)
        {
            await page.Keyboard.PressAsync("Tab");
        }

        await Expect(input).ToBeFocusedAsync();
        await page.Keyboard.PressAsync(key);

        Assert.NotNull(await chooser);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Upload_ShouldSendTheFileThroughItsStream_WhenChosenOnTheServerOrInWebAssembly(string browser)
    {
        foreach (var mode in new[] { "", "?mode=webassembly" })
        {
            var page = await OpenAsync(browser, "/file-upload" + mode);
            var reports = page.Tb().FileUpload("Reports");

            await reports.ChooseAsync(File("day-one.pdf", new string('x', 40_000)));
            await reports.WaitForUploadsAsync();

            Assert.Equal(FileUploadStatus.Uploaded, await reports.StatusAsync("day-one.pdf"));
            await Expect(page.GetByTestId("sent")).ToHaveTextAsync("40000 bytes, day-one.pdf");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Append_ShouldKeepTheEarlierFilesReadable_WhenMoreAreChosen(string browser)
    {
        foreach (var mode in new[] { "", "?mode=webassembly" })
        {
            var page = await OpenAsync(browser, "/file-upload" + mode);
            var photos = page.Tb().FileUpload("Photos");

            await photos.ChooseAsync(File("ridge.jpg", new string('x', 100)));
            await photos.ChooseAsync(File("lake.jpg", new string('x', 200)));

            await Expect(page.GetByTestId("photos")).ToHaveTextAsync("ridge.jpg, lake.jpg");
            await Expect(page.GetByTestId("photos-read")).ToHaveTextAsync("300 bytes");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Folder_ShouldTakeEveryFileNamedByItsPath_WhenAFolderIsChosen(string browser)
    {
        var folder = Directory.CreateTempSubdirectory("trailblazor-trip");
        try
        {
            Directory.CreateDirectory(Path.Combine(folder.FullName, "day-1"));
            System.IO.File.WriteAllText(Path.Combine(folder.FullName, "route.txt"), new string('x', 100));
            System.IO.File.WriteAllText(Path.Combine(folder.FullName, "day-1", "map.txt"), new string('x', 50));
            var page = await OpenAsync(browser, "/file-upload");

            await page.Tb().FileUpload("Trip folder").ChooseAsync(folder.FullName);

            await Expect(page.GetByTestId("trip-read")).ToHaveTextAsync("150 bytes");
            Assert.Equal([$"{folder.Name}/day-1/map.txt", $"{folder.Name}/route.txt"],
                (await page.GetByTestId("trip").TextContentAsync())!.Split(", ").Order());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // Only Chromium's debugging protocol can drop a real folder.
    [Fact]
    public async Task Folder_ShouldTakeEveryFileNamedByItsPath_WhenAFolderIsDropped()
    {
        var folder = Directory.CreateTempSubdirectory("trailblazor-trip");
        try
        {
            Directory.CreateDirectory(Path.Combine(folder.FullName, "day-1"));
            System.IO.File.WriteAllText(Path.Combine(folder.FullName, "route.txt"), new string('x', 100));
            System.IO.File.WriteAllText(Path.Combine(folder.FullName, "day-1", "map.txt"), new string('x', 50));
            var page = await OpenAsync("chromium", "/file-upload");
            await Expect(page.GetByLabel("Trip folder")).ToHaveAttributeAsync("data-ready", "");

            await DropAsync(page, Field(page, "Trip folder").Locator("[data-part=control], [data-part=zone]").First,
                folder.FullName);

            await Expect(page.GetByTestId("trip-read")).ToHaveTextAsync("150 bytes");
            Assert.Equal([$"{folder.Name}/day-1/map.txt", $"{folder.Name}/route.txt"],
                (await page.GetByTestId("trip").TextContentAsync())!.Split(", ").Order());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CancelAndRetry_ShouldKeepTheFocusOnTheFilesButton_WhenPressed(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");
        var held = page.Tb().FileUpload("Held");
        await held.ChooseAsync(File("day-one.pdf"));
        var cancel = Field(page, "Held").Locator("[data-part=cancel]");
        await cancel.FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(Field(page, "Held").Locator("[data-part=retry]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(cancel).ToBeFocusedAsync();
        await held.CancelAsync("day-one.pdf");
        await held.WaitForUploadsAsync();

        Assert.Equal(FileUploadStatus.Canceled, await held.StatusAsync("day-one.pdf"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UploadButton_ShouldKeepFocus_WhenPressingItLeavesNothingToSend(string browser)
    {
        var page = await OpenAsync(browser, "/examples/file-upload/sending-on-request");
        var field = page.Tb().FileUpload("Route files");
        await field.ChooseAsync(File("day-one.pdf"));
        var upload = page.Locator("[data-part=upload]");
        await upload.FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(upload).ToBeDisabledAsync();
        await field.WaitForUploadsAsync();

        Assert.Equal(FileUploadStatus.Uploaded, await field.StatusAsync("day-one.pdf"));
        await Expect(upload).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Size_ShouldSetTheHeightOfTheZoneAndTheButton_WhenGiven(string browser)
    {
        var page = await OpenAsync(browser, "/examples/file-upload/size");
        Task<double> HeightAsync(string label) => Field(page, label).Locator("[data-part=zone]")
            .EvaluateAsync<double>("zone => zone.getBoundingClientRect().height");

        // The button is as tall as any other small control.
        Assert.Equal((48, 192, 32), (await HeightAsync("Receipts"), await HeightAsync("Panorama"),
            await HeightAsync("Map settings")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Prompt_ShouldKeepItsIconLevelWithItsTextAndApartFromIt_WhenItIsTheFieldsOrTheApps(string browser)
    {
        var page = await OpenAsync(browser, "/examples/file-upload/size");
        var prompt = Field(page, "Receipts").Locator("[data-part=prompt]");
        // How far the icon's middle is below the text's, and the space between the two.
        const string Measure = """
            prompt => {
                const icon = prompt.querySelector('.tb-icon').getBoundingClientRect();
                const words = document.createRange();
                const last = prompt.lastChild.firstChild ?? prompt.lastChild;
                words.setStart(last, last.textContent.search(/\S/));
                words.setEnd(last, last.textContent.trimEnd().length);
                const text = words.getBoundingClientRect();
                return [(icon.top + icon.bottom - text.top - text.bottom) / 2, text.left - icon.right];
            }
            """;

        var own = await prompt.EvaluateAsync<double[]>(Measure);
        // What a ZoneContent of an icon and a span renders.
        await prompt.EvaluateAsync("""
            prompt => {
                const hint = Object.assign(document.createElement('span'), { textContent: 'Drop a map here' });
                prompt.replaceChildren(prompt.querySelector('.tb-icon'), hint);
            }
            """);
        var apps = await prompt.EvaluateAsync<double[]>(Measure);

        Assert.All([own, apps], measured =>
        {
            Assert.Equal(0, measured[0], 1.0);
            Assert.InRange(measured[1], 4, 10);
        });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DropZone_ShouldWriteItsPromptInThePrimaryText_WhenHovered(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");
        var zone = Field(page, "Documents").Locator(".tb-file-upload__zone");

        // Muted text on the selection fill falls below 4.5:1 in the ink palettes.
        await zone.HoverAsync();

        var colors = await zone.EvaluateAsync<string[]>("""
            zone => {
                const probe = document.createElement('span');
                probe.style.color = 'var(--tb-color-primary-text)';
                zone.append(probe);
                const colors = [getComputedStyle(zone).color, getComputedStyle(probe).color];
                probe.remove();
                return colors;
            }
            """);
        Assert.Equal(colors[1], colors[0]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Clear_ShouldLetTheSameFileBeChosenAgain_WhenAFileWasCleared(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");
        var input = page.Locator("[data-part=input]").First;
        await Expect(input).ToHaveAttributeAsync("data-ready", "");
        await input.SetInputFilesAsync(File("trail.pdf", "x", "application/pdf"));

        await page.Locator("[data-part=clear]").First.ClickAsync();

        await Expect(page.Locator("[data-part=file]")).ToHaveCountAsync(0);
        Assert.Equal("", await input.InputValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Open_ShouldOpenThePickerFromCodeAndLetItBeCleared_WhenButtonsAsk(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");
        var imported = page.GetByTestId("imported");
        var import = page.GetByRole(AriaRole.Button, new() { Name = "Import settings" });
        await Expect(page.Locator(".tb-visually-hidden [data-part=input]")).ToHaveAttributeAsync("data-ready", "");

        var chooser = await page.RunAndWaitForFileChooserAsync(() => import.ClickAsync());
        await chooser.SetFilesAsync(File("trail.json", "{}", "application/json"));
        await Expect(imported).ToHaveTextAsync("trail.json");
        chooser = await page.RunAndWaitForFileChooserAsync(() => import.ClickAsync());
        // A browser reports no change for the file the input already holds, so opening empties it first.
        Assert.Equal("", await chooser.Element.InputValueAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Forget the import" }).ClickAsync();

        await Expect(imported).ToHaveTextAsync("none");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Choose_ShouldGiveAHiddenFieldItsFiles_WhenTheHelperFindsItByItsLabel(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");

        await page.Tb().FileUpload("Import").ChooseAsync(File("trail.json", "{}", "application/json"));

        await Expect(page.GetByTestId("imported")).ToHaveTextAsync("trail.json");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Choose_ShouldListTheFilesAndKeepThemReadable_WhenTheyAreChosen(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");

        await page.Tb().FileUpload("Documents").ChooseAsync(File("trail.pdf", "12345"), File("map.pdf", "123"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Read" }).ClickAsync();

        await Expect(page.GetByTestId("documents")).ToHaveTextAsync("trail.pdf, map.pdf");
        await Expect(Field(page, "Documents").GetByRole(AriaRole.Listitem)).ToHaveCountAsync(2);
        await Expect(page.GetByTestId("read")).ToHaveTextAsync("8 bytes");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Choose_ShouldLeaveOutAndExplainOtherTypes_WhenDroppedFilesDontMatchAccept(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");

        await page.Tb().FileUpload("Documents").ChooseAsync(File("trail.pdf"),
            File("notes.docx", type: "application/msword"));

        await Expect(page.GetByTestId("documents")).ToHaveTextAsync("trail.pdf");
        await Expect(page.GetByLabel("Documents", new() { Exact = true }))
            .ToHaveAccessibleDescriptionAsync("notes.docx isn't one of .pdf.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Remove_ShouldDropTheFileAndFocusTheInput_WhenClicked(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");
        await page.Tb().FileUpload("Documents").ChooseAsync(File("trail.pdf"), File("map.pdf"));

        await page.GetByRole(AriaRole.Button, new() { Name = "Remove trail.pdf" }).ClickAsync();

        await Expect(page.GetByTestId("documents")).ToHaveTextAsync("map.pdf");
        await Expect(page.GetByLabel("Documents", new() { Exact = true })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RemoveSaved_ShouldMoveFocusOnlyWithTheFile_WhenTheAppTakesAWhile(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload-saved");
        var field = Field(page, "Attachments");
        var input = page.GetByLabel("Attachments", new() { Exact = true });
        await Expect(input).ToHaveAttributeAsync("data-ready", "");
        ILocator Button(string file) => page.GetByRole(AriaRole.Button, new() { Name = $"Remove {file}" });

        // The app refuses, so the file and focus stay.
        await Button("kept.pdf").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(field).ToHaveAttributeAsync("data-commits", "1");
        await Expect(Button("kept.pdf")).ToBeFocusedAsync();

        // The user goes to another box before the app has deleted the file.
        await Button("slow.pdf").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Button("slow.pdf")).ToHaveAttributeAsync("aria-busy", "true");
        await Expect(Button("slow.pdf")).ToBeFocusedAsync();
        await page.GetByLabel("Finish deleting").FillAsync("done");
        await Expect(field).ToHaveAttributeAsync("data-commits", "2");
        await Expect(Button("slow.pdf")).ToHaveCountAsync(0);
        await Expect(page.GetByLabel("Finish deleting")).ToBeFocusedAsync();

        await Button("quick.pdf").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Button("quick.pdf")).ToHaveCountAsync(0);
        await Expect(input).ToBeFocusedAsync();
        Assert.Equal(["kept.pdf"], await page.Tb().FileUpload("Attachments").FilesAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RemoveSaved_ShouldFocusTheInput_WhenThePressFocusesAnElementAroundTheField(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload-saved");
        var input = page.GetByLabel("Attachments", new() { Exact = true });
        await Expect(input).ToHaveAttributeAsync("data-ready", "");
        await MakePressesFocusAroundButtonsAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Remove quick.pdf" }).ClickAsync();

        await Expect(input).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Remove_ShouldEmptyTheInputAndKeepTheOtherFilesReadable_WhenOneOfSeveralIsRemoved(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");
        var input = page.GetByLabel("Documents", new() { Exact = true });
        await page.Tb().FileUpload("Documents").ChooseAsync(File("trail.pdf", "12345"), File("map.pdf", "123"));

        await page.GetByRole(AriaRole.Button, new() { Name = "Remove trail.pdf" }).ClickAsync();

        await Expect(page.GetByTestId("documents")).ToHaveTextAsync("map.pdf");
        await Expect(input).ToHaveValueAsync("");
        await page.GetByRole(AriaRole.Button, new() { Name = "Read" }).ClickAsync();
        await Expect(page.GetByTestId("read")).ToHaveTextAsync("3 bytes");
    }

    // Only Chromium's debugging protocol can send a trusted drop, which is what fills the input by itself.
    [Fact]
    public async Task Drop_ShouldTakeTheFileAgain_WhenItWasRemoved()
    {
        var page = await OpenAsync("chromium", "/file-upload");
        var input = page.GetByLabel("Documents", new() { Exact = true });
        await Expect(input).ToHaveAttributeAsync("data-ready", "");
        var folder = Directory.CreateTempSubdirectory("trailblazor-drop");
        try
        {
            var path = Path.Combine(folder.FullName, "trail.pdf");
            await System.IO.File.WriteAllTextAsync(path, "trail", TestContext.Current.CancellationToken);

            await DropAsync(page, input, path);
            await Expect(page.GetByTestId("documents")).ToHaveTextAsync("trail.pdf");
            await page.GetByRole(AriaRole.Button, new() { Name = "Remove trail.pdf" }).ClickAsync();
            await Expect(page.GetByTestId("documents")).ToHaveTextAsync("none");
            await DropAsync(page, input, path);

            await Expect(page.GetByTestId("documents")).ToHaveTextAsync("trail.pdf");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("Settings", "")]
    [InlineData("Track", "")]
    [InlineData("Settings", "?mode=webassembly")]
    public async Task Drop_ShouldTakeTheSameFileAgainAndStayReadable_WhenTheAppTakesItAndEmptiesTheField(string label,
        string mode)
    {
        var page = await OpenAsync("chromium", "/file-upload-areas" + mode);
        var input = page.GetByLabel(label, new() { Exact = true });
        await Expect(input).ToHaveAttributeAsync("data-ready", "");
        var folder = Directory.CreateTempSubdirectory("trailblazor-drop");
        try
        {
            var path = Path.Combine(folder.FullName, "trail.gpx");
            await System.IO.File.WriteAllTextAsync(path, "trail", TestContext.Current.CancellationToken);

            await DropAsync(page, input, path);
            await Expect(page.GetByTestId("taken")).ToHaveTextAsync("trail.gpx");
            await Expect(input).ToHaveValueAsync("");
            await page.GetByRole(AriaRole.Button, new() { Name = "Read" }).ClickAsync();
            await Expect(page.GetByTestId("read")).ToHaveTextAsync("5 bytes");
            await DropAsync(page, input, path);

            await Expect(page.GetByTestId("taken")).ToHaveTextAsync("trail.gpx, trail.gpx");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DropTarget_ShouldMarkTheAreaAndGiveTheFieldTheFile_WhenOneIsDroppedBesideTheZone(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload-areas");
        await Expect(page.GetByLabel("Route", new() { Exact = true })).ToHaveAttributeAsync("data-ready", "");
        var beside = page.GetByTestId("beside-route");
        var panel = page.Locator("#route-panel");

        Assert.Equal("refused", await SendFileAsync(beside, "dragover"));
        await Expect(panel).ToHaveAttributeAsync("data-tb-drop-area", "");
        Assert.Equal("refused", await SendFileAsync(beside, "drop"));

        await Expect(page.GetByTestId("route")).ToHaveTextAsync("route.gpx");
        await Expect(panel).Not.ToHaveAttributeAsync("data-tb-drop-area", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DropTarget_ShouldRefuseTheFile_WhenAModalDialogCoversTheField(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload-areas");
        await page.GetByRole(AriaRole.Button, new() { Name = "Options" }).ClickAsync();
        var inDialog = page.Locator("#route-panel").GetByTestId("in-dialog");
        await Expect(inDialog).ToBeVisibleAsync();

        Assert.Equal("refused", await SendFileAsync(inDialog, "dragover"));
        await Expect(page.Locator("#route-panel")).Not.ToHaveAttributeAsync("data-tb-drop-area", "");
        Assert.Equal("refused", await SendFileAsync(inDialog, "drop"));

        Assert.Equal(0, await page.GetByLabel("Route", new() { Exact = true })
            .EvaluateAsync<int>("input => input.files.length"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DropTarget_ShouldPostTheFile_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-file-upload");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-tb-script", "");
        var send = page.GetByRole(AriaRole.Button, new() { Name = "Send" });

        Assert.Equal("refused", await SendFileAsync(page.GetByTestId("posted"), "drop"));
        Assert.Equal("refused", await SendFileAsync(send, "drop"));
        await send.ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("route.gpx");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Page_ShouldRefuseAFile_WhenDroppedWhereNothingTakesIt(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload-areas");

        foreach (var place in new[] { "elsewhere", "beside-locked" })
        {
            Assert.Equal("refused", await SendFileAsync(page.GetByTestId(place), "dragover"));
            Assert.Equal("refused", await SendFileAsync(page.GetByTestId(place), "drop"));
        }

        await Expect(page.Locator("#locked-panel")).Not.ToHaveAttributeAsync("data-tb-drop-area", "");
        Assert.Equal("left alone", await SendTextAsync(page.GetByLabel("Note")));
    }

    // A constructed DataTransfer ignores a new drop effect, so a trusted drag shows the app's own targets keep theirs.
    [Fact]
    public async Task Page_ShouldLeaveTheAppsOwnTargetsAlone_WhenAFileIsDraggedOverThem()
    {
        var page = await OpenAsync("chromium", "/file-upload-areas");
        await page.EvaluateAsync("""
            () => {
                window.drops = [];
                window.addEventListener('drop', event => window.drops.push(event.target.dataset.testid));
            }
            """);
        var path = Path.GetTempFileName();

        try
        {
            await DropAsync(page, page.GetByTestId("elsewhere"), path);
            await DropAsync(page, page.GetByTestId("own-target"), path);
            await DropAsync(page, page.GetByTestId("editor"), path);

            Assert.Equal(["own-target", "editor"], await page.EvaluateAsync<string[]>("() => window.drops"));
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    private static Task<string> SendFileAsync(ILocator target, string type) => target.EvaluateAsync<string>("""
        (target, type) => {
            const dataTransfer = new DataTransfer();
            dataTransfer.items.add(new File(['trail'], 'route.gpx'));
            return target.dispatchEvent(new DragEvent(type, { bubbles: true, cancelable: true, dataTransfer }))
                ? 'left alone' : 'refused';
        }
        """, type);

    private static Task<string> SendTextAsync(ILocator target) => target.EvaluateAsync<string>("""
        target => {
            const dataTransfer = new DataTransfer();
            dataTransfer.setData('text/plain', 'Pine Hollow');
            return target.dispatchEvent(new DragEvent('dragover', { bubbles: true, cancelable: true, dataTransfer }))
                ? 'left alone' : 'refused';
        }
        """);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Zone_ShouldRefuseADrop_WhenTheFieldIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");

        Assert.Equal(["zone", "refused", "refused"], await DragOverAndDropAsync(page, "Archive"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Zone_ShouldRefuseADrop_WhenTheFieldIsReadOnly(string browser)
    {
        var page = await OpenAsync(browser, "/read-only");

        Assert.Equal(["zone", "refused", "refused"], await DragOverAndDropAsync(page, "Photos"));
    }

    // A constructed DataTransfer ignores a new drop effect, so checking for the no-drop cursor needs a trusted drag.
    [Fact]
    public async Task Zone_ShouldShowNoDropAndGetNoDrop_WhenAFileIsDraggedOverADisabledField()
    {
        var page = await OpenAsync("chromium", "/file-upload");
        await page.EvaluateAsync("""
            () => {
                window.seen = { effect: '', drops: 0 };
                window.addEventListener('dragover', event => window.seen.effect = event.dataTransfer.dropEffect);
                window.addEventListener('drop', () => window.seen.drops++);
            }
            """);
        var path = Path.GetTempFileName();

        try
        {
            await DropAsync(page, Field(page, "Archive").Locator("[data-part=zone]"), path);

            Assert.Equal("none", await page.EvaluateAsync<string>("() => window.seen.effect"));
            Assert.Equal(0, await page.EvaluateAsync<int>("() => window.seen.drops"));
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Zone_ShouldRefuseADrop_WhenTheDragTargetsTheTextOfItsPrompt(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");

        var allowed = await Field(page, "Archive").Locator("[data-part=zone]").EvaluateAsync<bool>("""
            zone => document.createTreeWalker(zone, NodeFilter.SHOW_TEXT).nextNode().dispatchEvent(
                new DragEvent('dragover', { bubbles: true, cancelable: true, dataTransfer: new DataTransfer() }))
            """);

        Assert.False(allowed);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Zone_ShouldRefuseADrop_WhenADisabledFieldIsOnAStaticPage(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-file-upload");
        var zone = await Field(page, "Archive").Locator("[data-part=zone]").ElementHandleAsync();

        // No component loads the script on a static page, and it arrives with Blazor's own, so this waits for it.
        await page.WaitForFunctionAsync("""
            zone => !zone.dispatchEvent(
                new DragEvent('dragover', { bubbles: true, cancelable: true, dataTransfer: new DataTransfer() }))
            """, zone);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Zone_ShouldLeaveADropToTheInput_WhenTheFieldIsEnabled(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");

        var result = await DragOverAndDropAsync(page, "Documents");

        Assert.Equal(["input", "left alone", "left alone"], result);
    }

    // Dispatches on what lies at the middle of the zone, as a drag would, and reads what the page did with each event.
    private static Task<string[]> DragOverAndDropAsync(IPage page, string label) =>
        Field(page, label).Locator("[data-part=zone]").EvaluateAsync<string[]>("""
            zone => {
                zone.scrollIntoView({ block: 'center' });
                const box = zone.getBoundingClientRect();
                const target = document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2);
                const send = (type, dataTransfer) => target.dispatchEvent(
                    new DragEvent(type, { bubbles: true, cancelable: true, dataTransfer })) ? 'left alone' : 'refused';
                const data = new DataTransfer();
                return [target.localName === 'input' ? 'input' : 'zone', send('dragover', data), send('drop', data)];
            }
            """);

    private static async Task DropAsync(IPage page, ILocator target, string path)
    {
        await target.ScrollIntoViewIfNeededAsync();
        var box = (await target.BoundingBoxAsync())!;
        var session = await page.Context.NewCDPSessionAsync(page);
        foreach (var type in new[] { "dragEnter", "dragOver", "drop" })
        {
            await session.SendAsync("Input.dispatchDragEvent", new Dictionary<string, object>
            {
                ["type"] = type, ["x"] = box.X + box.Width / 2, ["y"] = box.Y + box.Height / 2,
                ["data"] = new Dictionary<string, object>
                {
                    ["items"] = Array.Empty<object>(), ["files"] = new[] { path }, ["dragOperationsMask"] = 1,
                },
            });
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Zone_ShouldShowItIsReady_WhenAFileIsDraggedOverIt(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");
        var zone = Field(page, "Documents").Locator("[data-part=zone]");
        var input = page.GetByLabel("Documents", new() { Exact = true });
        // Firefox and WebKit dispatch a drag event without data unless the test gives it some.
        var data = await page.EvaluateHandleAsync("() => new DataTransfer()");

        await input.DispatchEventAsync("dragenter", new { dataTransfer = data });
        await Expect(zone).ToHaveAttributeAsync("data-dragging", "");
        await input.DispatchEventAsync("dragleave", new { dataTransfer = data });

        await Expect(zone).Not.ToHaveAttributeAsync("data-dragging", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Zone_ShouldNotLookReady_WhenAFileIsDraggedOverADisabledOrReadOnlyField(string browser)
    {
        foreach (var (path, label) in new[] { ("/file-upload", "Archive"), ("/read-only", "Photos") })
        {
            var page = await OpenAsync(browser, path);
            var zone = Field(page, label).Locator("[data-part=zone]");

            await SendFileAsync(zone, "dragenter");
            await SendFileAsync(zone, "dragover");

            await Expect(zone).Not.ToHaveAttributeAsync("data-dragging", "");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Zone_ShouldKeepTheInputUnseen_WhenTheFieldIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");

        var input = page.GetByLabel("Archive", new() { Exact = true });

        await Expect(input).ToBeDisabledAsync();
        await Expect(input).ToHaveCSSAsync("opacity", "0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldTakeOneFile_WhenThereIsNoDropZone(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");

        await page.Tb().FileUpload("Settings").ChooseAsync(File("settings.json", "{}", "application/json"));

        await Expect(page.GetByTestId("settings")).ToHaveTextAsync("settings.json");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldWaitForTheInteractiveField_WhenThePageIsStillPrerendered(string browser)
    {
        var page = await OpenStaticAsync(browser, "/file-upload");

        await page.Tb().FileUpload("Documents").ChooseAsync(File("trail.pdf"));

        await Expect(page.GetByTestId("documents")).ToHaveTextAsync("trail.pdf");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Upload_ShouldPostTheFiles_WhenUsedInAStaticForm(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-file-upload");

        await page.Tb().FileUpload("Documents").ChooseAsync(File("trail.pdf"));
        await Expect(page.GetByLabel("Documents", new() { Exact = true })).ToHaveCSSAsync("opacity", "1");
        await Expect(Field(page, "Documents").Locator(".tb-file-upload__prompt")).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("trail.pdf");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Upload_ShouldHaveNoAccessibilityViolations_WhenFilesAreListed(string browser)
    {
        var page = await OpenAsync(browser, "/file-upload");
        await page.Tb().FileUpload("Documents").ChooseAsync(File("trail.pdf"));

        var result = await page.RunAxe(AxeTests.WcagAA);

        Assert.Empty(result.Violations.Select(violation =>
            $"{violation.Id}: {string.Join(", ", violation.Nodes.Select(node => node.Target))}"));
    }
}
