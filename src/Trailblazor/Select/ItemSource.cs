using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// What a list field is given to make its options: its Items and the functions that describe each one.
internal sealed record ItemSource<TItem>(IEnumerable<TItem>? Items, Func<TItem, string>? Text,
    RenderFragment<TItem>? Template, Func<TItem, bool>? Disabled, Func<TItem, string?>? DisabledReason,
    Func<TItem, string?>? Group, Func<TItem, IReadOnlyDictionary<string, object>?>? Attributes,
    Func<TItem, IEnumerable<string>>? Keywords = null);
