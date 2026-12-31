using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbFileUploadTests : BunitContext
{
    private IReadOnlyList<IBrowserFile>? _files;
    private int _changes;

    public TbFileUploadTests()
    {
        this.AddTrailblazor();
    }

    private static InputFileContent Pdf(string name, int size = 10) =>
        InputFileContent.CreateFromBinary(new byte[size], name, contentType: "application/pdf");

    [Fact]
    public async Task Render_ShouldLeaveTheFieldReadyWithNothingLeftToRun_WhenItReturns()
    {
        // Rendered from the dispatcher, so work the field leaves for a later turn can't run before the check.
        var ready = await Renderer.Dispatcher.InvokeAsync(() =>
            RenderUpload().Find("input[type=file]").HasAttribute("data-ready"));

        Assert.True(ready);
    }

    [Fact]
    public async Task Choose_ShouldCountTheChoiceOnceValueChangedHasFinished_WhenTheHandlerIsSlow()
    {
        var started = new TaskCompletionSource();
        var changed = new TaskCompletionSource();
        var cut = Render<TbFileUpload>(parameters => parameters.Add(upload => upload.Label, "Documents")
            .Add(upload => upload.ValueChanged, (IReadOnlyList<IBrowserFile>? _) =>
            {
                started.TrySetResult();
                return changed.Task;
            }));
        string? Commits() => cut.Find(".tb-file-upload").GetAttribute("data-commits");

        // UploadFiles blocks until the field's handler finishes, so it runs aside while the handler waits.
        var choosing = Task.Run(() => cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf")),
            Xunit.TestContext.Current.CancellationToken);
        await started.Task;
        // The app can render the field while its handler runs, which mustn't show the choice counted yet.
        cut.Render();
        var pending = Commits();
        await cut.InvokeAsync(changed.SetResult);
        await choosing;

        Assert.Equal(("0", "1"), (pending, Commits()));
    }

    [Fact]
    public void InputElement_ShouldBeSet_WhenTheFieldHasRendered() => Assert.NotNull(RenderUpload().Instance.InputElement);

    [Fact]
    public void Render_ShouldTurnOffThePickerAndEveryButton_WhenReadOnly()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true));
        cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf"));
        cut.Render(parameters => parameters.Add(upload => upload.ReadOnly, true));

        Assert.True(cut.Find("input[type=file]").HasAttribute("disabled"));
        Assert.All(cut.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));
        Assert.Contains("tb-field--readonly", cut.Find(".tb-file-upload").ClassList);
    }

    [Fact]
    public void Labels_ShouldWordTheSizes_WhenGiven()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.Labels, new FileUploadLabels { Bytes = "{0} o", Kilobytes = "{0} ko" }));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf", 1_500), Pdf("map.pdf"));

        Assert.Equal(["1.5 ko", "10 o"], cut.FindAll(".tb-file-upload__size").Select(size => size.TextContent));
    }

    [Fact]
    public void Choose_ShouldListTheFilesWithTheirSizes_WhenTheyAreTaken()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf", 1_500), Pdf("map.pdf"));

        Assert.Equal(["trail.pdf", "map.pdf"], _files!.Select(file => file.Name));
        Assert.Equal(["trail.pdf 1.5 KB", "map.pdf 10 B"], cut.FindAll("[data-part=file]")
            .Select(file => $"{file.QuerySelector(".tb-file-upload__name")!.TextContent} "
                + file.QuerySelector(".tb-file-upload__size")!.TextContent));
    }

    [Fact]
    public void Choose_ShouldLeaveOutAndExplainFilesOfAnotherType_WhenGivenAnAcceptList()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.Accept, ".pdf, image/*"));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf"),
            InputFileContent.CreateFromText("x", "notes.docx", contentType: "application/msword"),
            InputFileContent.CreateFromBinary([1], "photo.jpg", contentType: "image/jpeg"));

        Assert.Equal(["trail.pdf", "photo.jpg"], _files!.Select(file => file.Name));
        Assert.Equal("notes.docx isn't one of .pdf, image/*.", cut.Find("[data-part=rejected]").TextContent.Trim());
    }

    [Fact]
    public void Choose_ShouldKeepTheFirstFilesAndSaySo_WhenThereAreMoreThanMaxFiles()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.MaxFiles, 2));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"), Pdf("b.pdf"), Pdf("c.pdf"));

        Assert.Equal(["a.pdf", "b.pdf"], _files!.Select(file => file.Name));
        Assert.Equal("Choose at most 2 files.", cut.Find("[data-part=rejected]").TextContent.Trim());
    }

    [Fact]
    public void Choose_ShouldTakeNoneAndSaySo_WhenRejectAllWhenTooManyIsSetAndThereAreMoreThanMaxFiles()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.MaxFiles, 2).Add(upload => upload.RejectAllWhenTooMany, true));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"), Pdf("b.pdf"), Pdf("c.pdf"));

        Assert.Null(_files);
        Assert.Empty(cut.FindAll("[data-part=file]"));
        Assert.Equal("Choose at most 2 files.", cut.Find("[data-part=rejected]").TextContent.Trim());
    }

    [Fact]
    public void Choose_ShouldTakeNone_WhenRejectAllWhenTooManyIsSetAndTwoFilesGoToAFieldThatTakesOne()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.RejectAllWhenTooMany, true));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"), Pdf("b.pdf"));

        Assert.Null(_files);
        Assert.Equal("Choose only one file.", cut.Find("[data-part=rejected]").TextContent.Trim());
    }

    [Fact]
    public void Choose_ShouldTakeEveryFile_WhenRejectAllWhenTooManyIsSetAndTheChoiceFits()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.MaxFiles, 2).Add(upload => upload.RejectAllWhenTooMany, true));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"), Pdf("b.pdf"));

        Assert.Equal(["a.pdf", "b.pdf"], _files!.Select(file => file.Name));
        Assert.Empty(cut.FindAll("[data-part=rejected]"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Labels_ShouldSayHowManyFilesThereWouldBe_WhenThereAreTooMany(bool rejectAll)
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.Append, true).Add(upload => upload.MaxFiles, 2).Add(upload => upload.Accept, ".pdf")
            .Add(upload => upload.RejectOtherTypes, true).Add(upload => upload.RejectAllWhenTooMany, rejectAll)
            .Add(upload => upload.Labels, new() { TooMany = "{1} files is over the limit of {0}." }));
        var upload = cut.Tb().FileUpload("Documents");
        await upload.ChooseAsync(Pdf("a.pdf"));

        // The listed file counts, and the one of the wrong type doesn't.
        await upload.ChooseAsync(Pdf("b.pdf"), Pdf("c.pdf"), Pdf("d.pdf"), Pdf("notes.txt"));

        Assert.Contains("4 files is over the limit of 2.",
            cut.FindAll("[data-part=rejected]").Select(message => message.TextContent.Trim()).Last());
    }

    [Fact]
    public void Choose_ShouldAskTheLocalizerForTheCountedWords_WhenThereAreMoreThanMaxFiles()
    {
        Services.AddScoped<ITbLocalizer, PluralRecorder>();
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.MaxFiles, 2));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"), Pdf("b.pdf"), Pdf("c.pdf"));

        Assert.Equal("FileUpload.TooMany for 2", cut.Find("[data-part=rejected]").TextContent.Trim());
    }

    [Fact]
    public void Choose_ShouldAskForOneFile_WhenOnlyOneIsAllowed()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.MaxFiles, 1));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"), Pdf("b.pdf"));

        Assert.Equal("Choose only one file.", cut.Find("[data-part=rejected]").TextContent.Trim());
    }

    [Fact]
    public void Choose_ShouldFilterAndCheckByAnInputAttributesAccept_WhenAcceptIsntSet()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.InputAttributes, new Dictionary<string, object> { ["accept"] = ".pdf" }));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf"),
            InputFileContent.CreateFromText("x", "notes.docx", contentType: "application/msword"));

        Assert.Equal(".pdf", cut.Find("input[type=file]").GetAttribute("accept"));
        Assert.Equal(["trail.pdf"], _files!.Select(file => file.Name));
        Assert.Equal("notes.docx isn't one of .pdf.", cut.Find("[data-part=rejected]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldUseAccept_WhenInputAttributesHaveAnotherToo()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Accept, ".gpx")
            .Add(upload => upload.InputAttributes, new Dictionary<string, object> { ["accept"] = ".pdf" }));

        Assert.Equal(".gpx", cut.Find("input[type=file]").GetAttribute("accept"));
    }

    [Fact]
    public void Choose_ShouldTakeFilesOfOtherTypesAndStillFilterThePicker_WhenRejectOtherTypesIsOff()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.Accept, ".pdf").Add(upload => upload.RejectOtherTypes, false));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf"),
            InputFileContent.CreateFromText("x", "notes.docx", contentType: "application/msword"));

        Assert.Equal(".pdf", cut.Find("input[type=file]").GetAttribute("accept"));
        Assert.Equal(["trail.pdf", "notes.docx"], _files!.Select(file => file.Name));
        Assert.Empty(cut.FindAll("[data-part=rejected]"));
    }

    [Fact]
    public void Choose_ShouldLeaveOutAFileOver512Kilobytes_WhenMaxFileSizeIsntSet()
    {
        var cut = RenderUpload();

        cut.FindComponent<InputFile>().UploadFiles(Pdf("atlas.pdf", 512_001));

        Assert.Null(_files);
        Assert.Equal("atlas.pdf is larger than 512 KB.", cut.Find("[data-part=rejected]").TextContent.Trim());
    }

    [Fact]
    public void Choose_ShouldLeaveOutAFileOverTheLimit_WhenItIsTooLarge()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.MaxFileSize, 1_000));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("big.pdf", 2_000));

        Assert.Null(_files);
        Assert.Equal("big.pdf is larger than 1 KB.", cut.Find("[data-part=rejected]").TextContent.Trim());
        Assert.Contains($"{cut.Find("[data-part=rejected]").Id}",
            cut.Find("[data-part=input]").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Choose_ShouldReplaceTheEarlierFiles_WhenFilesAreChosenAgain()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"));
        cut.FindComponent<InputFile>().UploadFiles(Pdf("b.pdf"));

        Assert.Equal(["b.pdf"], _files!.Select(file => file.Name));
    }

    [Fact]
    public void Append_ShouldAddTheNewFilesAndSkipOnesAlreadyListed_WhenFilesAreChosenAgain()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.Append, true));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"));
        cut.FindComponent<InputFile>().UploadFiles(Pdf("b.pdf"), Pdf("a.pdf"), Pdf("a.pdf", size: 20),
            InputFileContent.CreateFromBinary(new byte[10], "a.pdf", new DateTimeOffset(2026, 6, 1, 0, 0, 0, default),
                "application/pdf"));

        Assert.Equal(["a.pdf", "b.pdf", "a.pdf", "a.pdf"], _files!.Select(file => file.Name));
        Assert.Equal("a.pdf is already in the list.", cut.Find("[data-part=rejected]").TextContent.Trim());
    }

    [Fact]
    public void Choose_ShouldKeepTwoFilesThatLookTheSame_WhenTheFieldDoesntAppend()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"), Pdf("a.pdf"));

        Assert.Equal(["a.pdf", "a.pdf"], _files!.Select(file => file.Name));
    }

    [Fact]
    public void Append_ShouldRefuseFilesPastMaxFilesCountingTheListedOnes_WhenFilesAreChosenAgain()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.Append, true).Add(upload => upload.MaxFiles, 2));
        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("b.pdf"), Pdf("c.pdf"));

        Assert.Equal(["a.pdf", "b.pdf"], _files!.Select(file => file.Name));
        Assert.Equal("Choose at most 2 files.", cut.Find("[data-part=rejected]").TextContent.Trim());
    }

    [Fact]
    public async Task Append_ShouldKeepTheListAndAddNone_WhenRejectAllWhenTooManyIsSetAndAChoiceGoesPastMaxFiles()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.Append, true).Add(upload => upload.MaxFiles, 2)
            .Add(upload => upload.RejectAllWhenTooMany, true));
        var upload = cut.Tb().FileUpload("Documents");
        await upload.ChooseAsync(Pdf("a.pdf"));

        await upload.ChooseAsync(Pdf("b.pdf"), Pdf("c.pdf"));

        Assert.Equal(["a.pdf"], upload.Files);
        Assert.Equal("Choose at most 2 files.", cut.Find("[data-part=rejected]").TextContent.Trim());
    }

    [Fact]
    public void Folder_ShouldPickAFolderAndTakeEveryFile_WhenSet()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Folder, true));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"), Pdf("b.pdf"));

        var input = cut.Find("input[type=file]");
        Assert.True(input.HasAttribute("webkitdirectory"));
        Assert.True(input.HasAttribute("multiple"));
        Assert.Equal(["a.pdf", "b.pdf"], _files!.Select(file => file.Name));
    }

    [Fact]
    public void Ready_ShouldWaitForTheScriptToNameFilesByTheirPaths_WhenItTakesAFolder()
    {
        var script = JSInterop.SetupModule("./_content/Trailblazor/file-upload.js");
        var tracking = script.SetupVoid("trackFiles", _ => true);
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Folder, true));
        cut.WaitForAssertion(() => Assert.Single(script.Invocations["trackFiles"]));
        var readyBefore = cut.Find("input[type=file]").HasAttribute("data-ready");

        tracking.SetVoidResult();

        Assert.False(readyBefore);
        Assert.Equal([false, true], script.Invocations["trackFiles"].Single().Arguments.Skip(1));
        cut.WaitForAssertion(() => Assert.True(cut.Find("input[type=file]").HasAttribute("data-ready")));
    }

    [Fact]
    public void Ready_ShouldWaitForTheScriptToKeepEarlierFiles_WhenItAppends()
    {
        var script = JSInterop.SetupModule("./_content/Trailblazor/file-upload.js");
        var tracking = script.SetupVoid("trackFiles", _ => true);
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.Append, true));
        cut.WaitForAssertion(() => Assert.Single(script.Invocations["trackFiles"]));
        var readyBefore = cut.Find("input[type=file]").HasAttribute("data-ready");

        tracking.SetVoidResult();

        Assert.False(readyBefore);
        Assert.Equal([true, false], script.Invocations["trackFiles"].Single().Arguments.Skip(1));
        cut.WaitForAssertion(() => Assert.True(cut.Find("input[type=file]").HasAttribute("data-ready")));
    }

    [Fact]
    public void Ready_ShouldAskTheScriptAgain_WhenFolderIsTurnedOnLater()
    {
        var script = JSInterop.SetupModule("./_content/Trailblazor/file-upload.js");
        script.SetupVoid("trackFiles", _ => true).SetVoidResult();
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true)
            .Add(upload => upload.Append, true));
        cut.WaitForAssertion(() => Assert.Single(script.Invocations["trackFiles"]));

        cut.Render(parameters => parameters.Add(upload => upload.Folder, true));

        cut.WaitForAssertion(() => Assert.Equal(2, script.Invocations["trackFiles"].Count));
        Assert.Equal([true, true], script.Invocations["trackFiles"][1].Arguments.Skip(1));
    }

    [Fact]
    public void Render_ShouldSayAFolderIsChosen_WhenItTakesAFolder()
    {
        var zone = RenderUpload(parameters => parameters.Add(upload => upload.Folder, true));
        var button = Render<TbFileUpload>(parameters => parameters.Add(upload => upload.DropZone, false)
            .Add(upload => upload.Folder, true));

        Assert.Contains("Drop a folder here, or click to choose one.", zone.Markup);
        Assert.Equal("Choose a folder", button.Find("[data-part=input]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Append_ShouldStillReplaceTheFile_WhenTheFieldTakesOnlyOne()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Append, true));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"));
        cut.FindComponent<InputFile>().UploadFiles(Pdf("b.pdf"));

        Assert.Equal(["b.pdf"], _files!.Select(file => file.Name));
    }

    [Fact]
    public void Remove_ShouldDropOnlyThatFile_WhenClicked()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true));
        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"), Pdf("b.pdf"));

        cut.Find("[data-part=remove][aria-label='Remove a.pdf']").Click();

        Assert.Equal(["b.pdf"], _files!.Select(file => file.Name));
    }

    [Fact]
    public void Clear_ShouldEmptyTheField_WhenClicked()
    {
        var cut = RenderUpload();
        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"));

        cut.Find("[data-part=clear]").Click();

        Assert.Null(_files);
        Assert.Empty(cut.FindAll("[data-part=file]"));
    }

    [Fact]
    public async Task Driver_ShouldRemoveAFileAndClearTheRest_WhenItsHelpersAreUsed()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Multiple, true));
        var field = cut.Tb().FileUpload("Documents");
        await field.ChooseAsync(Pdf("a.pdf"), Pdf("b.pdf"), Pdf("c.pdf"));

        await field.RemoveAsync("b.pdf");
        var left = _files!.Select(file => file.Name).ToList();
        await field.ClearAsync();

        Assert.Equal(["a.pdf", "c.pdf"], left);
        Assert.Equal((null, 0), (_files, field.Files.Count));
        await Assert.ThrowsAsync<InvalidOperationException>(field.ClearAsync);
        await Assert.ThrowsAsync<InvalidOperationException>(() => field.RemoveAsync("a.pdf"));
    }

    [Fact]
    public async Task OpenAsync_ShouldAskTheBrowserToOpenThePicker_WhenTheFieldIsEnabled()
    {
        var cut = RenderUpload();

        await cut.InvokeAsync(cut.Instance.OpenAsync);

        Assert.Single(JSInterop.Invocations["openPicker"]);
    }

    [Fact]
    public async Task OpenAsync_ShouldDoNothing_WhenTheFieldIsDisabled()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Disabled, true));

        await cut.InvokeAsync(cut.Instance.OpenAsync);

        Assert.Empty(JSInterop.Invocations["openPicker"]);
    }

    [Fact]
    public async Task ClearAsync_ShouldEmptyTheFieldAndSaySo_WhenCalled()
    {
        var cut = RenderUpload();
        cut.FindComponent<InputFile>().UploadFiles(Pdf("a.pdf"));

        await cut.InvokeAsync(cut.Instance.ClearAsync);

        Assert.Null(_files);
        Assert.Equal(2, _changes);
        Assert.Empty(cut.FindAll("[data-part=file]"));
    }

    [Fact]
    public void Render_ShouldKeepTheFieldOutOfSightAndReachButShowWhyFilesWereLeftOut_WhenHidden()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Hidden, true)
            .Add(upload => upload.Multiple, true).Add(upload => upload.MaxFileSize, 100));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf"), Pdf("atlas.pdf", 200));

        Assert.Equal(["trail.pdf"], _files!.Select(file => file.Name));
        Assert.All(cut.FindAll("[data-part=label], [data-part=zone]"), part =>
        {
            Assert.Contains("tb-visually-hidden", part.ClassList);
            Assert.Equal("true", part.GetAttribute("aria-hidden"));
        });
        Assert.Equal("-1", cut.Find("[data-part=input]").GetAttribute("tabindex"));
        Assert.Empty(cut.FindAll("button"));
        Assert.Null(cut.Find("[data-part=rejected]").Closest("[aria-hidden]"));
    }

    [Theory]
    [InlineData("Photos", false, "Photos Choose files")]
    [InlineData("Photos", true, "Photos Drop files here, or click to choose them.")]
    [InlineData(null, true, "Drop files here, or click to choose them.")]
    public void Name_ShouldHoldTheWordsShownInTheField_WhenItHasALabelOrNot(string? label, bool zone, string name)
    {
        var cut = Render<TbFileUpload>(parameters => parameters.Add(upload => upload.Label, label)
            .Add(upload => upload.DropZone, zone));

        var ids = cut.Find("[data-part=input]").GetAttribute("aria-labelledby")!.Split(' ');

        Assert.Equal(name, string.Join(' ', ids.Select(id => cut.Find($"[id='{id}']").TextContent.Trim())));
    }

    [Fact]
    public void Name_ShouldBeTheApps_WhenItGivesAriaLabelledBy()
    {
        var cut = Render<TbFileUpload>(parameters => parameters.Add(upload => upload.Label, "Photos")
            .Add(upload => upload.InputAttributes, new Dictionary<string, object> { ["aria-labelledby"] = "heading" }));

        Assert.Equal("heading", cut.Find("[data-part=input]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Render_ShouldBeAButtonNamedByItsText_WhenThereIsNoDropZoneOrLabel()
    {
        var cut = Render<TbFileUpload>(parameters => parameters.Add(upload => upload.DropZone, false));

        Assert.Single(cut.FindAll(".tb-file-upload__button"));
        Assert.Equal("Choose files", cut.Find("[data-part=input]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Render_ShouldNotRaiseValueChanged_WhenTheParentSetsTheFiles()
    {
        var cut = RenderUpload();

        cut.Render(parameters => parameters.Add(upload => upload.Value, []));

        Assert.Equal(0, _changes);
    }

    [Fact]
    public void Value_ShouldEmptyTheBrowsersInput_WhenTheAppEmptiesItAfterAChoice()
    {
        var cut = RenderUpload();
        cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf"));
        cut.Render(parameters => parameters.Add(upload => upload.Value, _files));
        Assert.Empty(JSInterop.Invocations["clearPicker"]);

        cut.Render(parameters => parameters.Add(upload => upload.Value, null));
        cut.Render(parameters => parameters.Add(upload => upload.Value, []));

        Assert.Single(JSInterop.Invocations["clearPicker"]);
    }

    [Fact]
    public void Choose_ShouldEmptyTheBrowsersInput_WhenEveryFileIsLeftOut()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.MaxFileSize, 10));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf", size: 20));

        Assert.Single(JSInterop.Invocations["clearPicker"]);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("#panel", true)]
    public void Render_ShouldNameNoDropArea_WhenDropTargetIsBlankOrAFolderIsChosen(string target, bool folder)
    {
        var cut = RenderUpload(parameters => parameters
            .Add(upload => upload.DropTarget, target).Add(upload => upload.Folder, folder));

        Assert.False(cut.Find("input").HasAttribute("data-drop-target"));
    }

    [Fact]
    public void Render_ShouldMarkItsSize_WhenGivenASize()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.Size, Size.Small));

        Assert.Contains("tb-file-upload--small", cut.Find(".tb-file-upload").ClassList);
    }

    [Fact]
    public void MaxListHeight_ShouldLetTheListScroll_WhenGiven()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.MaxListHeight, "8rem"));

        cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf"));

        var list = cut.Find("[data-part=files]");
        Assert.Equal("max-block-size: 8rem", list.GetAttribute("style"));
        Assert.False(list.HasAttribute("tabindex"));
    }

    [Fact]
    public void MaxListHeight_ShouldMakeTheListAStop_WhenTheFieldIsReadOnly()
    {
        var cut = RenderUpload(parameters => parameters.Add(upload => upload.MaxListHeight, "8rem"));
        cut.FindComponent<InputFile>().UploadFiles(Pdf("trail.pdf"));

        cut.Render(parameters => parameters.Add(upload => upload.Value, _files).Add(upload => upload.ReadOnly, true));

        var list = cut.Find("[data-part=files]");
        Assert.Equal(("0", "Documents"), (list.GetAttribute("tabindex"), list.GetAttribute("aria-label")));
    }

    private IRenderedComponent<TbFileUpload> RenderUpload(
        Action<ComponentParameterCollectionBuilder<TbFileUpload>>? configure = null) =>
        Render<TbFileUpload>(parameters =>
        {
            parameters.Add(upload => upload.Label, "Documents").Add(upload => upload.Value, _files)
                .Add(upload => upload.ValueChanged, (IReadOnlyList<IBrowserFile>? files) =>
                {
                    _files = files;
                    _changes++;
                });
            configure?.Invoke(parameters);
        });
}
