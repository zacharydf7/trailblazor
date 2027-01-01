using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor;

/// <summary>What the user sends from a <see cref="TbChat"/>'s composer.</summary>
/// <param name="Text">The text typed, with whitespace trimmed from both ends. It can be empty when files are sent.
/// </param>
/// <param name="Files">The files chosen, pasted or dropped since the last message, less any the user removed. Read them
/// before <c>OnSend</c> returns: the browser lets go of them once the user chooses files for the next message.</param>
public sealed record ChatSend(string Text, IReadOnlyList<IBrowserFile> Files);
