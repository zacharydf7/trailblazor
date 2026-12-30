namespace Trailblazor;

/// <summary>The words a <see cref="TbSpeechToText"/> says to screen readers as it starts and stops listening and as
/// <see cref="TbSpeechToText.Recognize"/> starts. When the app doesn't handle <see cref="TbSpeechToText.OnError"/>,
/// they include why it stopped, which a tooltip shows too. Each one left null uses the app's text.</summary>
public sealed record SpeechToTextLabels
{
    /// <summary>Said as it starts listening. Leave it null for the app's text for
    /// <see cref="TbStrings.SpeechToTextListening"/>.</summary>
    public string? Listening { get; init; }

    /// <summary>Said as it stops listening. Leave it null for the app's text for
    /// <see cref="TbStrings.SpeechToTextStopped"/>.</summary>
    public string? Stopped { get; init; }

    /// <summary>Said as <see cref="TbSpeechToText.Recognize"/> starts turning a recording into text. Leave it null for the
    /// app's text for <see cref="TbStrings.SpeechToTextRecognizing"/>.</summary>
    public string? Recognizing { get; init; }

    /// <summary>Shown and said when the person or the browser doesn't allow the microphone, unless the app handles
    /// <see cref="TbSpeechToText.OnError"/>. Leave it null for the app's text for
    /// <see cref="TbStrings.SpeechToTextNotAllowed"/>.</summary>
    public string? NotAllowed { get; init; }

    /// <summary>Shown and said when nothing was said before the browser gave up waiting, or
    /// <see cref="TbSpeechToText.Recognize"/> found no words, unless the app handles
    /// <see cref="TbSpeechToText.OnError"/>. Leave it null for the app's text for
    /// <see cref="TbStrings.SpeechToTextNoSpeech"/>.</summary>
    public string? NoSpeech { get; init; }

    /// <summary>Shown and said when no microphone was found or it couldn't be used, unless the app handles
    /// <see cref="TbSpeechToText.OnError"/>. Leave it null for the app's text for
    /// <see cref="TbStrings.SpeechToTextNoMicrophone"/>.</summary>
    public string? NoMicrophone { get; init; }

    /// <summary>Shown and said when the browser's recognition service couldn't be reached, unless the app handles
    /// <see cref="TbSpeechToText.OnError"/>. Leave it null for the app's text for
    /// <see cref="TbStrings.SpeechToTextNetwork"/>.</summary>
    public string? Network { get; init; }

    /// <summary>Shown and said when recognition failed for another reason (<see cref="SpeechToTextError.Other"/>), such as
    /// <see cref="TbSpeechToText.Recognize"/> throwing, unless the app handles <see cref="TbSpeechToText.OnError"/>.
    /// Leave it null for the app's text for <see cref="TbStrings.SpeechToTextOther"/>.</summary>
    public string? Other { get; init; }
}
