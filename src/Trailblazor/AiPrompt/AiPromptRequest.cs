namespace Trailblazor;

/// <summary>What an inline <see cref="TbAiPrompt"/> asks its <see cref="TbAiPrompt.Revise"/> for: the user's prompt,
/// and the text to work on.</summary>
/// <param name="Prompt">The prompt, as the user sent it, such as "Make it shorter".</param>
/// <param name="Text">The text the prompt works on: a text field's whole text, all of a markdown editor's
/// markdown, or the text selected in a rich text editor as plain text, with a line break between paragraphs. It's empty
/// when the field is, or when nothing is selected in a rich text editor, where the suggestion goes in at the caret.
/// </param>
public sealed record AiPromptRequest(string Prompt, string Text);
