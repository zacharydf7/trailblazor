using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor;

/// <summary>Styling passthrough every Trailblazor component puts on its root element.</summary>
public abstract class TbComponentBase : ComponentBase
{
    /// <summary>CSS classes added to the root element.</summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>Inline styles added to the root element.</summary>
    [Parameter]
    public string? Style { get; set; }

    /// <summary>Any other attributes, such as <c>id</c> or <c>aria-*</c>, added to the root element. Some components
    /// put the <c>id</c> on the part users act on instead, such as a field's input or a menu's trigger.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject]
    private IServiceProvider AttributeServices { get; set; } = default!;

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        // Checked first, since a misnamed parameter can make the component throw for want of the real one.
        parameters.SetParameterProperties(this);
        AttributeCheck.Check(AttributeServices, this, AdditionalAttributes);
        CheckCallbacks(parameters);
        return base.SetParametersAsync(ParameterView.Empty);
    }

    // For a component that passes no parameters on to SetParametersAsync above, having set them itself.
    private protected void CheckCallbacks(ParameterView parameters)
    {
        // The callbacks come first, since bUnit throws for RendererInfo in a test that doesn't set one.
        if (AssignedRenderMode is null && StaticCallbackCheck.HasCallback(parameters) && !RendererInfo.IsInteractive)
        {
            AttributeServices.GetService<StaticCallbackCheck>()?.Check(this, parameters);
        }
    }

    // The id given, for a component whose id names the part users act on; one bound to null or empty gives none.
    private protected string? GivenId =>
        Convert.ToString(AdditionalAttributes?.GetValueOrDefault("id"), CultureInfo.InvariantCulture) is
            { Length: > 0 } id ? id : null;

    // Names this component in a parameter error, by its label or else its id, so it's told from the page's others.
    private protected string NameInErrors(string? label)
    {
        var type = Telemetry.NameOf(GetType());
        return !string.IsNullOrWhiteSpace(label) ? $"{type} \"{label}\"" : GivenId is { } id ? $"{type} #{id}" : type;
    }

    // The other attributes, for the root of a component whose part takes the id. Names ignore case, as in HTML.
    private protected IReadOnlyDictionary<string, object>? AttributesWithoutId => GivenId is null
        ? AdditionalAttributes
        : AdditionalAttributes!
            .Where(attribute => !string.Equals(attribute.Key, "id", StringComparison.OrdinalIgnoreCase))
            .ToDictionary();

    // Compared by what they hold: attributes written in markup arrive in a new dictionary on every render.
    internal static bool SameAttributes(IReadOnlyDictionary<string, object>? one,
        IReadOnlyDictionary<string, object>? other) =>
        ReferenceEquals(one, other) || (one is not null && other is not null && one.Count == other.Count
            && one.All(pair => other.TryGetValue(pair.Key, out var value) && Equals(pair.Value, value)));
}
