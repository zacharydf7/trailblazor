using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbChatTests : BunitContext
{
    private static readonly ChatAuthor Robin = new("robin", "Robin");
    private static readonly ChatAuthor Sam = new("sam", "Sam");
    private static readonly DateTimeOffset Morning = new(2026, 11, 16, 9, 30, 0, TimeSpan.Zero);
    private readonly List<ChatSend> _sent = [];

    public TbChatTests() => this.AddTrailblazor();

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    private static ChatMessage From(ChatAuthor author, string id, string text) => new(id, author, text, Morning);

    private static string Day(int year, int month, int day) =>
        new DateOnly(year, month, day).ToString("D", System.Globalization.CultureInfo.CurrentCulture);

    [Fact]
    public void Render_ShouldShowEachMessageAsAnArticleNamedByItsAuthorAndTime_WhenGivenMessages()
    {
        var cut = RenderChat([From(Robin, "1", "Meet at the trailhead?"), From(Sam, "2", "Yes, at nine.")]);

        var feed = cut.Find("[role=feed]");
        var articles = cut.FindAll("article[data-part=message]");
        Assert.Equal(("Trip planning", "Messages"),
            (cut.Find("section").GetAttribute("aria-label"), feed.GetAttribute("aria-label")));
        Assert.Equal([("1", "2", false), ("2", "2", true)], articles.Select(article => (article.GetAttribute(
            "aria-posinset"), article.GetAttribute("aria-setsize"), article.HasAttribute("data-own"))));
        var names = articles.Select(article => article.GetAttribute("aria-labelledby")!.Split(' ')
            .Select(id => cut.Find($"#{id}").TextContent).ToList()).ToList();
        Assert.Equal(("Robin", "Sam"), (names[0][^2], names[1][^2]));
    }

    [Fact]
    public void Render_ShouldLabelEachDayInTheChatsTimeZone_WhenMessagesSpanTwoDays()
    {
        var tokyo = TimeZoneInfo.CreateCustomTimeZone("Tokyo", TimeSpan.FromHours(9), "Tokyo", "Tokyo");

        var cut = RenderChat([From(Robin, "1", "Evening."), From(Sam, "2", "Past midnight here.") with
        {
            Sent = Morning.AddHours(6),
        }, From(Robin, "3", "Get some sleep.") with { Sent = Morning.AddHours(7) }],
            parameters => parameters.Add(chat => chat.TimeZone, tokyo));

        var articles = cut.FindAll("article[data-part=message]");
        Assert.Equal([("2026-11-16", Day(2026, 11, 16)), ("2026-11-17", Day(2026, 11, 17)), (null, null)],
            articles.Select(article => article.QuerySelector("[data-part=day]")).Select(day =>
                (day?.GetAttribute("datetime"), day?.TextContent)));
        var names = articles.Select(article => article.GetAttribute("aria-labelledby")!.Split(' ')
            .Select(id => cut.Find($"#{id}").TextContent).ToList()).ToList();
        Assert.Equal([Day(2026, 11, 17), "Sam"], names[1][..2]);
        Assert.Equal("Robin", names[2][0]);
    }

    [Fact]
    public void Render_ShouldHideTheAuthorOfALaterMessageInARunOnlyFromSight_WhenOneAuthorSendsSeveralInADay()
    {
        var cut = RenderChat([From(Robin, "1", "Meet at the trailhead?"), From(Robin, "2", "At nine?"),
            From(Sam, "3", "Yes."), From(Robin, "4", "Great."), From(Robin, "5", "On my way.") with
            {
                Sent = Morning.AddDays(1),
            }]);

        var articles = cut.FindAll("article[data-part=message]");
        Assert.Equal([false, true, false, false, false], articles.Select(article => article
            .QuerySelector("[data-part=author]")!.ClassList.Contains("tb-visually-hidden")));
        Assert.Equal([false, true, false, false, false],
            articles.Select(article => article.ClassList.Contains("tb-chat__message--grouped")));
        var name = articles[1].GetAttribute("aria-labelledby")!.Split(' ').Select(id => cut.Find($"#{id}").TextContent);
        Assert.Equal("Robin", name.First());
    }

    [Fact]
    public void Render_ShouldShowAnAvatarBesideEachRunFromOthersOnly_WhenShowAvatarsIsOn()
    {
        var ada = new ChatAuthor("ada", "Ada Lovelace") { Avatar = "ada.png" };
        ChatMessage[] messages = [From(ada, "1", "Morning."), From(ada, "2", "Ready?"), From(Sam, "3", "Yes."),
            From(Robin, "4", "Me too.")];

        var plain = RenderChat(messages);
        var cut = RenderChat(messages, parameters => parameters.Add(chat => chat.ShowAvatars, true));

        Assert.Empty(plain.FindAll("[data-part=avatar]"));
        var avatars = cut.FindAll("article[data-part=message]")
            .Select(article => article.QuerySelector("[data-part=avatar]")).ToList();
        Assert.Equal([true, false, false, true], avatars.Select(avatar => avatar is not null));
        Assert.Equal(("true", "ada.png"), (avatars[0]!.GetAttribute("aria-hidden"),
            avatars[0]!.QuerySelector("img")!.GetAttribute("src")));
        Assert.Equal(("true", "R"), (avatars[3]!.GetAttribute("aria-hidden"),
            avatars[3]!.QuerySelector("[data-part=initials]")!.TextContent));
    }

    [Fact]
    public void Render_ShouldFormatAMarkdownMessageAndReadOutItsWords_WhenItIsMarkdown()
    {
        var cut = RenderChat([From(Robin, "1", "Meet at the trailhead?")]);

        cut.Render(parameters => parameters.Add(chat => chat.Messages, [From(Robin, "1", "Meet at the trailhead?"),
            From(Robin, "2", "Bring **water** and:\n\n- a map\n- a jacket") with { IsMarkdown = true }]));

        var body = cut.FindAll("[data-part=body]")[1];
        Assert.Equal("water", body.QuerySelector("strong")?.TextContent);
        Assert.Equal(["a map", "a jacket"], body.QuerySelectorAll("li").Select(item => item.TextContent));
        Assert.Contains("tb-chat__body--markdown", body.ClassList);
        Assert.Null(cut.FindAll("[data-part=body]")[0].QuerySelector("p"));
        Assert.Equal(["Robin: Bring water and:\na map\na jacket"], Announcer.Polite);
    }

    [Fact]
    public void ChatDriver_ShouldReadAMarkdownMessagesBlocksOneToALine_WhenItHasSeveral()
    {
        var cut = RenderChat([From(Sam, "1", "## Plan\n\nBring  **water**:\n\n- a map\n- a jacket") with
        {
            IsMarkdown = true,
        }]);

        Assert.Equal(["Sam: Plan\nBring  water:\na map\na jacket"], cut.Tb().Chat().Messages);
    }

    [Theory]
    [InlineData(false, "\n```")]
    [InlineData(true, "")]
    public void Render_ShouldShowATableAndABlockOfCode_WhenAMarkdownMessageHasThem(bool streaming, string end)
    {
        var cut = RenderChat([From(Sam, "1", $"| Trail | Miles |\n| --- | --- |\n| Pine | 3 |\n\n```sh\ncp a b\nls{end}")
            with { IsMarkdown = true, IsStreaming = streaming }]);

        var body = cut.Find("[data-part=body]");
        Assert.Equal(["Trail", "Miles"], body.QuerySelectorAll("div[data-scroll-name=Table] > table th")
            .Select(cell => cell.TextContent));
        Assert.Equal("cp a b\nls", body.QuerySelector("pre[data-scroll-name=Code] > code")?.TextContent);
        Assert.Equal(["Sam: Trail\nMiles\nPine\n3\ncp a b\nls"], cut.Tb().Chat().Messages);
    }

    [Fact]
    public void Render_ShouldOpenAMarkdownMessagesLinksInANewTab_WhenItIsMarkdown()
    {
        var cut = RenderChat([From(Sam, "1", "See [the map](https://example.com/map).") with { IsMarkdown = true }]);

        var link = cut.Find("[data-part=body] a");
        Assert.Equal(("https://example.com/map", "_blank", "noopener noreferrer"),
            (link.GetAttribute("href"), link.GetAttribute("target"), link.GetAttribute("rel")));
    }

    [Fact]
    public void Render_ShouldKeepHtmlInAMarkdownMessageFromBecomingMarkup_WhenItIsMarkdown()
    {
        var cut = RenderChat([From(Sam, "1", "<img src=x onerror=alert(1)> <script>alert(2)</script> <b>hi</b> "
            + "[link](javascript:alert(3))") with { IsMarkdown = true }]);

        var body = cut.Find("[data-part=body]");
        Assert.Empty(body.QuerySelectorAll("img, script, [onerror]"));
        Assert.DoesNotContain(body.QuerySelectorAll("a"), link => link.GetAttribute("href")?.StartsWith("javascript")
            == true);
    }

    [Fact]
    public void Status_ShouldShowUnderEachMessageAndReadOutAFailure_WhenItChanges()
    {
        var cut = RenderChat([From(Sam, "1", "Here's the route") with { Status = ChatMessageStatus.Failed },
            From(Sam, "2", "Can we start earlier?") with { Status = ChatMessageStatus.Sending }]);
        var before = Announcer.Polite.Count;

        cut.Render(parameters => parameters.Add(chat => chat.Messages,
        [
            From(Sam, "1", "Here's the route") with { Status = ChatMessageStatus.Failed },
            From(Sam, "2", "Can we start earlier?") with { Status = ChatMessageStatus.Failed },
            From(Robin, "3", "Sure."),
        ]));
        cut.Render(parameters => parameters.Add(chat => chat.TypingAuthors, [Robin]));

        Assert.Equal(0, before);
        Assert.Equal([("failed", "Not sent"), ("failed", "Not sent")], cut.FindAll("[data-part=status]")
            .Select(status => (status.GetAttribute("data-status"), status.QuerySelector("span")!.TextContent)));
        Assert.Empty(cut.FindAll("[data-part=retry]"));
        Assert.Equal(["Robin: Sure.", "A message wasn't sent.", "Robin is typing…"], Announcer.Polite);
    }

    [Fact]
    public void Status_ShouldNotReadOutAFailedMessage_WhenItComesInHistoryLoadedLater()
    {
        var cut = RenderChat([]);

        cut.Render(parameters => parameters.Add(chat => chat.Messages,
            [From(Sam, "1", "Here's the route") with { Status = ChatMessageStatus.Failed },
                From(Robin, "2", "Thanks")]));

        Assert.Equal(["Robin: Thanks"], Announcer.Polite);
    }

    [Fact]
    public void Retry_ShouldIgnoreASecondPress_WhenTheAppIsStillHandlingTheFirst()
    {
        var retries = 0;
        var handled = new TaskCompletionSource();
        var cut = RenderChat([From(Sam, "1", "Here's the route") with { Status = ChatMessageStatus.Failed }],
            parameters => parameters.Add(chat => chat.OnRetry, async (ChatMessage _) =>
            {
                retries++;
                await handled.Task;
            }));

        cut.Find("[data-part=retry]").Click();
        var waiting = cut.Find("[data-part=retry]").HasAttribute("disabled");
        cut.Find("[data-part=retry]").Click();
        handled.SetResult();

        Assert.Equal(1, retries);
        Assert.True(waiting);
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-part=retry]").HasAttribute("disabled")));
    }

    [Fact]
    public async Task Retry_ShouldRaiseOnRetryWithTheMessage_WhenItsButtonIsPressed()
    {
        ChatMessage? retried = null;
        var failed = From(Sam, "2", "Can we start earlier?") with { Status = ChatMessageStatus.Failed };
        var cut = RenderChat([From(Sam, "1", "Here's the route") with { Status = ChatMessageStatus.Sent }, failed],
            parameters => parameters.Add(chat => chat.OnRetry, (ChatMessage message) => retried = message));

        await cut.Tb().Chat().RetryAsync("Can we start earlier?");

        Assert.Equal(failed, retried);
        Assert.Equal("Sent", cut.Find("[data-part=status][data-status=sent]").TextContent.Trim());
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Chat().RetryAsync("Here's the route"));
    }

    [Fact]
    public void Messages_ShouldReadOutOnlyNewOnesFromOthers_WhenTheyArrive()
    {
        var cut = RenderChat([From(Robin, "1", "Meet at the trailhead?")]);

        cut.Render(parameters => parameters.Add(chat => chat.Messages,
            [From(Robin, "1", "Meet at the trailhead?"), From(Sam, "2", "Yes, at nine."), From(Robin, "3", "Great.")]));

        Assert.Equal(["Robin: Great."], Announcer.Polite);
    }

    [Fact]
    public async Task Stop_ShouldTakeTheSendButtonsPlaceAndRaiseOnStop_WhenAReplyStreams()
    {
        var stops = 0;
        var partial = From(Robin, "1", "The trail") with { IsStreaming = true };
        var cut = RenderChat([partial], parameters => parameters.Add(chat => chat.OnStop, () => stops++));
        var stop = (cut.Find("[data-part=send][data-stop]").TextContent.Trim(),
            cut.Find("[data-part=send]").GetAttribute("type"));

        await cut.Find("[data-part=input]").InputAsync(new ChangeEventArgs { Value = "And the ford?" });
        await cut.Find("[data-part=composer]").SubmitAsync();
        await cut.Tb().Chat().StopAsync();
        cut.Render(parameters => parameters.Add(chat => chat.Messages, [partial with { IsStreaming = false }]));

        Assert.Equal((("Stop", "button"), 1), (stop, stops));
        Assert.Empty(_sent);
        Assert.Equal(("Send", "submit", false), (cut.Find("[data-part=send]").TextContent.Trim(),
            cut.Find("[data-part=send]").GetAttribute("type"), cut.Find("[data-part=send]").HasAttribute("disabled")));
    }

    [Fact]
    public async Task Suggestions_ShouldBeFoundByTheirTextAsOneLine_WhenTheTextHoldsLineBreaks()
    {
        List<string> picked = [];
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.Suggestions, ["Not\n    yet"])
            .Add(chat => chat.OnSuggestion, (string suggestion) => picked.Add(suggestion)));

        await cut.Tb().Chat().ChooseSuggestionAsync("Not yet");

        Assert.Equal(["Not\n    yet"], picked);
    }

    [Fact]
    public async Task Suggestions_ShouldRaiseOnSuggestionWithTheText_WhenOneIsPicked()
    {
        List<string> picked = [];
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.Suggestions, ["Yes, book it", "Not yet"])
            .Add(chat => chat.OnSuggestion, (string suggestion) => picked.Add(suggestion)));

        await cut.Tb().Chat().ChooseSuggestionAsync("Not yet");

        var group = cut.Find("[data-part=suggestions]");
        Assert.Equal(("group", "Suggestions"), (group.GetAttribute("role"), group.GetAttribute("aria-label")));
        Assert.Equal(["Not yet"], picked);
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task Suggestions_ShouldSendTheTextAndKeepTheBox_WhenOneIsPickedWithoutOnSuggestion()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.Suggestions, ["Yes, book it"]));
        await cut.Find("[data-part=input]").InputAsync(new ChangeEventArgs { Value = "Half written" });

        await cut.Tb().Chat().ChooseSuggestionAsync("Yes, book it");

        Assert.Equal("Yes, book it", _sent.Single().Text);
        Assert.Equal("Half written", cut.Find("[data-part=input]").GetAttribute("value"));
    }

    [Fact]
    public async Task ChooseSuggestionAsync_ShouldThrow_WhenTheChatHasNoSuchSuggestionOrIsDisabled()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.Suggestions, ["Yes, book it"]));

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Chat().ChooseSuggestionAsync("Maybe"));
        cut.Render(parameters => parameters.Add(chat => chat.Disabled, true));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Chat().ChooseSuggestionAsync("Yes, book it"));
    }

    [Fact]
    public async Task Suggestions_ShouldWaitAndStayFocusable_WhenAReplyStreamsInAChatWithOnStop()
    {
        var cut = RenderChat([From(Robin, "1", "The trail") with { IsStreaming = true }], parameters => parameters
            .Add(chat => chat.Suggestions, ["Yes, book it"]).Add(chat => chat.OnStop, () => { }));

        var button = cut.Find("[data-part=suggestion]");
        button.Click();

        Assert.Empty(_sent);
        Assert.Equal(("true", null), (button.GetAttribute("aria-disabled"), button.GetAttribute("disabled")));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Chat().ChooseSuggestionAsync("Yes, book it"));
    }

    [Fact]
    public async Task Stop_ShouldNotShow_WhenTheChatHasNoOnStop()
    {
        var cut = RenderChat([From(Robin, "1", "The trail") with { IsStreaming = true }]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Chat().StopAsync());
        Assert.Single(cut.FindAll("[data-part=send]"));
    }

    [Fact]
    public void Streaming_ShouldReadOutTheReplyOnceAndMarkItBusyMeanwhile_WhenItStopsStreaming()
    {
        var cut = RenderChat([]);
        var partial = From(Robin, "1", "The trail") with { IsStreaming = true };

        cut.Render(parameters => parameters.Add(chat => chat.Messages, [partial]));
        var busy = (cut.Find("[role=feed]").GetAttribute("aria-busy"), cut.Find("article").GetAttribute("aria-busy"));
        cut.Render(parameters => parameters.Add(chat => chat.Messages, [partial with { Text = "The trail is open." }]));
        cut.Render(parameters => parameters.Add(chat => chat.Messages,
            [partial with { Text = "The trail is open.", IsStreaming = false }]));

        Assert.Equal(("true", "true"), busy);
        Assert.Equal(["Robin: The trail is open."], Announcer.Polite);
        Assert.Equal("false", cut.Find("[role=feed]").GetAttribute("aria-busy"));
    }

    [Fact]
    public async Task Send_ShouldRaiseOnSendWithTheTrimmedTextAndClearTheBox_WhenSubmitted()
    {
        var cut = RenderChat([]);

        cut.Find("[data-part=input]").Input("  See you there  ");
        await cut.Find("form").SubmitAsync();

        Assert.Equal(("See you there", 0), (_sent.Single().Text, _sent.Single().Files.Count));
        Assert.Equal(("", "1"), (cut.Find("[data-part=input]").GetAttribute("value"),
            cut.Find("section").GetAttribute("data-commits")));
    }

    [Fact]
    public async Task Send_ShouldDoNothingAndStayOff_WhenTheBoxIsBlank()
    {
        var cut = RenderChat([]);

        cut.Find("[data-part=input]").Input("   ");
        await cut.Find("form").SubmitAsync();

        Assert.Empty(_sent);
        Assert.True(cut.Find("[data-part=send]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Attach_ShouldSendTheChosenFilesAndLetOneBeRemoved_WhenFilesAreChosen()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.AllowAttachments, true));

        await cut.Tb().Chat().AttachAsync(InputFileContent.CreateFromText("Day one", "route.txt"),
            InputFileContent.CreateFromText("Day two", "camps.txt"));
        await cut.Find("[data-part=chosen] [data-part=remove]").ClickAsync(new());
        await cut.Find("form").SubmitAsync();

        Assert.Equal(["camps.txt"], _sent.Single().Files.Select(file => file.Name));
        Assert.Empty(cut.FindAll("[data-part=chosen]"));
    }

    [Fact]
    public async Task Attach_ShouldAddToTheFilesAlreadyChosen_WhenFilesAreChosenAgain()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.AllowAttachments, true));
        var chat = cut.Tb().Chat();
        var route = InputFileContent.CreateFromText("Day one", "route.txt");

        await chat.AttachAsync(route);
        await chat.AttachAsync(route, InputFileContent.CreateFromText("Day two", "camps.txt"));

        Assert.Equal(["route.txt", "camps.txt"], chat.Attachments);
        Assert.Equal(["route.txt is already in the list."], chat.Rejected);
    }

    [Fact]
    public async Task Attach_ShouldLeaveOutEachFilePastALimitAndSayWhy_WhenTheChatHasLimits()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.AllowAttachments, true)
            .Add(chat => chat.Accept, ".txt").Add(chat => chat.MaxFileSize, 1_000).Add(chat => chat.MaxFiles, 1)
            .Add(chat => chat.Labels, new ChatLabels { Files = new() { TooManyOne = "One file a message." } }));
        var chat = cut.Tb().Chat();

        await chat.AttachAsync(InputFileContent.CreateFromText("Day one", "route.gpx"),
            InputFileContent.CreateFromText(new string('a', 1_001), "diary.txt"),
            InputFileContent.CreateFromText("Day one", "route.txt"),
            InputFileContent.CreateFromText("Day two", "camps.txt"));

        string[] reasons = ["route.gpx isn't one of .txt.", "diary.txt is larger than 1 KB.", "One file a message."];
        Assert.Equal(["route.txt"], chat.Attachments);
        Assert.Equal(reasons, chat.Rejected);
        var input = cut.Find("[data-part=attach] input");
        Assert.Equal(".txt", input.GetAttribute("accept"));
        Assert.Equal(cut.Find("[data-part=rejected]").Id, input.GetAttribute("aria-describedby"));
        Assert.Equal([$"1 file chosen. {string.Join(" ", reasons)}"], Announcer.Polite);
    }

    // .NET 11 reports a canceled picker this way.
    [Fact]
    public async Task Attach_ShouldChangeAndSayNothing_WhenTheChoiceIsEmpty()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.AllowAttachments, true)
            .Add(chat => chat.Accept, ".txt"));
        var chat = cut.Tb().Chat();
        await chat.AttachAsync(InputFileContent.CreateFromText("Day one", "route.txt"),
            InputFileContent.CreateFromText("Day one", "route.gpx"));

        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new([])));

        Assert.Equal(["route.txt"], chat.Attachments);
        Assert.Equal(["route.gpx isn't one of .txt."], chat.Rejected);
        Assert.Equal(["1 file chosen. route.gpx isn't one of .txt."], Announcer.Polite);
    }

    [Fact]
    public async Task Send_ShouldTakeTheReasonsAway_WhenAFileWasLeftOut()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.AllowAttachments, true)
            .Add(chat => chat.Accept, ".txt"));
        var chat = cut.Tb().Chat();
        await chat.AttachAsync(InputFileContent.CreateFromText("Day one", "route.gpx"));

        await chat.SendAsync("No route yet");

        Assert.Empty(chat.Rejected);
        Assert.Null(cut.Find("[data-part=attach] input").GetAttribute("aria-describedby"));
    }

    [Fact]
    public async Task Attach_ShouldListTheChosenFilesInANamedChipGroup_WhenFilesAreChosen()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.AllowAttachments, true));

        await cut.Tb().Chat().AttachAsync(InputFileContent.CreateFromText("Day one", "route.txt"));

        var chosen = cut.Find("[data-part=chosen]");
        Assert.Equal(("list", "Attachments"), (chosen.GetAttribute("role"), chosen.GetAttribute("aria-label")));
        Assert.Contains("tb-chip-group", chosen.ClassList);
    }

    [Fact]
    public void Typing_ShouldNameWhoIsTyping_WhenGivenAuthors()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.TypingAuthors, [Robin]));
        var one = cut.Find("[data-part=typing]").TextContent;

        cut.Render(parameters => parameters.Add(chat => chat.TypingAuthors, [Robin, Sam]));

        Assert.Equal(("Robin is typing…", "Robin and Sam are typing…"),
            (one, cut.Find("[data-part=typing]").TextContent));
    }

    [Fact]
    public void Typing_ShouldBeReadOutOnceUntilTheirMessageArrives_WhenSomeoneStartsTyping()
    {
        var alex = new ChatAuthor("alex", "Alex");
        List<ChatMessage> messages = [From(Sam, "1", "Who's in?")];
        var cut = RenderChat([.. messages], parameters => parameters.Add(chat => chat.TypingAuthors, [alex]));

        // Alex was typing before the chat showed. Robin stops and starts again before the message, and after it.
        Show(alex);
        Show(alex, Robin);
        Show();
        Show(Robin);
        Assert.Equal(["Alex and Robin are typing…"], Announcer.Polite);
        // The app can still show Robin as typing when the message comes.
        messages.Add(From(Robin, "2", "Me"));
        Show(Robin);
        Show(Robin);
        Show();
        Assert.Equal(["Alex and Robin are typing…", "Robin: Me"], Announcer.Polite);
        Show(Robin);
        Assert.Equal("Robin is typing…", Announcer.Polite[^1]);

        // In another conversation, who is typing already isn't news, and who starts is.
        messages = [From(Sam, "9", "Hi")];
        Show(alex);
        Show();
        Show(Robin);
        Assert.Equal(["Alex and Robin are typing…", "Robin: Me", "Robin is typing…", "Robin is typing…"],
            Announcer.Polite);

        void Show(params ChatAuthor[] typing) => cut.Render(parameters => parameters
            .Add(chat => chat.Messages, [.. messages]).Add(chat => chat.TypingAuthors, typing));
    }

    [Fact]
    public void Messages_ShouldNotReadOutOlderOnes_WhenTheyAreLoadedBeforeTheNewest()
    {
        var cut = RenderChat([From(Robin, "5", "See you there.")]);

        cut.Render(parameters => parameters.Add(chat => chat.Messages,
            [From(Robin, "3", "Which trail?"), From(Robin, "4", "The ridge."), From(Robin, "5", "See you there.")]));

        Assert.Empty(Announcer.Polite);
    }

    [Fact]
    public void Messages_ShouldReadOutOnlyTheNewest_WhenAHistoryArrivesAfterTheChatShowedNone()
    {
        var cut = RenderChat([]);

        cut.Render(parameters => parameters.Add(chat => chat.Messages,
            [From(Robin, "1", "Which trail?"), From(Robin, "2", "The ridge.")]));

        Assert.Equal(["Robin: The ridge."], Announcer.Polite);
    }

    [Fact]
    public async Task LoadOlder_ShouldPrependTheMessagesQuietlyAndKeepTheFeedBusyMeanwhile_WhenHasOlderIsOn()
    {
        var loads = 0;
        var loaded = new TaskCompletionSource();
        var cut = RenderChat([From(Robin, "3", "See you there.")], parameters => parameters
            .Add(chat => chat.HasOlder, true).Add(chat => chat.OnLoadOlder, async () =>
            {
                loads++;
                await loaded.Task;
            }));
        var before = cut.Find("[role=feed]").GetAttribute("aria-busy");

        var loading = cut.Tb().Chat().LoadOlderAsync();
        var during = cut.Find("[role=feed]").GetAttribute("aria-busy");
        Assert.Equal("true", cut.Find("[data-part=loading]").GetAttribute("aria-hidden"));
        cut.Render(parameters => parameters.Add(chat => chat.Messages,
            [From(Robin, "1", "Which trail?"), From(Robin, "2", "The ridge."), From(Robin, "3", "See you there.")]));
        loaded.SetResult();
        await loading;

        Assert.Equal((1, "false", "true", "false"),
            (loads, before, during, cut.Find("[role=feed]").GetAttribute("aria-busy")));
        Assert.Empty(cut.FindAll("[data-part=loading]"));
        Assert.Equal(["Robin: Which trail?", "Robin: The ridge.", "Robin: See you there."], cut.Tb().Chat().Messages);
        Assert.Empty(Announcer.Polite);
    }

    [Fact]
    public async Task LoadOlder_ShouldReadOutNoneOfTheHistory_WhenTheChatHadNoMessages()
    {
        var loaded = new TaskCompletionSource();
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.HasOlder, true)
            .Add(chat => chat.OnLoadOlder, () => loaded.Task));

        var loading = cut.Tb().Chat().LoadOlderAsync();
        cut.Render(parameters => parameters.Add(chat => chat.Messages,
            [From(Robin, "1", "Which trail?"), From(Robin, "2", "The ridge.")]));
        loaded.SetResult();
        await loading;

        Assert.Equal(2, cut.Tb().Chat().Messages.Count);
        Assert.Empty(Announcer.Polite);
    }

    [Fact]
    public async Task LoadOlder_ShouldRunOneLoadAtATime_WhenAskedAgainWhileOneRuns()
    {
        var loads = 0;
        var loaded = new TaskCompletionSource();
        var cut = RenderChat([From(Robin, "3", "See you there.")], parameters => parameters
            .Add(chat => chat.HasOlder, true).Add(chat => chat.OnLoadOlder, async () =>
            {
                if (++loads == 1)
                {
                    await loaded.Task;
                }
            }));

        var first = cut.Tb().Chat().LoadOlderAsync();
        await cut.Tb().Chat().LoadOlderAsync();
        var during = loads;
        loaded.SetResult();
        await first;
        await cut.Tb().Chat().LoadOlderAsync();

        Assert.Equal((1, 2), (during, loads));
    }

    [Fact]
    public async Task LoadOlder_ShouldRequestNothing_WhenHasOlderTurnsOff()
    {
        var loads = 0;
        var cut = RenderChat([From(Robin, "3", "See you there.")], parameters => parameters
            .Add(chat => chat.HasOlder, true).Add(chat => chat.OnLoadOlder, () => loads++));
        var events = JSInterop.Invocations["createChat"].Select(call => call.Arguments[1])
            .OfType<DotNetObjectReference<ChatEvents>>().Single().Value;
        var offered = cut.Find("[role=feed]").HasAttribute("data-older");

        cut.Render(parameters => parameters.Add(chat => chat.HasOlder, false));
        await cut.InvokeAsync(events.OnLoadOlder);
        var helper = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Chat().LoadOlderAsync());

        Assert.Equal((true, false, 0), (offered, cut.Find("[role=feed]").HasAttribute("data-older"), loads));
        Assert.Equal("This chat has no older messages to load: HasOlder is off, or it has no OnLoadOlder.",
            helper.Message);
    }

    [Fact]
    public async Task Send_ShouldTakeOneSendAtATimeAndKeepWhatIsTypedMeanwhile_WhenOnSendIsSlow()
    {
        var answer = new TaskCompletionSource();
        var cut = Render<TbChat>(parameters => parameters.Add(chat => chat.AriaLabel, "Trip planning")
            .Add(chat => chat.OnSend, async (ChatSend send) =>
            {
                _sent.Add(send);
                await answer.Task;
            }));

        cut.Find("[data-part=input]").Input("First");
        var first = cut.Find("form").SubmitAsync();
        cut.Find("[data-part=input]").Input("Second");
        var second = cut.Find("form").SubmitAsync();
        var third = cut.Find("form").SubmitAsync();
        answer.SetResult();
        await Task.WhenAll(first, second, third);

        Assert.Equal(["First"], _sent.Select(send => send.Text));
        Assert.Equal("Second", cut.Find("[data-part=input]").GetAttribute("value"));
    }

    [Fact]
    public async Task Attach_ShouldBeOff_WhenOnSendIsStillRunning()
    {
        var answer = new TaskCompletionSource();
        var cut = Render<TbChat>(parameters => parameters.Add(chat => chat.AriaLabel, "Trip planning")
            .Add(chat => chat.AllowAttachments, true).Add(chat => chat.OnSend, async (ChatSend send) => await answer.Task));

        cut.Find("[data-part=input]").Input("Here's the route");
        var sending = cut.Find("form").SubmitAsync();
        var during = (cut.Find("input[type=file]").HasAttribute("disabled"),
            cut.Find("[data-part=attach]").GetAttribute("aria-disabled"));
        var helper = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Chat().AttachAsync(InputFileContent.CreateFromText("Day one", "route.txt")));
        answer.SetResult();
        await sending;

        Assert.Equal((true, "true", "This chat is still sending; attach once OnSend has run."),
            (during.Item1, during.Item2, helper.Message));
        Assert.False(cut.Find("input[type=file]").HasAttribute("disabled"));
    }

    [Fact]
    public void Time_ShouldShowInTheChatsTimeZone_WhenOneIsGiven()
    {
        var tokyo = TimeZoneInfo.CreateCustomTimeZone("Tokyo", TimeSpan.FromHours(9), "Tokyo", "Tokyo");

        var cut = RenderChat([From(Robin, "1", "Morning.")], parameters => parameters.Add(chat => chat.TimeZone, tokyo));

        Assert.Equal(Morning.ToOffset(TimeSpan.FromHours(9)).ToString("t", System.Globalization.CultureInfo.CurrentCulture),
            cut.Find("[data-part=time]").TextContent);
    }

    [Fact]
    public void Attachments_ShouldShowAsLinks_WhenAMessageHasFiles()
    {
        var cut = RenderChat([From(Robin, "1", "The map") with
        {
            Attachments = [new ChatAttachment("map.pdf", "https://example.com/map.pdf")],
        }]);

        var link = cut.Find("[data-part=attachment]");
        Assert.Equal(("map.pdf", "https://example.com/map.pdf"), (link.TextContent, link.GetAttribute("href")));
    }

    [Fact]
    public void Composer_ShouldBeLeftOut_WhenShowComposerIsOff()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.ShowComposer, false));

        Assert.Empty(cut.FindAll("[data-part=composer]"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenItHasNoAriaLabel()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbChat>());

        Assert.Equal("TbChat needs an AriaLabel.", thrown.Message);
    }

    [Fact]
    public void MessageEndTemplate_ShouldShowUnderEachMessageAndNotBeReadOut_WhenGiven()
    {
        var cut = RenderChat([From(Robin, "1", "The ridge.")], parameters => parameters
            .Add(chat => chat.MessageEndTemplate, message => $"Rate {message.Id}"));

        cut.Render(parameters => parameters.Add(chat => chat.Messages,
            [From(Robin, "1", "The ridge."), From(Robin, "2", "At nine.")]));

        Assert.Equal(["Rate 1", "Rate 2"], cut.FindAll("[data-part=message-end]").Select(end => end.TextContent));
        Assert.Equal("Rate 1", cut.Tb().Chat().Message("The ridge.").QuerySelector("[data-part=message-end]")!
            .TextContent);
        Assert.Equal(["Robin: At nine."], Announcer.Polite);
    }

    [Fact]
    public void EmptyContent_ShouldShowOnlyWhileThereAreNoMessagesAndNoneToCome_WhenGiven()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.EmptyContent, "How can I help?")
            .Add(chat => chat.HasOlder, true).Add(chat => chat.OnLoadOlder, () => { }));
        var toCome = cut.FindAll("[data-part=empty]").Count;

        cut.Render(parameters => parameters.Add(chat => chat.HasOlder, false));
        var none = cut.Find("section > [data-part=empty]").TextContent;
        Assert.Empty(cut.FindAll("[role=feed]"));
        cut.Render(parameters => parameters.Add(chat => chat.Messages, [From(Sam, "1", "Hello.")]));

        Assert.Equal((0, "How can I help?", 0), (toCome, none, cut.FindAll("[data-part=empty]").Count));
    }

    [Fact]
    public async Task Draft_ShouldFollowBothTheBoxAndTheApp_WhenBound()
    {
        var draft = "Yes, if";
        var cut = RenderChat([], parameters => parameters.Bind(chat => chat.Draft, draft, text => draft = text!));
        var chat = cut.Tb().Chat();
        var given = chat.Draft;

        await chat.TypeAsync("Yes, at nine");
        var typed = draft;
        cut.Render(parameters => parameters.Add(each => each.Draft, "See you"));
        var set = chat.Draft;
        await chat.SendAsync("See you there");

        Assert.Equal(("Yes, if", "Yes, at nine", "See you", "", ""), (given, typed, set, draft, chat.Draft));
        Assert.Equal(["See you there"], _sent.Select(send => send.Text));
    }

    [Fact]
    public async Task Draft_ShouldShowTheTextAgain_WhenTheAppPutsItBackAsItIsSent()
    {
        var cut = Render<OfflineChat>();
        var chat = cut.Tb().Chat();

        await chat.SendAsync("Yes, at nine");

        Assert.Equal("Yes, at nine", chat.Draft);
    }

    [Fact]
    public async Task SendAsync_ShouldSendTheNextMessage_WhenDraftChangedThrewForTheOneBefore()
    {
        var fail = true;
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.DraftChanged, (string text) =>
        {
            if (text == "" && fail)
            {
                throw new InvalidOperationException("Storage is full.");
            }
        }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Chat().SendAsync("Yes"));
        fail = false;

        await cut.Tb().Chat().SendAsync("Yes, at nine");

        Assert.Equal("Yes, at nine", _sent[^1].Text);
    }

    [Fact]
    public async Task Feed_ShouldBeABusyFeed_WhenTheFirstMessagesLoad()
    {
        TaskCompletionSource loaded = new();
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.HasOlder, true)
            .Add(chat => chat.OnLoadOlder, () => loaded.Task));

        var loading = cut.Tb().Chat().LoadOlderAsync();
        var feed = cut.Find("[role=feed]");
        var busy = (feed.GetAttribute("aria-label"), feed.GetAttribute("aria-busy"));
        loaded.SetResult();
        await loading;

        Assert.Equal((("Messages", "true"), 0), (busy, cut.FindAll("[role=feed]").Count));
    }

    [Fact]
    public async Task Draft_ShouldStayAsTyped_WhenAnAppThatDoesNotBindItRendersAgain()
    {
        var cut = RenderChat([]);
        await cut.Tb().Chat().TypeAsync("Yes, at nine");

        cut.Render(parameters => parameters.Add(chat => chat.Messages, [From(Robin, "1", "When?")]));

        Assert.Equal("Yes, at nine", cut.Tb().Chat().Draft);
    }

    [Fact]
    public void ComposerEnd_ShouldComeBetweenTheBoxAndTheButtons_WhenGiven()
    {
        var cut = RenderChat([], parameters => parameters.Add(chat => chat.ComposerEnd, "Dictate")
            .Add(chat => chat.AllowAttachments, true));

        Assert.Equal(["input", "composer-end", "attach", "send"],
            cut.Find("[data-part=composer]").Children.Select(part => part.GetAttribute("data-part")));
        Assert.Equal("Dictate", cut.Find("[data-part=composer-end]").TextContent);
    }

    [Fact]
    public async Task FocusAsync_ShouldFocusTheBoxAndThrowWithoutOne_WhenCalled()
    {
        var cut = RenderChat([]);

        await cut.InvokeAsync(async () => await cut.Instance.FocusAsync());

        JSInterop.VerifyFocusAsyncInvoke();
        cut.Render(parameters => parameters.Add(chat => chat.ShowComposer, false));
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(async () => await cut.Instance.FocusAsync());
        Assert.Equal("This TbChat has no box to focus: ShowComposer is off.", thrown.Message);
    }

    private IRenderedComponent<TbChat> RenderChat(IReadOnlyList<ChatMessage> messages,
        Action<ComponentParameterCollectionBuilder<TbChat>>? configure = null) => Render<TbChat>(parameters =>
    {
        parameters.Add(chat => chat.AriaLabel, "Trip planning").Add(chat => chat.Messages, messages)
            .Add(chat => chat.CurrentAuthorId, "sam").Add(chat => chat.OnSend, (ChatSend send) => _sent.Add(send));
        configure?.Invoke(parameters);
    });

    // Binds the draft and refuses to send, putting the text back.
    private sealed class OfflineChat : ComponentBase
    {
        private string? _draft;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbChat>(0);
            builder.AddComponentParameter(1, nameof(TbChat.AriaLabel), "Trip planning");
            builder.AddComponentParameter(2, nameof(TbChat.CurrentAuthorId), "sam");
            builder.AddComponentParameter(3, nameof(TbChat.Draft), _draft);
            builder.AddComponentParameter(4, nameof(TbChat.DraftChanged),
                EventCallback.Factory.Create<string?>(this, text => _draft = text));
            builder.AddComponentParameter(5, nameof(TbChat.OnSend),
                EventCallback.Factory.Create<ChatSend>(this, send => _draft = send.Text));
            builder.AddComponentParameter(6, nameof(TbChat.Messages), new List<ChatMessage>());
            builder.CloseComponent();
        }
    }
}
