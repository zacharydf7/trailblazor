using Microsoft.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class ChatTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Message(IPage page, int place) =>
        page.Locator($"[data-part=messages] > [data-part=message][aria-posinset='{place}']");

    private async Task<IPage> OpenChatAsync(string browser)
    {
        var page = await OpenAsync(browser, "/chat");
        await Expect(page.GetByRole(AriaRole.Region, new() { Name = "Trip planning" }))
            .ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Chat_ShouldMoveBetweenMessagesAndLeaveTheFeed_WhenPageKeysAndCtrlEndOrHomeArePressed(
        string browser)
    {
        var page = await OpenChatAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Before" }).FocusAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(Message(page, 12)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("PageUp");
        await page.Keyboard.PressAsync("PageUp");
        await Expect(Message(page, 10)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("PageDown");
        await Expect(Message(page, 11)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Control+Home");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Before" })).ToBeFocusedAsync();
        // The message focus last rested on holds the feed's tab stop.
        await page.Keyboard.PressAsync("Tab");
        await Expect(Message(page, 11)).ToBeFocusedAsync();
        // At the newest message the "Newest messages" button hides, so the box is the first control after the feed.
        await page.Keyboard.PressAsync("PageDown");
        await Expect(Message(page, 12)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Control+End");

        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Message" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Composer_ShouldSendOnEnterAndStartALineOnShiftEnter_WhenTyping(string browser)
    {
        var page = await OpenChatAsync(browser);
        var box = page.GetByRole(AriaRole.Textbox, new() { Name = "Message" });

        await box.FillAsync("Bring water");
        await box.PressAsync("Shift+Enter");
        await box.PressSequentiallyAsync("and maps");
        await box.PressAsync("Enter");

        await Expect(page.GetByTestId("sent")).ToHaveTextAsync("Bring water\nand maps");
        await Expect(box).ToHaveValueAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Composer_ShouldNotSend_WhenEnterEndsAnInputMethodsComposition(string browser)
    {
        var page = await OpenChatAsync(browser);
        var box = page.GetByRole(AriaRole.Textbox, new() { Name = "Message" });
        await box.FillAsync("Kyoto");

        await box.EvaluateAsync("""
            box => box.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', isComposing: true, bubbles: true,
                cancelable: true }))
            """);
        await page.GetByRole(AriaRole.Button, new() { Name = "Robin replies" }).ClickAsync();
        await Expect(Message(page, 13)).ToHaveCountAsync(1);

        await Expect(page.GetByTestId("sent")).ToBeEmptyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldFollowNewMessagesOnlyWhileAtTheNewest_WhenTheyArrive(string browser)
    {
        var page = await OpenChatAsync(browser);
        var feed = page.Locator("[data-part=messages]");
        var newest = page.GetByRole(AriaRole.Button, new() { Name = "Newest messages" });
        const string bottom = "feed => feed.scrollHeight - feed.scrollTop - feed.clientHeight < 4";
        Assert.True(await feed.EvaluateAsync<bool>(bottom));

        await page.GetByRole(AriaRole.Button, new() { Name = "Robin replies" }).ClickAsync();
        await Expect(Message(page, 13)).ToHaveCountAsync(1);
        var followed = await feed.EvaluateAsync<bool>(bottom);
        await feed.EvaluateAsync("feed => feed.scrollTop = 0");
        await Expect(newest).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Robin replies" }).ClickAsync();
        await Expect(Message(page, 14)).ToHaveCountAsync(1);
        var stayed = await feed.EvaluateAsync<double>("feed => feed.scrollTop");
        await newest.ClickAsync();

        Assert.Equal((true, 0d), (followed, stayed));
        Assert.True(await feed.EvaluateAsync<bool>(bottom));
        await Expect(newest).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldGoToTheUsersOwnMessageAndFollowFromThere_WhenItIsSentWhileScrolledUp(string browser)
    {
        var page = await OpenChatAsync(browser);
        var feed = page.Locator("[data-part=messages]");
        var newest = page.GetByRole(AriaRole.Button, new() { Name = "Newest messages" });
        const string bottom = "feed => feed.scrollHeight - feed.scrollTop - feed.clientHeight < 4";
        await feed.EvaluateAsync("feed => feed.scrollTop = 0");
        await Expect(newest).ToBeVisibleAsync();

        await page.Tb().Chat("Trip planning").SendAsync("See you at the hut");
        await Expect(Message(page, 13)).ToBeInViewportAsync();
        await Expect(newest).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Robin replies" }).ClickAsync();
        await Expect(Message(page, 14)).ToBeInViewportAsync();

        Assert.True(await feed.EvaluateAsync<bool>(bottom));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Newest_ShouldMoveFocusToTheNewestMessage_WhenPressedFromTheKeyboard(string browser)
    {
        var page = await OpenChatAsync(browser);
        var newest = page.GetByRole(AriaRole.Button, new() { Name = "Newest messages" });
        await page.Locator("[data-part=messages]").EvaluateAsync("feed => feed.scrollTop = 0");
        await Expect(newest).ToBeVisibleAsync();

        await newest.FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(newest).ToBeHiddenAsync();
        await Expect(Message(page, 12)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Attach_ShouldSendOnlyTheLastChoiceReadably_WhenFilesAreChosenTwice(string browser)
    {
        var page = await OpenChatAsync(browser);
        var chat = page.Tb().Chat("Trip planning");

        await chat.AttachAsync(new FilePayload { Name = "route.txt", MimeType = "text/plain", Buffer = "Day one"u8.ToArray() });
        await chat.AttachAsync(new FilePayload { Name = "camps.txt", MimeType = "text/plain", Buffer = "Day two"u8.ToArray() });
        await chat.SendAsync("Plans");

        await Expect(page.GetByTestId("sent")).ToHaveTextAsync("Plans, camps.txt (Day two)");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Attach_ShouldMoveFocusToTheNextFileThenTheBox_WhenAttachmentsAreRemoved(string browser)
    {
        var page = await OpenChatAsync(browser);
        var chat = page.Tb().Chat("Trip planning");
        var remove = page.Locator("[data-part=chosen] [data-part=remove]");
        await chat.AttachAsync(new FilePayload { Name = "route.txt", MimeType = "text/plain", Buffer = "Day one"u8.ToArray() },
            new FilePayload { Name = "camps.txt", MimeType = "text/plain", Buffer = "Day two"u8.ToArray() });

        await remove.First.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(remove).ToHaveCountAsync(1);
        await Expect(page.Locator("[data-part=chosen] :focus")).ToHaveCountAsync(1);
        await remove.First.FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Locator("[data-part=chosen]")).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Message" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldKeepItsTabStopOnTheNewest_WhenAMessageArrivesBeforeAnyIsFocused(string browser)
    {
        var page = await OpenChatAsync(browser);

        await page.GetByRole(AriaRole.Button, new() { Name = "Robin replies" }).ClickAsync();
        await Expect(Message(page, 13)).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "Before" }).FocusAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(Message(page, 13)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldSendWithAFileAndReadTheMessages_WhenUsed(string browser)
    {
        var page = await OpenChatAsync(browser);
        var chat = page.Tb().Chat("Trip planning");

        await chat.AttachAsync(new FilePayload
        {
            Name = "route.txt", MimeType = "text/plain", Buffer = "Day one"u8.ToArray(),
        });
        await chat.SendAsync("Here's the route");

        await Expect(page.GetByTestId("sent")).ToHaveTextAsync("Here's the route, route.txt (Day one)");
        Assert.Equal("You: Here's the route", (await chat.MessagesAsync())[^1]);
        Assert.Null(await chat.TypingAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Stop_ShouldEndTheReplyAndKeepFocusOnTheButton_WhenPressedWhileItStreams(string browser)
    {
        const string Whole = "Robin: Sounds good. I'll bring the map and meet you at the trailhead at eight.";
        var page = await OpenAsync(browser, "/examples/chat");
        var chat = page.Tb().Chat("Trip planning");
        var stop = chat.Element.Locator("[data-part=send][data-stop]");
        var send = chat.Element.Locator("[data-part=send]:not([data-stop])");
        await chat.SendAsync("Meet at eight?");
        await stop.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(send).ToBeFocusedAsync();
        Assert.NotEqual(Whole, (await chat.MessagesAsync())[^1]);
        await chat.SendAsync("And the ford?");
        await Expect(stop).ToBeVisibleAsync();
        await chat.StopAsync();
        await Expect(send).ToBeVisibleAsync();
        Assert.NotEqual(Whole, (await chat.MessagesAsync())[^1]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Suggestion_ShouldSendItsText_WhenPickedInAChatWithoutOnSuggestion(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chat");
        var chat = page.Tb().Chat("Trip planning");

        await chat.ChooseSuggestionAsync("Can we start earlier?");

        Assert.Equal("You: Can we start earlier?", (await chat.MessagesAsync())[^1]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChatLocator_ShouldReadAMarkdownMessagesBlocksOneToALine_WhenItHasSeveral(string browser)
    {
        var page = await OpenAsync(browser, "/chat");
        var chat = page.Tb().Chat("Trip planning");

        await page.GetByRole(AriaRole.Button, new() { Name = "Robin sends a plan" }).ClickAsync();

        await Expect(page.Locator("[data-part=body] li").Last).ToHaveTextAsync("a jacket");
        Assert.Equal("Robin: Plan\nBring  water:\na map\na jacket", (await chat.MessagesAsync())[^1]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChatLocator_ShouldRetryAFailedMessage_WhenAskedTo(string browser)
    {
        var page = await OpenAsync(browser, "/chat");
        var chat = page.Tb().Chat("Trip planning");
        await page.GetByRole(AriaRole.Button, new() { Name = "My message fails" }).ClickAsync();
        await Expect(page.Locator("[data-part=status][data-status=failed] > span")).ToHaveTextAsync("Not sent");

        await chat.RetryAsync("Can we start earlier?");

        await Expect(page.GetByTestId("sent")).ToHaveTextAsync("retried Can we start earlier?");
        await Expect(page.Locator("[data-part=status]").Last).ToHaveTextAsync("Sent");
        await Expect(page.Locator("[data-part=message]").Last).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldLoadOlderMessagesAndKeepTheReaderOnTheSameMessage_WhenScrolledToTheTop(string browser)
    {
        const string Offset = """
            feed => feed.querySelector('[data-key="21"]').getBoundingClientRect().top - feed.getBoundingClientRect().top
            """;
        var page = await OpenAsync(browser, "/chat-older");
        var feed = page.Locator("[data-part=messages]");
        await Expect(page.GetByRole(AriaRole.Region, new() { Name = "Trip planning" }))
            .ToHaveAttributeAsync("data-ready", "");
        await page.GetByRole(AriaRole.Button, new() { Name = "More history" }).ClickAsync();
        await Expect(feed).ToHaveAttributeAsync("data-older", "");

        await feed.EvaluateAsync("feed => feed.scrollTop = 0");
        var before = await feed.EvaluateAsync<double>(Offset);

        await Expect(page.GetByTestId("loads")).ToHaveTextAsync("1");
        await Expect(Message(page, 22)).ToHaveCountAsync(1);
        Assert.Equal(before, await feed.EvaluateAsync<double>(Offset), 1d);
        Assert.True(await feed.EvaluateAsync<double>("feed => feed.scrollTop") > 0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldLoadAgain_WhenALoadLeavesTheReaderNearTheTop(string browser)
    {
        var page = await OpenAsync(browser, "/chat-older?size=1");
        var feed = page.Locator("[data-part=messages]");
        await Expect(page.GetByRole(AriaRole.Region, new() { Name = "Trip planning" }))
            .ToHaveAttributeAsync("data-ready", "");
        await page.GetByRole(AriaRole.Button, new() { Name = "More history" }).ClickAsync();
        await Expect(feed).ToHaveAttributeAsync("data-older", "");

        // Half of a taller feed is more than one loaded message, so the first load leaves the reader near the top.
        await feed.EvaluateAsync("feed => { feed.style.maxBlockSize = '40rem'; feed.scrollTop = 0; }");

        await Expect(Message(page, 14)).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldLoadOlderMessages_WhenTheChatOpensWithAFeedTooShortToScroll(string browser)
    {
        var page = await OpenAsync(browser, "/chat-older?short=true");

        await Expect(page.Locator("[data-part=messages] > [data-key='40']")).ToBeAttachedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldLoadOlderMessages_WhenTheFirstMessagesArriveInAFeedTooShortToScroll(string browser)
    {
        // The chat opens empty with HasOlder on, and its first load adds nothing, as before an app's first page arrives.
        var page = await OpenAsync(browser, "/chat-older?empty=true");
        await Expect(page.GetByTestId("loads")).ToHaveTextAsync("1");

        await page.GetByRole(AriaRole.Button, new() { Name = "Short conversation" }).ClickAsync();

        await Expect(page.Locator("[data-part=messages] > [data-key='40']")).ToBeAttachedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldLoadOlderMessagesAndKeepFocus_WhenPageUpIsPressedOnTheFirstMessageAfterAFailedLoad(
        string browser)
    {
        var page = await OpenAsync(browser, "/chat-older");
        var feed = page.Locator("[data-part=messages]");
        var loads = page.GetByTestId("loads");
        await Expect(page.GetByRole(AriaRole.Region, new() { Name = "Trip planning" }))
            .ToHaveAttributeAsync("data-ready", "");
        await page.GetByRole(AriaRole.Button, new() { Name = "Before" }).FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        for (var message = 12; message > 1; message--)
        {
            await page.Keyboard.PressAsync("PageUp");
        }

        await Expect(Message(page, 1)).ToBeFocusedAsync();
        // Dispatched clicks change the page without taking focus from the first message. Turning HasOlder on at the
        // top loads at once, and offline that load adds nothing, so no other starts.
        await page.GetByRole(AriaRole.Button, new() { Name = "Go offline" }).DispatchEventAsync("click");
        await page.GetByRole(AriaRole.Button, new() { Name = "More history" }).DispatchEventAsync("click");
        await Expect(loads).ToHaveTextAsync("1");
        await page.WaitForTimeoutAsync(600);
        await Expect(loads).ToHaveTextAsync("1");
        await page.GetByRole(AriaRole.Button, new() { Name = "Back online" }).DispatchEventAsync("click");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Go offline" })).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("PageUp");

        await Expect(loads).ToHaveTextAsync("2");
        await Expect(Message(page, 22)).ToHaveCountAsync(1);
        await Expect(feed.Locator("[data-key='21']")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("PageUp");
        await Expect(feed.Locator("[data-key='20']")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChatLocator_ShouldLoadOlderMessages_WhenAskedTo(string browser)
    {
        var page = await OpenAsync(browser, "/chat-older");
        var chat = page.Tb().Chat("Trip planning");
        var none = await Assert.ThrowsAsync<InvalidOperationException>(chat.LoadOlderAsync);
        await Expect(chat.Element).ToHaveAttributeAsync("data-ready", "");
        await page.GetByRole(AriaRole.Button, new() { Name = "More history" }).ClickAsync();
        await Expect(chat.Element.Locator("[data-part=messages]")).ToHaveAttributeAsync("data-older", "");

        await chat.LoadOlderAsync();

        Assert.Equal(("1", "Robin: Message 11"), (await page.GetByTestId("loads").TextContentAsync(),
            (await chat.MessagesAsync())[0]));
        Assert.Equal("This chat has no older messages to load: HasOlder is off, or it has no OnLoadOlder.",
            none.Message);
    }

    // A later message in a run hides its author in an absolute box, which must not reach past the feed into the page.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldKeepTheHiddenAuthorsOfARunInsideIt_WhenTheRunRunsPastTheFeedsHeight(string browser)
    {
        var page = await OpenChatAsync(browser);
        var replies = page.GetByRole(AriaRole.Button, new() { Name = "Robin replies" });

        for (var reply = 0; reply < 6; reply++)
        {
            await replies.ClickAsync();
        }

        await Expect(Message(page, 18).Locator("[data-part=author].tb-visually-hidden")).ToBeAttachedAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollHeight <= innerHeight"));
    }
}
