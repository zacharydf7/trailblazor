using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor;

// Puts a model's data annotations in the app's words, which FieldSettings.AnnotationText finds. It asks for the same
// keys as .NET 11's own validation, so the texts match those of its validators.
internal static class AnnotationTexts
{
    // A name, description, group or prompt, which can be a key; one with a resource type is the app's text already.
    internal static string? TextOf(this FieldSettings settings, MemberInfo member, string? text) =>
        text is null || member.GetCustomAttribute<DisplayAttribute>()?.ResourceType is not null ? text
            : settings.Find(member.DeclaringType!, text) ?? text;

    // A resource with nothing in it, such as one not translated yet, counts as no text.
    private static string? Find(this FieldSettings settings, Type type, string key) =>
        settings.AnnotationText?.Invoke(type, key) is { Length: > 0 } text ? text : null;

    // What a validator that doesn't know the app's texts calls the member: its [Display] name, and in the code .NET 11
    // generates its [DisplayName] too, or else the member's own name.
    internal static string[] ValidatorNamesOf(MemberInfo member) =>
        [member.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? member.Name,
            ModelProperties.LabelOf(member) ?? member.Name];

    // What .NET 11's validators call the member once they know the app's texts.
    internal static string NameOf(this FieldSettings settings, MemberInfo member) =>
        settings.TextOf(member, ModelProperties.LabelOf(member)) ?? member.Name;

    // Gives the annotation the app's message, if there is one. It changes the annotation, so pass one that reflection
    // has just made.
    internal static bool Localize(this FieldSettings settings, ValidationAttribute annotation, MemberInfo member)
    {
        if (settings.AnnotationText is null || annotation.ErrorMessageResourceType is not null)
        {
            return false;
        }

        var (type, kind) = (member.DeclaringType!, annotation.GetType().Name);
        var typeName = type.Name.Split('`')[0];
        string?[] keys = [annotation.ErrorMessage, $"{typeName}_{member.Name}_{kind}_Error",
            $"{typeName}_{kind}_Error", $"{kind}_Error"];
        var message = keys.Where(key => !string.IsNullOrEmpty(key)).Select(key => settings.Find(type, key!))
            .FirstOrDefault(text => text is not null);
        if (message is null)
        {
            return false;
        }

        annotation.ErrorMessage = message;
        return true;
    }

    // A validator that doesn't know the app's texts, as on .NET 10, shows the annotation's own, which this replaces.
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "As below.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "DataAnnotations reads the app's model by "
        + "reflection, as Blazor's DataAnnotationsValidator does; the Forms guide tells a trimmed app to keep the "
        + "model's properties.")]
    internal static string Reworded(this FieldSettings settings, FieldIdentifier field, string message)
    {
        if (settings.AnnotationText is null || field.Model.GetType().GetProperty(field.FieldName) is not { } property)
        {
            return message;
        }

        var names = ValidatorNamesOf(property);
        var annotations = property.GetCustomAttributes<ValidationAttribute>(inherit: true).ToList();
        // [Compare] learns the other property's name as it refuses a value.
        foreach (var compare in annotations.OfType<CompareAttribute>())
        {
            compare.GetValidationResult(new object(), new(field.Model) { MemberName = property.Name });
        }

        if (annotations.Find(annotation => names.Any(name => annotation.FormatErrorMessage(name) == message)) is not
            { } annotation)
        {
            return message;
        }

        settings.Localize(annotation, property);
        return annotation.FormatErrorMessage(settings.NameOf(property));
    }
}
