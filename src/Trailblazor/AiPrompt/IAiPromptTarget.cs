using Microsoft.JSInterop;

namespace Trailblazor;

// A field an inline TbAiPrompt sits in, which gives the prompt its text and takes the suggestion the user accepts.
internal interface IAiPromptTarget
{
    // Whether the user can change the text, without which the prompt's button is off.
    bool Revisable { get; }

    // The text to work on, and the rich text editor's script, whose selection the prompt opens against; without it,
    // the prompt opens against the field's box.
    Task<(string Text, IJSObjectReference? Editor)> BeginRevisionAsync();

    // Puts the text in place of what the prompt opened on, gives the field the focus, and waits until the app has it.
    Task AcceptRevisionAsync(string text);
}
