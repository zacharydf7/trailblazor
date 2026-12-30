namespace Trailblazor;

/// <summary>The words a <see cref="TbQueryBuilder"/>'s lists, choices and buttons show and say to screen
/// readers.</summary>
public sealed record QueryBuilderLabels
{
    /// <summary>Names each group's list that picks whether an item must meet all of its conditions or any of them. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderMatch"/>.</summary>
    public string? Match { get; init; }

    /// <summary>The Match list's choice for all of the conditions. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderAll"/>.</summary>
    public string? All { get; init; }

    /// <summary>The Match list's choice for any of the conditions. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderAny"/>.</summary>
    public string? Any { get; init; }

    /// <summary>The toggle button that makes a group match the items its conditions leave out. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderNot"/>.</summary>
    public string? Not { get; init; }

    /// <summary>Names a condition's list of fields. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderField"/>.</summary>
    public string? Field { get; init; }

    /// <summary>Names a condition's list of comparisons. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderComparison"/>.</summary>
    public string? Comparison { get; init; }

    /// <summary>Names a condition's value. Leave it null for the app's text for <see cref="TbStrings.DataGridFilterValue"/>.</summary>
    public string? Value { get; init; }

    /// <summary>Names the field for the end of a Between condition's range; its start is named by <see cref="Value"/>.
    /// Leave it null for the app's text for <see cref="TbStrings.DataGridFilterTo"/>.</summary>
    public string? To { get; init; }

    /// <summary>Names a condition, with <c>{0}</c> for its number in its group. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderCondition"/>.</summary>
    public string? Condition { get; init; }

    /// <summary>Names an inner group, with <c>{0}</c> for its number among its group's inner groups. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderGroup"/>.</summary>
    public string? Group { get; init; }

    /// <summary>The button that adds a condition to a group. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderAddCondition"/>.</summary>
    public string? AddCondition { get; init; }

    /// <summary>The button that adds a group inside a group. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderAddGroup"/>.</summary>
    public string? AddGroup { get; init; }

    /// <summary>Names a condition's remove button, with <c>{0}</c> for its number. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderRemoveCondition"/>.</summary>
    public string? RemoveCondition { get; init; }

    /// <summary>Names an inner group's remove button, with <c>{0}</c> for its number. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderRemoveGroup"/>.</summary>
    public string? RemoveGroup { get; init; }

    /// <summary>What a condition says when its field isn't in <see cref="TbQueryBuilder.Fields"/>, with <c>{0}</c> for
    /// the field's key. Leave it null for the app's text for <see cref="TbStrings.QueryBuilderMissingField"/>.
    /// </summary>
    public string? MissingField { get; init; }

    /// <summary>The comparisons' names. For a date, <see cref="Before"/>, <see cref="OnOrBefore"/>,
    /// <see cref="After"/> and <see cref="OnOrAfter"/> name the before and after comparisons instead.</summary>
    public ComparisonLabels Comparisons { get; init; } = new();

    /// <summary>Names a date's <see cref="FilterOperator.LessThan"/>. Leave it null for the app's text for
    /// <see cref="TbStrings.QueryBuilderBefore"/>.</summary>
    public string? Before { get; init; }

    /// <summary>Names a date's <see cref="FilterOperator.LessThanOrEqualTo"/>. Leave it null for the app's text for
    /// <see cref="TbStrings.QueryBuilderOnOrBefore"/>.</summary>
    public string? OnOrBefore { get; init; }

    /// <summary>Names a date's <see cref="FilterOperator.GreaterThan"/>. Leave it null for the app's text for
    /// <see cref="TbStrings.QueryBuilderAfter"/>.</summary>
    public string? After { get; init; }

    /// <summary>Names a date's <see cref="FilterOperator.GreaterThanOrEqualTo"/>. Leave it null for the app's text
    /// for <see cref="TbStrings.QueryBuilderOnOrAfter"/>.</summary>
    public string? OnOrAfter { get; init; }

    /// <summary>A yes/no field's choice for yes. Leave it null for the app's text for
    /// <see cref="TbStrings.DataGridFilterYes"/>.</summary>
    public string? Yes { get; init; }

    /// <summary>A yes/no field's choice for no. Leave it null for the app's text for
    /// <see cref="TbStrings.DataGridFilterNo"/>.</summary>
    public string? No { get; init; }
}
