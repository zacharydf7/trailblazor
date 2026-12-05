using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs;

// The overlay, focus scope, menu and drawer pages' examples, as the docs show them.
public class OverlayExampleTests : DocsTest
{
    [Fact]
    public async Task DrawerCanDismissExample_ShouldAskAndStayOpen_WhenClosedWithAnUnsavedNoteThatIsKept()
    {
        var dialogs = Services.GetRequiredService<FakeDialogService>();
        dialogs.Answer = _ => false;
        var cut = Render<DrawerCanDismissExample>();
        var note = cut.Tb().Dialog("Trip note");
        await cut.Tb().Button("Trip note").ClickAsync();

        await cut.Tb().TextField("Note").EnterAsync("Bring the ford map and a rope.");
        await note.CancelAsync();

        Assert.True(note.IsOpen);
        Assert.Equal("Discard the changes?", dialogs.LastConfirm().Title);
    }

    [Fact]
    public async Task DrawerCanDismissExample_ShouldStayBusyUntilTheNoteIsSaved_WhenSaveIsClicked()
    {
        var cut = Render<DrawerCanDismissExample>();
        var note = cut.Tb().Dialog("Trip note");
        await cut.Tb().Button("Trip note").ClickAsync();

        var saving = cut.Tb().Button("Save").ClickAsync();

        Assert.True(note.IsBusy);
        await Assert.ThrowsAsync<InvalidOperationException>(note.CancelAsync);
        await saving;
        await note.WaitForClosedAsync();
    }

    [Fact]
    public void OverlayClickExample_ShouldCountAClickOnTheOverlay_WhenTheMapIsLocked()
    {
        var cut = Render<OverlayClickExample>();
        Assert.Empty(cut.FindAll("[data-part=overlay]"));

        cut.Find("input[role=switch]").Change(true);
        cut.Find("[data-part=scrim]").Click();

        Assert.Contains("Clicks caught: 1", cut.Find("output").TextContent);
    }

    [Fact]
    public void OverlayContainedExample_ShouldShowAndHideTheOverlay_WhenItsButtonIsPressed()
    {
        var cut = Render<OverlayContainedExample>();

        Button(cut, "Load the report").Click();
        Assert.NotNull(cut.Find("[data-part=overlay]"));

        Button(cut, "Finish loading").Click();
        Assert.Empty(cut.FindAll("[data-part=overlay]"));
    }

    [Fact]
    public void FocusScopeAutoFocusExample_ShouldShowEachPanel_WhenItsButtonIsPressed()
    {
        var cut = Render<FocusScopeAutoFocusExample>();

        Button(cut, "Focus the marked field").Click();
        Assert.NotNull(cut.Find("[aria-label='Your name']"));

        Button(cut, "Leave focus where it is").Click();
        Assert.NotNull(cut.Find("[aria-label='Your town']"));
        Assert.Empty(cut.FindAll("[aria-label='Your name']"));
    }

    [Fact]
    public void MenuOpenExample_ShouldOpenTheMenu_WhenItsButtonIsPressed()
    {
        var cut = Render<MenuOpenExample>();
        Assert.Empty(cut.FindAll("[role=menu][data-open]"));

        Button(cut, "Show the saved searches").Click();

        Assert.NotNull(cut.Find("[role=menu][data-open]"));
    }
}
