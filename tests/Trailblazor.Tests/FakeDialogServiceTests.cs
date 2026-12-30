using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests;

public class FakeDialogServiceTests : BunitContext
{
    public FakeDialogServiceTests() => this.AddTrailblazor();

    private FakeDialogService Dialogs => Services.GetRequiredService<FakeDialogService>();

    [Fact]
    public void AddTrailblazor_ShouldMakeTheFakeTheDialogService_WhenCalled() =>
        Assert.Same(Dialogs, Services.GetRequiredService<IDialogService>());

    [Fact]
    public async Task AnswerTimeout_ShouldEndTheClickAndFailTheTest_WhenNothingAnswersTheDialog()
    {
        var context = new BunitContext();
        context.Services.AddSingleton<TimeProvider>(new FakeTimeProvider());
        context.AddTrailblazor();
        context.Services.GetRequiredService<FakeDialogService>().AnswerTimeout = TimeSpan.FromMilliseconds(1);
        var page = context.Render<TrailPage>();

        await page.Find("[data-testid=delete]").ClickAsync(new())
            .WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);

        var error = Assert.Throws<TimeoutException>(context.Dispose);
        Assert.StartsWith("The dialog \"Delete trail?\" has waited 0.001 seconds", error.Message);
    }

    [Theory]
    [InlineData("confirm", "The dialog \"Open\"", "Set FakeDialogService.Answer before")]
    [InlineData("prompt", "The dialog \"Open\"", "Set FakeDialogService.AnswerPrompt before")]
    [InlineData("content", "The dialog \"Open\"", "Call FakeDialogService.AnswerWith for RenameDialog before")]
    [InlineData("untitled", "The dialog UntitledDialog ", "Call FakeDialogService.AnswerWith for UntitledDialog before")]
    public async Task AnswerTimeout_ShouldSayHowToAnswerTheDialog_WhenNothingDoes(string kind, string name, string answer)
    {
        var time = new FakeTimeProvider();
        var dialogs = DialogsAt(time);
        Task showing = kind switch
        {
            "confirm" => dialogs.ConfirmAsync("Open", "Open the trail?"),
            "prompt" => dialogs.PromptAsync("Open", "Name"),
            "content" => dialogs.Show<RenameDialog, string>("Open").Result,
            _ => dialogs.ShowAsync<UntitledDialog, string>(),
        };

        time.Advance(TimeSpan.FromSeconds(10));

        Assert.True(showing.IsFaulted);
        var error = await Assert.ThrowsAsync<TimeoutException>(() => showing);
        Assert.StartsWith(name, error.Message);
        Assert.Contains(answer, error.Message);
    }

    [Fact]
    public async Task AnswerTimeout_ShouldLeaveTheDialogToClose_WhenItHasPassed()
    {
        var time = new FakeTimeProvider();
        var dialog = DialogsAt(time).Show<RenameDialog, string>("Rename trail");
        time.Advance(TimeSpan.FromSeconds(10));

        await dialog.CancelAsync();

        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task AnswerTimeout_ShouldStartAgain_WhenTheTestLooksUpTheDialog()
    {
        var time = new FakeTimeProvider();
        var dialogs = DialogsAt(time);
        var asking = dialogs.ConfirmAsync("Delete trail?", "This can't be undone.");

        time.Advance(TimeSpan.FromSeconds(9));
        var confirm = dialogs.LastConfirm();
        time.Advance(TimeSpan.FromSeconds(9));
        await confirm.ConfirmAsync();

        Assert.True(await asking);
    }

    [Fact]
    public async Task AnswerTimeout_ShouldStartAgain_WhenAnotherDialogOpensOrCloses()
    {
        var time = new FakeTimeProvider();
        var dialogs = DialogsAt(time);
        var first = dialogs.ShowAsync<RenameDialog, string>("First");

        time.Advance(TimeSpan.FromSeconds(9));
        var second = dialogs.Show<RenameDialog, string>("Second");
        time.Advance(TimeSpan.FromSeconds(9));
        await second.CancelAsync();
        time.Advance(TimeSpan.FromSeconds(9));
        Assert.False(first.IsFaulted);
        time.Advance(TimeSpan.FromSeconds(1));

        Assert.True(first.IsFaulted);
    }

    [Fact]
    public async Task AnswerTimeout_ShouldStartAgain_WhenTheTestUsesThePage()
    {
        var time = new FakeTimeProvider();
        await using var context = new BunitContext();
        context.Services.AddScoped(provider =>
            new FakeDialogService(provider.GetRequiredService<DialogService>(), time));
        context.AddTrailblazor();
        var tb = context.Render<TrailPage>().Tb();
        var dialog = context.Services.GetRequiredService<IDialogService>().Show<RenameDialog, string>("Rename trail");

        time.Advance(TimeSpan.FromSeconds(9));
        Assert.Empty(tb.Alerts);
        time.Advance(TimeSpan.FromSeconds(9));

        Assert.False(dialog.Result.IsFaulted);
    }

    [Fact]
    public void AnswerTimeout_ShouldLeaveTheDialogWaiting_WhenInfinite()
    {
        var time = new FakeTimeProvider();
        var dialogs = DialogsAt(time);
        dialogs.AnswerTimeout = Timeout.InfiniteTimeSpan;
        var asking = dialogs.ConfirmAsync("Delete trail?", "This can't be undone.");

        time.Advance(TimeSpan.FromHours(1));

        Assert.False(asking.IsCompleted);
    }

    private FakeDialogService DialogsAt(TimeProvider time) => new(Services.GetRequiredService<DialogService>(), time);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Answer_ShouldConfirmOrDenyAQuestion_WhenItAnswersTrueOrFalse(bool answer)
    {
        Dialogs.Answer = _ => answer;

        var said = await Dialogs.AskAsync("Close the plan?", "It has unsaved changes.", "Save", "Don't save");

        Assert.Equal(answer, said);
        Assert.Equal("It has unsaved changes.", Dialogs.LastConfirm().Message);
    }

    [Fact]
    public async Task Answer_ShouldAnswerAConfirmAndAnAlertWithContent_WhenSet()
    {
        Dialogs.Answer = _ => true;
        RenderFragment message = builder => builder.AddContent(0, "Delete Pine Hollow loop?");

        var deleted = await Dialogs.ConfirmAsync("Delete trail?", message);
        await Dialogs.AlertAsync("Deleted", message);

        Assert.True(deleted);
        Assert.Null(Dialogs.LastConfirm().Message);
    }

    [Fact]
    public async Task LastConfirm_ShouldCancelAQuestion_WhenCanceled()
    {
        var asking = Dialogs.AskAsync("Close the plan?", "It has unsaved changes.", "Save", "Don't save");

        await Dialogs.LastConfirm().CancelAsync();

        Assert.Null(await asking);
    }

    [Fact]
    public async Task Last_ShouldGiveTheDialogAClickOpenedToCheckAndClose_WhenItIsStillOpen()
    {
        var page = Render<TrailPage>();

        var click = page.Find("[data-testid=rename]").ClickAsync(new());
        var rename = Dialogs.Last<RenameDialog, string>();
        Assert.Equal(("Rename trail", "Pine Hollow"), (rename.Title, rename.Parameters[nameof(RenameDialog.Name)]));
        await rename.CloseAsync("Eagle Ridge");
        await click;

        Assert.Equal("Renamed to Eagle Ridge", page.Find("output").TextContent);
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Theory]
    [InlineData(true, "Deleted")]
    [InlineData(false, "Kept")]
    public async Task Answer_ShouldConfirmOrCancelAtOnce_WhenSet(bool answer, string status)
    {
        Dialogs.Answer = _ => answer;
        var page = Render<TrailPage>();

        await page.Find("[data-testid=delete]").ClickAsync(new());

        Assert.Equal(status, page.Find("output").TextContent);
        var confirm = Assert.Single(Dialogs.Opened);
        Assert.Equal(("Delete trail?", "This can't be undone."), (confirm.Title, confirm.Message));
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task Opened_ShouldRecordTheOptionsAConfirmOrAlertWasGiven_WhenTheyAreAnswered()
    {
        Dialogs.Answer = _ => true;

        await Dialogs.ConfirmAsync("Delete trail?", "This can't be undone.",
            options: new() { Size = DialogSize.Large });
        await Dialogs.AlertAsync("Deleted", "The trail is gone.", options: new() { Position = DialogPosition.Top });

        Assert.Equal((DialogSize.Large, DialogPosition.Top), (Dialogs.Opened[0].Options.Size,
            Dialogs.Opened[1].Options.Position));
    }

    [Fact]
    public async Task Answer_ShouldLeaveTheConfirmOpenForTheTestToAnswer_WhenItAnswersNull()
    {
        Dialogs.Answer = dialog => dialog.Title == "Delete trail?" ? null : false;
        var page = Render<TrailPage>();

        var click = page.Find("[data-testid=delete]").ClickAsync(new());

        Assert.False(click.IsCompleted);
        var confirm = Dialogs.LastConfirm();
        Assert.Same(confirm, Assert.Single(Dialogs.OpenDialogs));
        await confirm.CloseAsync(true);
        await click;
        Assert.Equal("Deleted", page.Find("output").TextContent);
    }

    [Theory]
    [InlineData("ConfirmAsync", "Deleted")]
    [InlineData("CloseAsync(true)", "Deleted")]
    [InlineData("CloseAsync(false)", "Kept")]
    [InlineData("CancelAsync", "Kept")]
    public async Task LastConfirm_ShouldAnswerYesOnlyWithAConfirmedTrue_WhenTheTestClosesIt(string close,
        string status)
    {
        var page = Render<TrailPage>();
        var click = page.Find("[data-testid=delete]").ClickAsync(new());
        var confirm = Dialogs.LastConfirm();

        await (close switch
        {
            "ConfirmAsync" => confirm.ConfirmAsync(),
            "CloseAsync(true)" => confirm.CloseAsync(true),
            "CloseAsync(false)" => confirm.CloseAsync(false),
            _ => confirm.CancelAsync(),
        });
        await click;

        Assert.Equal(status, page.Find("output").TextContent);
    }

    [Fact]
    public async Task Answer_ShouldCloseAnAlert_WhenItAnswersFalse()
    {
        Dialogs.Answer = _ => false;
        var page = Render<TrailPage>();

        await page.Find("[data-testid=notify]").ClickAsync(new());

        Assert.Equal("Told", page.Find("output").TextContent);
        Assert.Equal("Trail closed", Assert.Single(Dialogs.Opened).Title);
    }

    [Fact]
    public void Last_ShouldThrow_WhenNoDialogOfTheKindWasOpened()
    {
        Dialogs.Show<OtherDialog, string>("Other");

        var error = Assert.Throws<InvalidOperationException>(() => Dialogs.Last<RenameDialog, string>());
        var noConfirm = Assert.Throws<InvalidOperationException>(() => Dialogs.LastConfirm());

        Assert.Equal("No RenameDialog was opened.", error.Message);
        Assert.Equal("No confirm, question or alert was opened.", noConfirm.Message);
    }

    [Fact]
    public async Task Opened_ShouldKeepEveryDialogInOrder_WhenSomeHaveClosed()
    {
        var first = Dialogs.Show<RenameDialog, string>("First");
        var second = Dialogs.ShowDynamic<string>(typeof(OtherDialog), "Second");

        await first.CancelAsync();

        Assert.Equal([first, second], Dialogs.Opened);
        Assert.Equal([second], Dialogs.OpenDialogs);
        Assert.Same(first, Dialogs.Last<RenameDialog, string>());
    }

    [Fact]
    public async Task ShowAsync_ShouldRecordTheDialogForTheTestToClose_WhenItHasNoResult()
    {
        var showing = Dialogs.ShowAsync<NoticeDialog>("Trail notice");

        var notice = Dialogs.Last<NoticeDialog>();
        await notice.CloseAsync(true);

        Assert.True(await showing);
        Assert.Equal("Trail notice", Assert.Single(Dialogs.Opened).Title);
    }

    [Theory]
    [InlineData("ConfirmAsync", true)]
    [InlineData("CloseAsync(true)", true)]
    [InlineData("CloseAsync(false)", false)]
    [InlineData("CancelAsync", false)]
    public async Task Last_ShouldAnswerYesOnlyWithAConfirmedTrue_WhenTheTestClosesADialogWithNoResult(string close,
        bool expected)
    {
        var showing = Dialogs.ShowAsync<NoticeDialog>("Trail notice");
        var notice = Dialogs.Last<NoticeDialog>();

        await (close switch
        {
            "ConfirmAsync" => notice.ConfirmAsync(),
            "CloseAsync(true)" => notice.CloseAsync(true),
            "CloseAsync(false)" => notice.CloseAsync(false),
            _ => notice.CancelAsync(),
        });

        Assert.Equal(expected, await showing);
    }

    [Fact]
    public async Task AnswerWith_ShouldCloseTheDialogWithTheResultAtOnce_WhenTheDialogOpens()
    {
        Dialogs.AnswerWith<RenameDialog, string>("Eagle Ridge");
        var page = Render<TrailPage>();

        await page.Find("[data-testid=rename]").ClickAsync(new());

        Assert.Equal("Renamed to Eagle Ridge", page.Find("output").TextContent);
        Assert.Empty(Dialogs.OpenDialogs);
        var rename = Dialogs.Last<RenameDialog, string>();
        Assert.Equal(("Pine Hollow", null), (rename.Parameters[nameof(RenameDialog.Name)], rename.Message));
    }

    [Fact]
    public async Task AnswerWithCancel_ShouldCancelTheDialogAtOnce_WhenTheDialogOpens()
    {
        Dialogs.AnswerWithCancel<RenameDialog, string>();
        var page = Render<TrailPage>();

        await page.Find("[data-testid=rename]").ClickAsync(new());

        Assert.Equal("Not renamed", page.Find("output").TextContent);
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task AnswerWithCancel_ShouldCancelADialogWithNoResult_WhenItOpens()
    {
        Dialogs.AnswerWithCancel<NoticeDialog>();

        Assert.False(await Dialogs.ShowAsync<NoticeDialog>("Trail notice"));
    }

    [Fact]
    public async Task AnswerWithConfirm_ShouldConfirmADialogWithNoResult_WhenItOpens()
    {
        Dialogs.AnswerWithConfirm<NoticeDialog>();

        Assert.True(await Dialogs.ShowAsync<NoticeDialog>("Trail notice"));
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task AnswerWith_ShouldLeaveTheDialogOpen_WhenTheAnswerIsForAnotherDialog()
    {
        Dialogs.AnswerWith<OtherDialog, string>("Eagle Ridge");

        var showing = Dialogs.ShowAsync<RenameDialog, string>("Rename trail");

        Assert.Single(Dialogs.OpenDialogs);
        await Dialogs.Last<RenameDialog, string>().CancelAsync();
        await showing;
    }

    [Fact]
    public async Task Last_ShouldFindADialogWithABooleanResult_WhenItIsATbDialogContentOfBool()
    {
        var showing = Dialogs.ShowAsync<KeepGoingDialog, bool>("Keep going?");

        await Dialogs.Last<KeepGoingDialog>().CloseAsync(true);

        Assert.True((await showing).Value);
    }

    private sealed class TrailPage : ComponentBase
    {
        private string _status = "";

        [Inject]
        private IDialogService DialogService { get; set; } = default!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            AddButton(builder, 0, "rename", async () =>
            {
                var result = await DialogService.ShowAsync<RenameDialog, string>("Rename trail",
                    parameters => parameters.Set(rename => rename.Name, "Pine Hollow"));
                _status = result.Confirmed ? $"Renamed to {result.Value}" : "Not renamed";
            });
            AddButton(builder, 10, "delete", async () =>
                _status = await DialogService.ConfirmAsync("Delete trail?", "This can't be undone.") ? "Deleted"
                    : "Kept");
            AddButton(builder, 20, "notify", async () =>
            {
                await DialogService.AlertAsync("Trail closed", "Pine Hollow is closed for the winter.");
                _status = "Told";
            });
            builder.OpenElement(30, "output");
            builder.AddContent(31, _status);
            builder.CloseElement();
        }

        private void AddButton(RenderTreeBuilder builder, int sequence, string testId, Func<Task> onClick)
        {
            builder.OpenElement(sequence, "button");
            builder.AddAttribute(sequence + 1, "data-testid", testId);
            builder.AddAttribute(sequence + 2, "onclick", EventCallback.Factory.Create(this, onClick));
            builder.CloseElement();
        }
    }

    private sealed class RenameDialog : TbDialogContent<string>
    {
        [Parameter]
        public string Name { get; set; } = "";
    }

    private sealed class OtherDialog : TbDialogContent<string>;

    private sealed class UntitledDialog : TbDialogContent<string>
    {
        protected override string DefaultTitle => "Untitled";
    }

    private sealed class NoticeDialog : TbDialogContent;

    private sealed class KeepGoingDialog : TbDialogContent<bool>;

    private static string? AtLeastThree(string name) => name.Length < 3 ? "Use at least 3 letters." : null;

    [Fact]
    public async Task AnswerPrompt_ShouldSubmitTheTextOrCancel_WhenSet()
    {
        var dialogs = Services.GetRequiredService<FakeDialogService>();
        dialogs.AnswerPrompt = _ => "Cedar Flats";
        Assert.Equal("Cedar Flats", await dialogs.PromptAsync("Rename trail", "Name", validate: AtLeastThree));

        dialogs.AnswerPrompt = _ => null;

        Assert.Null(await dialogs.PromptAsync("Rename trail", "Name"));
    }

    [Fact]
    public async Task AnswerPrompt_ShouldWaitForTheCheck_WhenTheCheckTakesTime()
    {
        var dialogs = Services.GetRequiredService<FakeDialogService>();
        dialogs.AnswerPrompt = _ => "Oxbow";
        var check = new TaskCompletionSource<string?>();

        var taken = dialogs.PromptAsync("Rename trail", "Name", null, (_, _) => check.Task);
        Assert.False(taken.IsCompleted);
        check.SetResult("That name is taken.");

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => taken);
        Assert.Contains("That name is taken.", refused.Message);
        Assert.Equal("Oxbow", await dialogs.PromptAsync("Rename trail", "Name", null,
            (_, _) => Task.FromResult<string?>(null)));
    }

    [Fact]
    public async Task AskAsync_ShouldReturnTheAnswer_WhenItsMessageIsContent()
    {
        var dialogs = Services.GetRequiredService<FakeDialogService>();
        dialogs.Answer = _ => false;

        Assert.False(await dialogs.AskAsync("Leave the page?", message => message.AddContent(0, "Oxbow has changes."),
            "Save", "Don't save"));
    }

    [Fact]
    public async Task AnswerPrompt_ShouldThrowNamingTheMessage_WhenTheCheckRefusesTheText()
    {
        var dialogs = Services.GetRequiredService<FakeDialogService>();
        dialogs.AnswerPrompt = _ => "Ox";

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            dialogs.PromptAsync("Rename trail", "Name", validate: AtLeastThree));

        Assert.Contains("Use at least 3 letters.", refused.Message);
    }
}
