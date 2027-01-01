using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor;

// The files a field took from one choice, why it left out the others, and what screen readers hear of both.
internal sealed record FileChoice(IReadOnlyList<IBrowserFile> Files, IReadOnlyList<string> Rejected, string Announcement);
