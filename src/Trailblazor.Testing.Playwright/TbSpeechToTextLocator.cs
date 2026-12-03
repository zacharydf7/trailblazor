using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbSpeechToText</c>, found by its button's <c>Label</c>.</summary>
public sealed class TbSpeechToTextLocator(ILocator scope, string label)
{
    /// <summary>The button, a toggle that is pressed while it listens.</summary>
    public ILocator Button => scope.Locator(".tb-speech-to-text [data-part=button]")
        .And(scope.Page.GetByRole(AriaRole.Button, new() { Name = label, Exact = true }));

    /// <summary>The speech to text, around its button.</summary>
    public ILocator Element => Scope.Closest(Button, "tb-speech-to-text");

    /// <summary>Whether the button shows, which it does where the browser recognizes speech or, with <c>Recognize</c>,
    /// can record.</summary>
    public Task<bool> IsAvailableAsync() => Button.IsVisibleAsync();

    /// <summary>Whether it is listening.</summary>
    public async Task<bool> IsListeningAsync() => await Button.GetAttributeAsync("aria-pressed") == "true";

    /// <summary>Presses the button to start listening, and waits until it is.</summary>
    public async Task StartAsync()
    {
        await Button.ClickAsync();
        await Assertions.Expect(Button).ToHaveAttributeAsync("aria-pressed", "true");
    }

    /// <summary>Presses the button to stop listening, and waits until it has and the app's <c>OnInterimText</c> has
    /// cleared any partial words.</summary>
    public async Task StopAsync()
    {
        // The button shows unpressed before the app's OnInterimText clears its preview, which the count waits for.
        await Commit.ClickedAsync(Button);
        await Assertions.Expect(Button).ToHaveAttributeAsync("aria-pressed", "false");
    }

    /// <summary>Hands this phrase to the app as the browser would on hearing it, which raises <c>OnText</c>, and waits
    /// until the app has handled it. Without <c>Continuous</c> it then stops listening, as the browser does after one
    /// phrase, and this waits until it has.
    /// Needs <see cref="FakeSpeech.UseFakeSpeechAsync"/> on the page. Throws while it isn't listening, or when it
    /// records for <c>Recognize</c>; start it with <see cref="StartAsync"/> first.</summary>
    public async Task SayAsync(string text)
    {
        var continuous = await HandAsync("data-heard", "say", text);
        if (!continuous)
        {
            await Assertions.Expect(Button).ToHaveAttributeAsync("aria-pressed", "false");
        }
    }

    /// <summary>Hands the app these words as the browser would while it's still recognizing a phrase, which raises
    /// <c>OnInterimText</c>, and waits until the app has handled them; it keeps listening. Needs
    /// <see cref="FakeSpeech.UseFakeSpeechAsync"/> on the page. Throws while it isn't listening, or when it records for
    /// <c>Recognize</c>; start it with <see cref="StartAsync"/> first.</summary>
    public Task SayInterimAsync(string text) => HandAsync("data-interims", "sayInterim", text);

    /// <summary>Hands the button this audio as what the microphone recorded, and presses it to stop recording, which
    /// hands the recording to <c>Recognize</c>, with the content type <c>audio/webm</c>, and waits until the app has
    /// handled the text it returned. Empty audio isn't handed over, and only stops the button. Needs
    /// <see cref="FakeSpeech.UseFakeSpeechAsync"/> on the page. Throws while it isn't recording; give it a
    /// <c>Recognize</c> and start it with <see cref="StartAsync"/> first.</summary>
    public async Task RecordAsync(byte[] audio)
    {
        if (await StartedAsync() != "recording")
        {
            throw new InvalidOperationException("The dictation button listens through the browser's speech "
                + "recognition; it records only with Recognize. Hand it a phrase with SayAsync.");
        }

        await Button.EvaluateAsync("(_, audio) => trailblazorFakeSpeech.record(audio)", Convert.ToBase64String(audio));
        await Commit.CountedAsync(Button.Locator("xpath=ancestor::*[@data-heard][1]"), "data-heard", async () =>
        {
            await Button.ClickAsync();
            return true;
        });
        await Assertions.Expect(Button).ToHaveAttributeAsync("aria-pressed", "false");
    }

    // Waits until the fake's recognition listens or its recorder records, which comes a moment after the button
    // shows it's listening, and says which.
    private async Task<string> StartedAsync()
    {
        if (!await IsListeningAsync())
        {
            throw new InvalidOperationException("The dictation button isn't listening; call StartAsync first.");
        }

        if (!await Button.EvaluateAsync<bool>("() => 'trailblazorFakeSpeech' in window"))
        {
            throw new InvalidOperationException(FakeSpeech.NoFake);
        }

        var page = Scope.Document(Button);
        await Assertions.Expect(page.Locator(
            "xpath=self::*[@data-tb-fake-listening='1' or (@data-tb-fake-recording and @data-tb-fake-recording!='0')]"))
            .ToHaveCountAsync(1);
        return await page.GetAttributeAsync("data-tb-fake-listening") == "1" ? "listening" : "recording";
    }

    // Hands the fake recognition the words and waits until the app has counted them in the given attribute; returns
    // what the fake says, which for a phrase is whether it keeps listening.
    private async Task<bool> HandAsync(string counter, string fake, string text)
    {
        if (await StartedAsync() != "listening")
        {
            throw new InvalidOperationException("The dictation button records for Recognize; hand it audio with "
                + "RecordAsync.");
        }

        // One stopped by another's start shows it has stopped a moment later, so wait until the page has one pressed
        // button.
        var notListening =
            new InvalidOperationException("The dictation button isn't listening; call StartAsync first.");
        var page = Scope.Document(Button);
        await Assertions.Expect(page.Locator(".tb-speech-to-text [data-part=button][aria-pressed=true]"))
            .ToHaveCountAsync(1);
        var said = false;
        await Commit.CountedAsync(Button.Locator($"xpath=ancestor::*[@{counter}][1]"), counter, async () =>
        {
            said = await Button.EvaluateAsync<bool?>(
                $"(button, text) => button.ariaPressed === 'true' ? trailblazorFakeSpeech.{fake}(text) : null", text)
                ?? throw notListening;
            return true;
        });
        return said;
    }
}
