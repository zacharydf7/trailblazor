namespace Trailblazor;

/// <summary>What a slot takes for a token character of a <see cref="TbTextField{TValue}"/>'s mask, set in
/// <see cref="TbTextField{TValue}.MaskTokens"/>, such as a hex digit for <c>h</c>.</summary>
/// <param name="Pattern">A regular expression for the one character the slot takes, such as <c>[0-9A-F]</c>. The
/// browser fits typing with it in JavaScript's Unicode mode, so it must read the same there as in .NET: a character
/// class or <c>\p{Lu}</c> does, but in .NET <c>\d</c> and <c>\w</c> also take other scripts' digits and letters, so
/// write <c>[0-9]</c> or <c>[A-Za-z0-9_]</c>. JavaScript refuses both <c>\-</c> outside a class and .NET's class
/// subtraction, such as <c>[a-z-[aeiou]]</c>. .NET throws for a pattern it can't read, and the browser's script for
/// one JavaScript can't.</param>
public sealed record MaskToken(string Pattern)
{
    /// <summary>Changes a typed character's case before the <see cref="Pattern"/> checks it, so <c>[A-Z]</c> with
    /// <see cref="MaskCase.Upper"/> takes a typed b as B. Defaults to <see cref="MaskCase.None"/>.</summary>
    public MaskCase Case { get; init; }
}
