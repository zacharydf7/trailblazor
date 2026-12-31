using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor;

// Which of a property's annotations a script can check from the field's input.
internal enum InputChecks
{
    None,

    // The input is empty when the field has no value, but its text isn't the value, as in a number field or a select.
    Required,

    // The input holds the value as it is, as in a text field.
    Annotations,
}

// A field on a page whose form .NET 11's script checks: the name its input posts under, its required message, or null
// when it isn't required, and how it words an annotation's message, or null when only the server checks its
// annotations.
internal sealed record BrowserCheck(FieldIdentifier Field, string Name, string? RequiredText,
    Func<string, string>? Word);

// On .NET 11, Blazor's script can check a static form before it posts, by rules the page holds. The packages are built
// for .NET 10, which has none of this, so what writes the rules is looked up as the app runs.
internal static class BrowserChecks
{
    private const string ProviderName =
        "Microsoft.AspNetCore.Components.Forms.ClientValidationProvider, Microsoft.AspNetCore.Components.Web";

    private static readonly Type? ProviderType = Type.GetType(ProviderName);

    // Looked up from the name in one expression, as in AsyncAnnotations.
    private static readonly MethodInfo? RenderRules = Type.GetType(ProviderName)?.GetMethod(
        "RenderClientValidationRules", [typeof(EditContext), typeof(IReadOnlyDictionary<FieldIdentifier, string>)]);

    // False too when the app sets DisableClientValidation. The provider gives no rules then, nor for fields without an
    // annotation it knows, so it's asked about a property that has one.
    public static bool On(IServiceProvider services)
    {
        // A static page never renders in the browser, so a trimmed WebAssembly app drops the code behind this.
        if (OperatingSystem.IsBrowser() || RenderRules is null || services.GetService(ProviderType!) is null)
        {
            return false;
        }

        var probe = new Probe();
        return Render(new(probe), new() { [new(probe, nameof(Probe.Answer))] = nameof(Probe.Answer) }, services)
            is not null;
    }

    private sealed class Probe
    {
        [Required]
        public string? Answer { get; set; }
    }

    private static RenderFragment? Render(EditContext context, Dictionary<FieldIdentifier, string> names,
        IServiceProvider services) => RenderRules!.CreateDelegate<
            Func<EditContext, IReadOnlyDictionary<FieldIdentifier, string>, RenderFragment?>>(
                services.GetRequiredService(ProviderType!))(context, names);

    // The rules in JSON, or null when there are none.
    public static string? RulesFor(EditContext context, IEnumerable<BrowserCheck> fields, IServiceProvider services)
    {
        var checks = fields.DistinctBy(field => field.Name).DistinctBy(field => field.Field).ToList();
        var fragment = Render(context, checks.ToDictionary(field => field.Field, field => field.Name), services);
        var given = fragment is null ? [] : JsonNode.Parse(RulesIn(fragment))!["fields"]!.AsArray();
        var rules = given.ToDictionary(field => field!["name"]!.ToString(), field => field!["rules"]!.AsArray());
        var worded = new JsonArray();
        foreach (var field in checks)
        {
            JsonArray own = [.. RulesOf(field, rules.GetValueOrDefault(field.Name) ?? [])];
            if (own.Count > 0)
            {
                worded.Add((JsonNode)new JsonObject { ["name"] = field.Name, ["rules"] = own });
            }
        }

        return worded.Count == 0 ? null : new JsonObject { ["fields"] = worded }.ToJsonString();
    }

    // The field knows whether it's required, also without [Required], and what it says then.
    private static IEnumerable<JsonNode> RulesOf(BrowserCheck field, JsonArray given)
    {
        const string Required = "required";
        if (field.RequiredText is not null)
        {
            yield return new JsonObject { ["name"] = Required, ["message"] = field.RequiredText };
        }

        foreach (var rule in given.Where(rule => field.Word is not null && rule!["name"]!.ToString() != Required))
        {
            var worded = rule!.DeepClone();
            worded["message"] = field.Word!(worded["message"]!.ToString());
            yield return worded;
        }
    }

    // The provider renders the rules as an element's one attribute.
#pragma warning disable BL0006
    private static string RulesIn(RenderFragment fragment)
    {
        using var builder = new RenderTreeBuilder();
        fragment(builder);
        var frames = builder.GetFrames();
        return (string)frames.Array.Take(frames.Count)
            .First(frame => frame is { FrameType: RenderTreeFrameType.Attribute, AttributeName: "data-rules" })
            .AttributeValue;
    }
#pragma warning restore BL0006
}
