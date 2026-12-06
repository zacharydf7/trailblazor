namespace Trailblazor;

/// <summary>What a <see cref="TbDataGrid{TItem}.GroupTemplate"/> draws a group's heading from.</summary>
/// <param name="Column">The <see cref="TbColumnBase{TItem}.Id"/> of the column the rows are grouped by.</param>
/// <param name="Value">The value the group's rows share in that column, as its
/// <see cref="TbColumnBase{TItem}.GroupBy"/> gives it if it has one, or null for the rows with none.</param>
/// <param name="Text">The value as the column shows it, or null for the rows with none.</param>
/// <param name="Level">How deep the group sits, from 1 for a group that isn't inside another.</param>
/// <param name="Count">How many rows the group holds.</param>
/// <param name="Open">Whether the group's rows show.</param>
/// <param name="Totals">The group's totals, by column Id, for every column with an aggregate, shown or not; empty when
/// none has one.</param>
public sealed record GridGroupContext(string Column, object? Value, string? Text, int Level, int Count, bool Open,
    IReadOnlyDictionary<string, object?> Totals);
