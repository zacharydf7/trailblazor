namespace Trailblazor;

/// <summary>What a <see cref="TbSpeechToText"/> recorded for <see cref="TbSpeechToText.Recognize"/>, to hand to the
/// app's own speech recognizer.</summary>
/// <param name="audio">The recorded audio.</param>
/// <param name="contentType">The audio's media type, as the browser recorded it.</param>
public sealed class SpeechRecording(Stream audio, string contentType)
{
    /// <summary>The recorded audio, read whole into memory, so it can seek and has a <see cref="Stream.Length"/>. It's
    /// closed once the task returned by <see cref="TbSpeechToText.Recognize"/> completes.</summary>
    public Stream Audio { get; } = audio;

    /// <summary>The audio's media type, which differs by browser, such as <c>"audio/webm;codecs=opus"</c> or
    /// <c>"audio/mp4"</c>. Pass it on to a speech service that asks for the format.</summary>
    public string ContentType { get; } = contentType;
}
