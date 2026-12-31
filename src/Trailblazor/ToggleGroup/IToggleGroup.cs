namespace Trailblazor;

// A toggle group and its items meet through this, so an item's value may be the group's type, its non-nullable form or
// a number of another type.
internal interface IToggleGroup
{
    Variant Variant { get; }

    Tone Tone { get; }

    Size Size { get; }

    bool Disabled { get; }

    bool ReadOnly { get; }

    bool IsPressed(object? value);

    Task ToggleAsync(object? value);

    // Throws when an item's value doesn't fit the group's type; called whenever the item's parameters are set.
    void Accept(object? value);
}
