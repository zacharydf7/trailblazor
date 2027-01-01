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
    public async Task Markdown_ShouldScrollOnlyWideTablesAndCodeWithTheArrowKeys_WhenTheyDoNotFit(string browser)
    {
        var page = await OpenAsync(browser, "/markdown-scroll");
        var chat = page.GetByRole(AriaRole.Region, new() { Name = "Trip planning" });
        var preview = page.Tb().MarkdownEditor("Notes").Preview;

        foreach (var (before, box) in new[]
        {
            (Message(page, 2), chat.GetByRole(AriaRole.Group, new() { Name = "Table", Exact = true })),
            (Message(page, 2).GetByRole(AriaRole.Group).First,
                chat.GetByRole(AriaRole.Group, new() { Name = "Code", Exact = true })),
            (page.GetByRole(AriaRole.Textbox, new() { Name = "Notes" }),
                preview.GetByRole(AriaRole.Group, new() { Name = "Code", Exact = true })),
        })
        {
            await Expect(box).ToHaveCountAsync(1);
            await before.FocusAsync();
            await before.PressAsync("Tab");
            await Expect(box).ToBeFocusedAsync();
            await box.PressAsync("ArrowRight");
            await page.WaitForFunctionAsync("box => box.scrollLeft > 0", await box.ElementHandleAsync());
        }

        await Expect(Message(page, 1).Locator("[data-scroll-name]")).ToHaveCountAsync(2);
        await Expect(Message(page, 1).Locator("[tabindex]")).ToHaveCountAsync(0);
        Assert.False(await page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > document.documentElement.clientWidth"));
        Assert.False(await chat.Locator("[data-part=messages]").EvaluateAsync<bool>(
            "feed => feed.scrollWidth > feed.clientWidth"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Markdown_ShouldKeepAScrolledBoxsPlaceAndFocus_WhenItsTextIsWrittenAnew(string browser)
    {
        var page = await OpenAsync(browser, "/markdown-scroll");
        var table = page.GetByRole(AriaRole.Group, new() { Name = "Table", Exact = true });
        var code = page.Tb().MarkdownEditor("Notes").Preview.GetByRole(AriaRole.Group);
        await table.FocusAsync();
        foreach (var box in new[] { table, code })
        {
            await box.EvaluateAsync("box => { box.scrollLeft = 30; }");
            await box.EvaluateAsync("box => new Promise(done => requestAnimationFrame(() => setTimeout(done)))");
        }

        // As its window loses focus, an element hears focusout but stays the active element.
        await table.EvaluateAsync("box => box.dispatchEvent(new FocusEvent('focusout', { bubbles: true }))");

        // A click from script leaves the focus on the table.
        await page.GetByRole(AriaRole.Button, new() { Name = "Write more" }).EvaluateAsync("button => button.click()");

        await Expect(Message(page, 2)).ToContainTextAsync("That's all.");
        await Expect(table).ToBeFocusedAsync();
        Assert.Equal(30, await table.EvaluateAsync<int>("box => Math.round(box.scrollLeft)"));

        await page.Tb().MarkdownEditor("Notes").EnterAsync($"```\n{new string('m', 300)}\n```");

        await Expect(code).ToContainTextAsync("mmm");
        Assert.Equal(30, await code.EvaluateAsync<int>("box => Math.round(box.scrollLeft)"));

        // Two more changes before the browser draws a frame, as when a reply's words come fast.
        await code.EvaluateAsync("""
            async box => {
                for (let changes = 0; changes < 2; changes++) {
                    const next = box.cloneNode(true);
                    box.replaceWith(next);
                    box = next;
                    await new Promise(done => queueMicrotask(done));
                }
            }
            """);

        Assert.Equal(30, await code.EvaluateAsync<int>("box => Math.round(box.scrollLeft)"));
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
    public async Task Attach_ShouldSendEveryFileReadably_WhenFilesAreChosenTwice(string browser)
    {
        var page = await OpenChatAsync(browser);
        var chat = page.Tb().Chat("Trip planning");

        await chat.AttachAsync(new FilePayload { Name = "route.txt", MimeType = "text/plain", Buffer = "Day one"u8.ToArray() });
        await chat.AttachAsync(new FilePayload { Name = "camps.txt", MimeType = "text/plain", Buffer = "Day two"u8.ToArray() });
        await chat.SendAsync("Plans");

        await Expect(page.GetByTestId("sent")).ToHaveTextAsync("Plans, route.txt (Day one), camps.txt (Day two)");

        // The next message's first choice lets go of the files sent, which would otherwise stay in memory.
        await chat.AttachAsync(
            new FilePayload { Name = "huts.txt", MimeType = "text/plain", Buffer = "Day three"u8.ToArray() });
        Assert.Equal(["huts.txt"], await page.Locator("[data-part=attach] input").EvaluateAsync<string[]>(
            "input => Object.values(input._blazorFilesById).map(file => file.name)"));
        await chat.SendAsync("More");
        await Expect(page.GetByTestId("sent")).ToHaveTextAsync("More, huts.txt (Day three)");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Attach_ShouldTakeAPastedOrDroppedFile_WhenItIsWithinTheLimits(string browser)
    {
        var page = await OpenChatAsync(browser);
        var chat = page.Tb().Chat("Trip planning");
        var box = page.GetByRole(AriaRole.Textbox, new() { Name = "Message" });

        Assert.Equal("handled", await GiveFileAsync(box, "paste", "route.txt"));
        await Expect(page.Locator("[data-part=chosen]")).ToContainTextAsync("route.txt");
        var feed = page.GetByRole(AriaRole.Feed);
        Assert.Equal("handled", await GiveFileAsync(feed, "dragover", "camps.txt"));
        await Expect(page.Locator(".tb-chat")).ToHaveAttributeAsync("data-tb-drop-area", "");
        Assert.Equal("handled", await GiveFileAsync(feed, "drop", "camps.txt"));
        await Expect(page.Locator("[data-part=chosen]")).ToContainTextAsync("camps.txt");
        Assert.Equal("handled", await GiveFileAsync(box, "paste", "scan.exe"));
        await Expect(page.Locator("[data-part=rejected]")).ToHaveTextAsync("scan.exe isn't one of .txt.");

        Assert.Equal(["route.txt", "camps.txt"], await chat.AttachmentsAsync());
        Assert.Equal(["scan.exe isn't one of .txt."], await chat.RejectedAsync());
        await chat.SendAsync("Plans");
        await Expect(page.GetByTestId("sent")).ToHaveTextAsync("Plans, route.txt (trail), camps.txt (trail)");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drop_ShouldBeRefusedAndUnmarkTheChat_WhenTheFileIsDraggedOffIt(string browser)
    {
        var page = await OpenChatAsync(browser);
        var beside = page.GetByRole(AriaRole.Button, new() { Name = "Before" });
        var chat = page.Locator(".tb-chat");

        await GiveFileAsync(page.GetByRole(AriaRole.Feed), "dragover", "route.txt");
        await Expect(chat).ToHaveAttributeAsync("data-tb-drop-area", "");
        Assert.Equal("handled", await GiveFileAsync(beside, "dragover", "route.txt"));

        await Expect(chat).Not.ToHaveAttributeAsync("data-tb-drop-area", "");
        Assert.Equal("handled", await GiveFileAsync(beside, "drop", "route.txt"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldLeaveTheTextToTheBox_WhenAPictureComesWithCopiedCells(string browser)
    {
        var page = await OpenChatAsync(browser);
        var box = page.GetByRole(AriaRole.Textbox, new() { Name = "Message" });

        Assert.Equal("left alone", await GiveFileAsync(box, "paste", "cells.png", withText: true));

        await Expect(page.Locator("[data-part=rejected]")).ToHaveCountAsync(0);
    }

    private static Task<string> GiveFileAsync(ILocator target, string type, string name, bool withText = false) =>
        target.EvaluateAsync<string>("""
            (target, [type, name, withText]) => {
                const data = new DataTransfer();
                data.items.add(new File(['trail'], name));
                if (withText) {
                    data.setData('text/plain', 'Pine Hollow');
                    data.setData('text/html', '<td>Pine Hollow</td>');
                }

                const options = { bubbles: true, cancelable: true };
                const event = type === 'paste' ? new ClipboardEvent('paste', options)
                    : new DragEvent(type, { ...options, dataTransfer: data });
                // Firefox gives a synthetic paste a clipboard of its own, which holds no files.
                if (type === 'paste') {
                    Object.defineProperty(event, 'clipboardData', { value: data });
                }

                return target.dispatchEvent(event) ? 'left alone' : 'handled';
            }
            """, new object[] { type, name, withText });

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
    public async Task Feed_ShouldShowASpinnerWithoutMovingTheMessages_WhenOlderOnesLoad(string browser)
    {
        const string Tops = """
            chat => [...chat.querySelectorAll('[data-part=message], [data-part=input]')]
                .map(part => Math.round(part.getBoundingClientRect().top))
            """;
        var page = await OpenAsync(browser, "/chat-older?hold=true");
        var chat = page.GetByRole(AriaRole.Region, new() { Name = "Trip planning" });
        var spinner = chat.Locator("[data-part=loading]");
        await Expect(chat).ToHaveAttributeAsync("data-ready", "");
        await chat.Locator("[data-part=messages]").EvaluateAsync("feed => feed.scrollTop = 0");
        var before = await chat.EvaluateAsync<int[]>(Tops);

        await page.GetByRole(AriaRole.Button, new() { Name = "More history" }).ClickAsync();

        await Expect(spinner).ToBeVisibleAsync();
        Assert.Equal(before, await chat.EvaluateAsync<int[]>(Tops));
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await Expect(spinner.Locator("span")).ToHaveCSSAsync("animation-name", "none");

        await page.GetByRole(AriaRole.Button, new() { Name = "Let it load" }).ClickAsync();

        await Expect(spinner).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldKeepItsSpinnerOffTheComposer_WhenTheFirstMessagesLoad(string browser)
    {
        var page = await OpenAsync(browser, "/chat-older?empty=true&hold=true");
        var chat = page.GetByRole(AriaRole.Region, new() { Name = "Trip planning" });

        await Expect(chat.Locator("[data-part=loading]")).ToBeVisibleAsync();

        var spinner = await chat.Locator("[data-part=loading]").BoundingBoxAsync();
        var composer = await chat.Locator("[data-part=composer]").BoundingBoxAsync();
        Assert.True(spinner!.Y + spinner.Height <= composer!.Y);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Starter_ShouldGiveItsFocusToTheNewestMessage_WhenItGoesOnceItIsPressed(string browser)
    {
        foreach (var starter in new[] { "Say hello", "Ask later", "Plan a hike" })
        {
            var page = await OpenAsync(browser, "/chat-starter");
            await Expect(page.GetByRole(AriaRole.Region, new() { Name = "Trip planning" }))
                .ToHaveAttributeAsync("data-ready", "");

            await page.GetByRole(AriaRole.Button, new() { Name = starter }).PressAsync("Enter");

            await Expect(Message(page, 1)).ToBeFocusedAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChatLocator_ShouldReadTheDraftAndFindAMessage_WhenAskedTo(string browser)
    {
        var page = await OpenAsync(browser, "/chat-starter");
        var chat = page.Tb().Chat("Trip planning");

        await chat.TypeAsync("Bring water");

        Assert.Equal("Bring water", await chat.DraftAsync());
        await Expect(page.GetByTestId("draft")).ToHaveTextAsync("Bring water", new() { Timeout = 1 });

        await chat.SendAsync("Bring maps");

        Assert.Equal("", await chat.DraftAsync());
        await Expect(page.GetByTestId("draft")).ToHaveTextAsync("");
        await Expect((await chat.MessageAsync("Bring maps")).GetByRole(AriaRole.Button)).ToHaveCountAsync(1);
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => chat.MessageAsync("Bring boots"));
        Assert.Equal("This chat has no message \"Bring boots\".", thrown.Message);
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
