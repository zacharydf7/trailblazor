using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbFileUploadSavedFilesTests : BunitContext
{
    private static readonly SavedFile Guide = new() { Id = "1", Name = "guide.pdf", Size = 8_024, Href = "files/1" };
    private static readonly SavedFile Map = new() { Id = "2", Name = "map.pdf" };

    public TbFileUploadSavedFilesTests() => this.AddTrailblazor();

    private static InputFileContent Pdf(string name) =>
        InputFileContent.CreateFromBinary(new byte[10], name, contentType: "application/pdf");

    [Fact]
    public async Task Render_ShouldListTheSavedFilesFirst_WhenGiven()
    {
        var cut = Render<TbFileUpload>(parameters => parameters.Add(upload => upload.Label, "Attachments")
            .Add(upload => upload.Multiple, true).Add(upload => upload.MaxListHeight, "8rem")
            .Add(upload => upload.SavedFiles, [Guide, Map, Map]));
        var attachments = cut.Tb().FileUpload("Attachments");
        Assert.Equal("0", cut.Find("[data-part=files]").GetAttribute("tabindex"));

        await attachments.ChooseAsync(Pdf("notes.pdf"));

        Assert.Equal(["guide.pdf", "map.pdf", "map.pdf", "notes.pdf"], attachments.Files);
        Assert.Equal((FileUploadStatus.Uploaded, FileUploadStatus.Chosen),
            (attachments.Status("map.pdf"), attachments.Status("notes.pdf")));
        var link = cut.FindAll("[data-part=file] a").Single();
        Assert.Equal(("files/1", "_blank"), (link.GetAttribute("href"), link.GetAttribute("target")));
        Assert.Equal(["8 KB", "10 B"], cut.FindAll("[data-part=file-size]").Select(size => size.TextContent));
        Assert.Equal(3, cut.FindAll("[data-part=status]").Count);
        // Without OnSavedFileRemove, only the chosen file has a button.
        Assert.Single(cut.FindAll("[data-part=files] button"));
        Assert.False(cut.Find("[data-part=files]").HasAttribute("tabindex"));
    }

    [Fact]
    public async Task Remove_ShouldTakeTheFileOffOrLeaveIt_WhenTheAppDeletesItOrRefuses()
    {
        var cut = Render<EditPage>(page => page.Add(p => p.Keeps, Guide));
        var attachments = cut.Tb().FileUpload("Attachments");

        await attachments.RemoveAsync("guide.pdf");
        Assert.Equal(["guide.pdf", "map.pdf"], attachments.Files);
        Assert.Equal("1", Commits(cut));
        Assert.Equal("The guide stays.", cut.Find("[data-part=rejected]").TextContent.Trim());
        Assert.Equal(["The guide stays."], Announced);

        await attachments.RemoveAsync("map.pdf");
        Assert.Equal(["guide.pdf"], attachments.Files);
        Assert.Equal("2", Commits(cut));
        Assert.Empty(cut.FindAll("[data-part=rejected]"));
    }

    [Fact]
    public async Task Remove_ShouldKnowAFileByItsId_WhenTheAppRefusesAndLoadsTheListWithNewLinks()
    {
        IRenderedComponent<TbFileUpload>? cut = null;
        cut = Render<TbFileUpload>(parameters => parameters.Add(upload => upload.Label, "Attachments")
            .Add(upload => upload.SavedFiles, [Guide]).Add(upload => upload.OnSavedFileRemove, _ => cut!.Render(
                again => again.Add(upload => upload.SavedFiles, [Guide with { Href = "files/1?signed=again" }]))));
        var button = cut.FindComponent<TbIconButton>().Instance;

        await cut.Tb().FileUpload("Attachments").RemoveAsync("guide.pdf");

        Assert.Equal("files/1?signed=again", cut.Find("[data-part=file] a").GetAttribute("href"));
        Assert.Same(button, cut.FindComponent<TbIconButton>().Instance);
        Assert.DoesNotContain(JSInterop.Invocations, call => call.Identifier == "focusIfLost");
    }

    [Fact]
    public async Task Choose_ShouldCountTheSavedFilesTowardMaxFiles_WhenMoreAreChosen()
    {
        var sent = new List<string>();
        var cut = Render<TbFileUpload>(parameters => parameters.Add(upload => upload.Label, "Attachments")
            .Add(upload => upload.Multiple, true).Add(upload => upload.MaxFiles, 3)
            .Add(upload => upload.SavedFiles, [Guide, Map])
            .Add(upload => upload.Labels, new FileUploadLabels { TooMany = "{0} at most, not {1}." })
            .Add(upload => upload.Upload, (file, _, _) =>
            {
                sent.Add(file.Name);
                return Task.CompletedTask;
            }));
        var attachments = cut.Tb().FileUpload("Attachments");

        await attachments.ChooseAsync(Pdf("notes.pdf"), Pdf("photo.pdf"));
        await attachments.WaitForUploadsAsync();

        Assert.Equal(["guide.pdf", "map.pdf", "notes.pdf"], attachments.Files);
        Assert.Equal("3 at most, not 4.", cut.Find("[data-part=rejected]").TextContent.Trim());
        Assert.Equal(["notes.pdf"], sent);
    }

    [Fact]
    public async Task Choose_ShouldShowInPlaceOfTheSavedFile_WhenTheFieldTakesOne()
    {
        var cut = Render<EditPage>(page => page.Add(p => p.Saved, [Guide]).Add(p => p.Multiple, false));
        var attachments = cut.Tb().FileUpload("Attachments");

        await attachments.ChooseAsync(Pdf("new-guide.pdf"));
        Assert.Equal(["new-guide.pdf"], attachments.Files);
        Assert.Empty(cut.FindAll("[data-part=rejected]"));

        await attachments.RemoveAsync("new-guide.pdf");
        Assert.Equal(["guide.pdf"], attachments.Files);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Required_ShouldPassUntilTheLastSavedFileIsRemoved_WhenNoFileIsChosen(bool byTheModel)
    {
        var cut = Render<EditPage>(page => page.Add(p => p.Saved, [Guide]).Add(p => p.ByTheModel, byTheModel));
        var attachments = cut.Tb().FileUpload("Attachments");
        var form = cut.FindComponent<TbForm>().Instance;
        Assert.True(await cut.InvokeAsync(form.ValidateAsync));
        // Choosing a file and removing it again leaves the field as it was.
        await attachments.ChooseAsync(Pdf("notes.pdf"));
        await attachments.RemoveAsync("notes.pdf");
        Assert.True(await cut.InvokeAsync(form.ValidateAsync));
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.False(form.IsDirty);

        await attachments.RemoveAsync("guide.pdf");

        Assert.Equal("Attachments is required.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Equal("Attachments is required.", Announced[^1]);
        Assert.False(await cut.InvokeAsync(form.ValidateAsync));

        // The app can bring one back, such as with an undo.
        cut.Render(page => page.Add(p => p.Saved, [Guide]));
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public async Task Choose_ShouldLeaveTheFormUnchanged_WhenTheSavedFilesFillTheField()
    {
        var cut = Render<EditPage>(page => page.Add(p => p.MaxFiles, 2));

        await cut.Tb().FileUpload("Attachments").ChooseAsync(Pdf("notes.pdf"));

        Assert.NotNull(cut.Find("[data-part=rejected]"));
        Assert.False(cut.FindComponent<TbForm>().Instance.IsDirty);
    }

    [Fact]
    public async Task Required_ShouldShowOnlyItsMessage_WhenTheModelHasAnotherRuleForAnEmptyList()
    {
        var album = new Album();
        var cut = Render<TbForm>(form => form.Add(f => f.Model, album).Add(f => f.DataAnnotations, true)
            .AddChildContent<TbFileUpload>(field => field.Add(upload => upload.Label, "Photos").Bind(
                upload => upload.Value, album.Photos, photos => album.Photos = photos, () => album.Photos)));

        Assert.False(await cut.InvokeAsync(cut.Instance.ValidateAsync));

        Assert.Equal("Photos is required.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public async Task Clear_ShouldKeepTheSavedFiles_WhenFilesAreChosen()
    {
        var cut = Render<EditPage>();
        var attachments = cut.Tb().FileUpload("Attachments");
        Assert.Empty(cut.FindAll("[data-part=clear]"));
        await attachments.ChooseAsync(Pdf("notes.pdf"));

        await attachments.ClearAsync();

        Assert.Equal(["guide.pdf", "map.pdf"], attachments.Files);
    }

    private IReadOnlyList<string> Announced => Services.GetRequiredService<FakeAnnouncer>().Polite;

    private static string? Commits(IRenderedComponent<EditPage> cut) =>
        cut.Find(".tb-file-upload").GetAttribute("data-commits");

    // A page that edits a saved report. Its files are required by the field, or by the model's [Required].
    private sealed class EditPage : ComponentBase
    {
        private readonly Report _report = new();

        [Parameter]
        public IReadOnlyList<SavedFile> Saved { get; set; } = [Guide, Map];

        [Parameter]
        public SavedFile? Keeps { get; set; }

        [Parameter]
        public bool Multiple { get; set; } = true;

        [Parameter]
        public bool ByTheModel { get; set; }

        [Parameter]
        public int? MaxFiles { get; set; }

        private void Delete(SavedFileRemove remove)
        {
            if (remove.File == Keeps)
            {
                remove.Error = "The guide stays.";
                return;
            }

            Saved = [.. Saved.Where(other => other != remove.File)];
        }

        private void Take(IReadOnlyList<IBrowserFile>? files)
        {
            if (ByTheModel)
            {
                _report.Files = files;
            }
            else
            {
                _report.Extras = files;
            }
        }

        private static Expression<Func<IReadOnlyList<IBrowserFile>?>> Bound(
            Expression<Func<IReadOnlyList<IBrowserFile>?>> property) => property;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbForm>(0);
            builder.AddComponentParameter(1, nameof(TbForm.Model), _report);
            builder.AddComponentParameter(2, nameof(TbForm.DataAnnotations), true);
            builder.AddComponentParameter(3, nameof(TbForm.ChildContent), (RenderFragment)(fields =>
            {
                fields.OpenComponent<TbFileUpload>(0);
                fields.AddComponentParameter(1, nameof(TbFileUpload.Label), "Attachments");
                fields.AddComponentParameter(2, nameof(TbFileUpload.Multiple), Multiple);
                fields.AddComponentParameter(3, nameof(TbFileUpload.Required), !ByTheModel);
                fields.AddComponentParameter(4, nameof(TbFileUpload.SavedFiles), Saved);
                fields.AddComponentParameter(5, nameof(TbFileUpload.OnSavedFileRemove),
                    EventCallback.Factory.Create<SavedFileRemove>(this, Delete));
                fields.AddComponentParameter(6, "Value", ByTheModel ? _report.Files : _report.Extras);
                fields.AddComponentParameter(7, "ValueChanged",
                    EventCallback.Factory.Create<IReadOnlyList<IBrowserFile>?>(this, Take));
                fields.AddComponentParameter(8, "ValueExpression",
                    ByTheModel ? Bound(() => _report.Files) : Bound(() => _report.Extras));
                fields.AddComponentParameter(9, nameof(TbFileUpload.MaxFiles), MaxFiles);
                fields.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    private sealed class Report
    {
        [Required]
        public IReadOnlyList<IBrowserFile>? Files { get; set; } = [];

        public IReadOnlyList<IBrowserFile>? Extras { get; set; }
    }

    private sealed class Album
    {
        [Required, MinLength(1, ErrorMessage = "Add a photo.")]
        public IReadOnlyList<IBrowserFile>? Photos { get; set; } = [];
    }
}
