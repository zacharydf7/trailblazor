using Microsoft.AspNetCore.Components;

namespace Trailblazor;

public partial class TbScheduler<TEvent>
{
    // Each resource's place among Resources, by its key, read again when the app gives another list.
    private Dictionary<object, int> _resourcePlaces = [];
    private IReadOnlyList<SchedulerResource>? _placedResources;

    /// <summary>The resources events are booked on, such as rooms, people or vehicles, in the order they show. The
    /// timeline view shows a row for each, and with <see cref="ResourceColumns"/> the day, week and work week views
    /// show a column for each within each day. <see cref="ItemResource"/> says which resource each event is on.
    /// </summary>
    [Parameter]
    public IReadOnlyList<SchedulerResource>? Resources { get; set; }

    /// <summary>The key of the resource an event is on, one of the <see cref="Resources"/>' keys. The timeline, and
    /// the resource columns, leave out an event whose key matches none of them. Without it, events are on no
    /// resource, and moving one never changes its resource.</summary>
    [Parameter]
    public Func<TEvent, object?>? ItemResource { get; set; }

    /// <summary>Whether the day, week and work week views split each day into a column per resource, with the
    /// resources' names in a row under the dates. Each column holds the events of its resource, and an event dragged
    /// or moved with the keys into another resource's column moves to that resource. Defaults to false.</summary>
    [Parameter]
    public bool ResourceColumns { get; set; }

    private IReadOnlyList<SchedulerResource> ResourceList => Resources ?? [];

    private bool HasResourceColumns => ResourceColumns && ResourceList.Count > 0
        && _view is SchedulerView.Day or SchedulerView.Week or SchedulerView.WorkWeek;

    // How many columns each day of a grid of times has: one per resource with resource columns, else one.
    private int ColumnsPerDay => HasResourceColumns ? ResourceList.Count : 1;

    private int DayOf(int column) => column / ColumnsPerDay;

    private int ResourceAt(int column) => column % ColumnsPerDay;

    private void ReadResources()
    {
        if (ReferenceEquals(Resources, _placedResources))
        {
            return;
        }

        _placedResources = Resources;
        _resourcePlaces = [];
        for (var place = 0; place < ResourceList.Count; place++)
        {
            _resourcePlaces.TryAdd(ResourceList[place].Key, place);
        }
    }

    // The place among Resources of the resource an event is on, or -1 when it's on none of them.
    private int ResourceOf(TEvent item) =>
        ItemResource?.Invoke(item) is { } key && _resourcePlaces.TryGetValue(key, out var place) ? place : -1;

    private string? ResourceName(object? key) =>
        key is not null && _resourcePlaces.TryGetValue(key, out var place) ? ResourceList[place].Name : null;

    // The resources the app is asked to load events for: those the timeline draws, or else all of them.
    private IReadOnlyList<object> RequestedKeys => IsTimeline ? [.. DrawnRows.Select(row => ResourceList[row].Key)]
        : [.. ResourceList.Select(resource => resource.Key)];
}
