using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor;

// One move a handle's menu offers. A move to another list carries that list's label in data-list, and a tree row's
// move its step in data-move, so the testing helpers can find it whatever the app's labels call the move.
internal sealed record MoveChoice(string Text, bool Disabled, Func<MouseEventArgs, Task> Move)
{
    public string? List { get; init; }

    public string? Step { get; init; }
}

// An item's move handle: a menu button that a drag starts from, whose arrow keys move the item while it has focus,
// and whose menu moves it with one click or tap, and in a screen reader's browse mode, which keeps the arrow keys for
// itself. The other lists are read as the menu draws its items, since lists join their group as they first render.
internal static class MoveHandle
{
    // As the menu opens, check asks the list's CanMove, when it has one, about the place each move goes, and checks
    // turns off a refused move for the item with this key.
    public static void Add(RenderTreeBuilder builder, int sequence, string label, int index, int count, bool disabled,
        SortableLabels labels, ITbLocalizer localizer, Func<int, MouseEventArgs, Task> moveTo, MoveMenuChecks checks,
        object key, Func<int, Task<MoveCheck>>? check, Func<IReadOnlyList<MoveChoice>>? targets = null,
        string? hint = null)
    {
        AddMenu(builder, sequence, label, hint ?? labels.Hint ?? localizer[TbStrings.SortableHint], disabled, () =>
        [
            Step(labels.MoveUp ?? localizer[TbStrings.SortableMoveUp], index - 1),
            Step(labels.MoveDown ?? localizer[TbStrings.SortableMoveDown], index + 1),
            Step(labels.MoveToStart ?? localizer[TbStrings.SortableMoveToStart], 0),
            Step(labels.MoveToEnd ?? localizer[TbStrings.SortableMoveToEnd], count - 1),
            .. targets?.Invoke() ?? [],
        ], check is null ? null : open => checks.OpenChangedAsync(key, index, count, open, check));

        MoveChoice Step(string text, int to) => new(text, to < 0 || to >= count || to == index
            || checks.Refuses(key, to), args => moveTo(to, args));
    }

    // The moves to each other list of the group, which take the item to the end of that list; a list that takes no
    // items is offered turned off.
    public static IReadOnlyList<MoveChoice> ListChoices<TItem>(IEnumerable<IMoveList<TItem>> peers,
        string? moveToList, ITbLocalizer localizer, Func<IMoveList<TItem>, MouseEventArgs, Task> moveTo) =>
    [
        .. peers.Select(peer => new MoveChoice(string.Format(CultureInfo.CurrentCulture,
            moveToList ?? localizer[TbStrings.SortableMoveToList], peer.MoveLabel), !peer.TakesItems,
            args => moveTo(peer, args)) { List = peer.MoveLabel }),
    ];

    // A handle whose menu offers the given moves, which are read as the menu draws its items; openChanged runs each
    // time the menu opens or closes, and disabledReason says why a disabled handle is off.
    public static void AddMenu(RenderTreeBuilder builder, int sequence, string label, string? hint, bool disabled,
        Func<IEnumerable<MoveChoice>> choices, Func<bool, Task>? openChanged = null, string? disabledReason = null)
    {
        builder.OpenComponent<TbMenu>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbMenu.AriaLabel), label);
        builder.AddComponentParameter(sequence + 2, nameof(TbMenu.Icon), BuiltInIcons.DragHandle);
        builder.AddComponentParameter(sequence + 3, nameof(TbMenu.Description), hint);
        builder.AddComponentParameter(sequence + 4, nameof(TbMenu.Size), Size.Small);
        builder.AddComponentParameter(sequence + 5, nameof(TbMenu.Disabled), disabled);
        builder.AddComponentParameter(sequence + 6, nameof(TbMenu.Class), "tb-sortable__handle");
        builder.AddComponentParameter(sequence + 7, nameof(TbMenu.AttachOnFirstUse), true);
        builder.AddAttribute(sequence + 8, "data-part", "handle");
        builder.AddComponentParameter(sequence + 9, nameof(TbMenu.ChildContent), (RenderFragment)(items =>
        {
            foreach (var choice in choices())
            {
                items.OpenComponent<TbMenuItem>(0);
                items.AddComponentParameter(1, nameof(TbMenuItem.Disabled), choice.Disabled);
                items.AddComponentParameter(2, nameof(TbMenuItem.OnClick),
                    EventCallback.Factory.Create<MouseEventArgs>(builder, choice.Move));
                items.AddComponentParameter(3, nameof(TbMenuItem.ChildContent), (RenderFragment)(content =>
                    content.AddContent(0, choice.Text)));
                items.AddAttribute(4, "data-list", choice.List);
                items.AddAttribute(5, "data-move", choice.Step);
                items.CloseComponent();
            }
        }));
        if (openChanged is not null)
        {
            builder.AddComponentParameter(sequence + 10, nameof(TbMenu.OpenChanged),
                EventCallback.Factory.Create(builder, openChanged));
        }

        builder.AddComponentParameter(sequence + 11, nameof(TbMenu.DisabledReason), disabledReason);
        builder.CloseComponent();
    }
}
