namespace Trailblazor;

/// <summary>Extra attributes, such as an <c>id</c> or a <c>data-testid</c>, for the buttons that answer a confirm,
/// question, alert or prompt, set through <see cref="DialogOptions.AnswerButtonAttributes"/>.</summary>
public sealed record DialogAnswerButtonAttributes
{
    /// <summary>Added to the confirm button, or an alert's only button.</summary>
    public IReadOnlyDictionary<string, object>? Confirm { get; init; }

    /// <summary>Added to the deny button of a question with three answers.</summary>
    public IReadOnlyDictionary<string, object>? Deny { get; init; }

    /// <summary>Added to the cancel button.</summary>
    public IReadOnlyDictionary<string, object>? Cancel { get; init; }
}
