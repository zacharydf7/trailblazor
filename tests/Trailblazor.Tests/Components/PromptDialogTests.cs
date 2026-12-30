using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class PromptDialogTests : BunitContext
{
    public PromptDialogTests() => this.AddTrailblazor();

    private IDialogService Dialogs => Services.GetRequiredService<IDialogService>();

    private static string? AtLeastThree(string name) => name.Length < 3 ? "Use at least 3 letters." : null;

    [Fact]
    public async Task PromptAsync_ShouldReturnTheText_WhenConfirmed()
    {
        var root = Render<TbRoot>();
        var asking = Dialogs.PromptAsync("Rename trail", "Name", "Cedar");
        var name = root.Tb().TextField("Name");
        Assert.Equal("Cedar", name.Text);

        await name.EnterAsync("Cedar Flats");
        await root.Tb().Dialog("Rename trail").ChooseAsync("OK");

        Assert.Equal("Cedar Flats", await asking);
    }

    [Fact]
    public async Task PromptAsync_ShouldStayOpenAndSayWhy_WhenTheCheckRefusesTheText()
    {
        var root = Render<TbRoot>();
        var asking = Dialogs.PromptAsync("Rename trail", "Name", validate: AtLeastThree);
        var name = root.Tb().TextField("Name");
        await name.EnterAsync("Ox");

        await root.Tb().Dialog("Rename trail").ChooseAsync("OK");

        Assert.True(root.Tb().Dialog("Rename trail").IsOpen);
        Assert.Equal("Use at least 3 letters.", name.Error);
        await name.EnterAsync("Oxbow");
        // Editing the text clears the message until it's submitted again.
        Assert.Null(name.Error);
        await root.Tb().Dialog("Rename trail").ChooseAsync("OK");
        Assert.Equal("Oxbow", await asking);
    }

    [Fact]
    public async Task PromptAsync_ShouldKeepItsConfirmButtonBusyUntilTheAnswer_WhenTheCheckTakesTime()
    {
        var root = Render<TbRoot>();
        List<string> asked = [];
        var answer = new TaskCompletionSource<string?>();
        var asking = Dialogs.PromptAsync("Rename trail", "Name", "Cedar", (text, _) =>
        {
            asked.Add(text);
            return asked.Count == 1 ? answer.Task : Task.FromResult<string?>(null);
        });
        var name = root.Tb().TextField("Name");

        // Enter submits too, and a second one while the check runs asks nothing.
        var submitting = root.Find("input").TriggerEventAsync("ontbenter", EventArgs.Empty);
        await root.Find("input").TriggerEventAsync("ontbenter", EventArgs.Empty);
        Assert.Equal("true", Confirm(root).GetAttribute("aria-busy"));
        answer.SetResult("That name is taken.");
        await submitting;

        Assert.Equal("That name is taken.", name.Error);
        Assert.Null(Confirm(root).GetAttribute("aria-busy"));
        await name.EnterAsync("Cedar Flats");
        await root.Tb().Dialog("Rename trail").ChooseAsync("OK");
        Assert.Equal("Cedar Flats", await asking);
        Assert.Equal(["Cedar", "Cedar Flats"], asked);
    }

    [Fact]
    public async Task PromptAsync_ShouldCancelTheCheckAndIgnoreItsAnswer_WhenTheTextIsEditedMeanwhile()
    {
        var root = Render<TbRoot>();
        CancellationToken token = default;
        var answer = new TaskCompletionSource<string?>();
        var asking = Dialogs.PromptAsync("Rename trail", "Name", "Cedar", (_, cancel) =>
        {
            token = cancel;
            return answer.Task;
        });
        var submitting = root.Find("input").TriggerEventAsync("ontbenter", EventArgs.Empty);

        await root.Find("input").InputAsync("Cedar F");
        await submitting;
        answer.SetResult(null);

        Assert.True(token.IsCancellationRequested);
        Assert.Null(Confirm(root).GetAttribute("aria-busy"));
        Assert.False(asking.IsCompleted);
    }

    [Fact]
    public async Task PromptAsync_ShouldIgnoreTheAnswer_WhenTheTextIsEditedAsItArrives()
    {
        var root = Render<TbRoot>();
        var answer = new TaskCompletionSource<string?>();
        var asking = Dialogs.PromptAsync("Rename trail", "Name", "Cedar", (_, _) => answer.Task);
        var submitting = root.Find("input").TriggerEventAsync("ontbenter", EventArgs.Empty);

        // The answer comes on another thread while the edit runs, so the prompt hears of it only after the edit.
        await root.InvokeAsync(() =>
        {
            var server = new Thread(() => answer.SetResult(null));
            server.Start();
            server.Join();
            root.Find("input").Input("Cedar F");
        });
        await submitting;

        Assert.False(asking.IsCompleted);
        Assert.Equal("Cedar F", root.Find("input").GetAttribute("value"));
    }

    [Fact]
    public async Task PromptAsync_ShouldCancelTheCheck_WhenThePromptIsCanceledMeanwhile()
    {
        var root = Render<TbRoot>();
        CancellationToken token = default;
        var asking = Dialogs.PromptAsync("Rename trail", "Name", "Cedar", (_, cancel) =>
        {
            token = cancel;
            return new TaskCompletionSource<string?>().Task;
        });
        var submitting = root.Find("input").TriggerEventAsync("ontbenter", EventArgs.Empty);

        await root.Tb().Dialog("Rename trail").ChooseAsync("Cancel");
        await submitting;

        Assert.Null(await asking);
        Assert.True(token.IsCancellationRequested);
    }

    private static AngleSharp.Dom.IElement Confirm(IRenderedComponent<TbRoot> root) =>
        root.FindAll("[data-part=actions] button")[1];

    [Fact]
    public async Task PromptAsync_ShouldSubmit_WhenEnterIsPressedInTheField()
    {
        var root = Render<TbRoot>();
        var asking = Dialogs.PromptAsync("Rename trail", "Name", "Ridge loop");

        await root.Tb().TextField("Name").PressEnterAsync();

        Assert.Equal("Ridge loop", await asking);
    }

    [Fact]
    public async Task PromptAsync_ShouldReturnNull_WhenCanceled()
    {
        var root = Render<TbRoot>();
        var asking = Dialogs.PromptAsync("Rename trail", "Name", "Cedar");

        await root.Tb().Dialog("Rename trail").ChooseAsync("Cancel");

        Assert.Null(await asking);
    }

    [Fact]
    public async Task PromptAsync_ShouldAcceptTheText_WhenTheCheckReturnsABlankMessage()
    {
        var root = Render<TbRoot>();
        var asking = Dialogs.PromptAsync("Rename trail", "Name", "Cedar", _ => "");

        await root.Tb().Dialog("Rename trail").ChooseAsync("OK");

        Assert.Equal("Cedar", await asking);
    }

    [Fact]
    public void PromptAsync_ShouldOpenSmallAndIgnoreTheBackdrop_WhenGivenNoOptions()
    {
        _ = Dialogs.PromptAsync("Rename trail", "Name", telemetryName: "rename-trail");

        var options = Services.GetRequiredService<FakeDialogService>().Opened[^1].Options;
        Assert.Equal((DialogSize.Small, false, "rename-trail"),
            (options.Size, options.DismissOnBackdrop, options.TelemetryName));
    }

    [Fact]
    public async Task PromptAsync_ShouldThrow_WhenTheLabelIsBlank()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Dialogs.PromptAsync("Rename trail", " "));
    }
}
