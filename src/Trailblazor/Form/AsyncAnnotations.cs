using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor;

// .NET 11's data annotations that wait, such as for a server. The packages are built for .NET 10, which has none of
// this, so it's looked up as the app runs.
internal static class AsyncAnnotations
{
    private delegate bool FieldState(EditContext context, in FieldIdentifier field);

    private delegate void FieldCheck(EditContext context, in FieldIdentifier field, Func<CancellationToken, Task> check);

    private static readonly Type[] OneField = [typeof(FieldIdentifier).MakeByRefType()];

    private static readonly Func<EditContext, CancellationToken, Task<bool>>? Validate =
        typeof(EditContext).GetMethod("ValidateAsync", [typeof(CancellationToken)])
            ?.CreateDelegate<Func<EditContext, CancellationToken, Task<bool>>>();

    private static readonly Func<EditContext, bool>? ModelPending =
        typeof(EditContext).GetMethod("IsValidationPending", [])?.CreateDelegate<Func<EditContext, bool>>();

    private static readonly Func<EditContext, bool>? ModelFaulted =
        typeof(EditContext).GetMethod("IsValidationFaulted", [])?.CreateDelegate<Func<EditContext, bool>>();

    private static readonly FieldState? FieldPending =
        typeof(EditContext).GetMethod("IsValidationPending", OneField)?.CreateDelegate<FieldState>();

    private static readonly FieldState? FieldFaulted =
        typeof(EditContext).GetMethod("IsValidationFaulted", OneField)?.CreateDelegate<FieldState>();

    private static readonly FieldCheck? Register = typeof(EditContext)
        .GetMethod("RegisterAsyncFieldValidator", [.. OneField, typeof(Func<CancellationToken, Task>)])
        ?.CreateDelegate<FieldCheck>();

    private const string AttributeName =
        "System.ComponentModel.DataAnnotations.AsyncValidationAttribute, System.ComponentModel.Annotations";

    private static readonly Type? AttributeType = Type.GetType(AttributeName);

    // Looked up from the name in one expression, so a trimmed app keeps this method and none of the others.
    private static readonly MethodInfo? GetResult = Type.GetType(AttributeName)?.GetMethod("GetValidationResultAsync",
        [typeof(object), typeof(ValidationContext), typeof(CancellationToken)]);

    public static bool Supported => Validate is not null;

    // Asks every validator on the context, and waits for those that take time.
    public static Task ValidateModelAsync(EditContext context, CancellationToken token)
    {
        if (Validate is not null)
        {
            return Validate(context, token);
        }

        context.Validate();
        return Task.CompletedTask;
    }

    public static bool IsChecking(EditContext context) => ModelPending?.Invoke(context) ?? false;

    public static bool IsChecking(EditContext context, FieldIdentifier field) =>
        FieldPending?.Invoke(context, field) ?? false;

    // Whether an annotation threw the last time it was asked. The context keeps the exception to itself.
    public static bool Failed(EditContext context) => ModelFaulted?.Invoke(context) ?? false;

    public static bool Failed(EditContext context, FieldIdentifier field) =>
        FieldFaulted?.Invoke(context, field) ?? false;

    // A new check of a field cancels the one that runs, so one with nothing to do only cancels.
    public static void Cancel(EditContext context, FieldIdentifier field)
    {
        if (IsChecking(context, field) || Failed(context, field))
        {
            Register!(context, field, _ => Task.CompletedTask);
        }
    }

    public static bool Waits(ValidationAttribute annotation) => AttributeType?.IsInstanceOfType(annotation) ?? false;

    // Asks an async annotation. Once canceled, it isn't waited for, even if it ignores the token and keeps running.
    public static Task<ValidationResult?> ResultOf(ValidationAttribute annotation, object? value,
        ValidationContext context, CancellationToken token) =>
        GetResult!.CreateDelegate<Func<object?, ValidationContext, CancellationToken, Task<ValidationResult?>>>(
            annotation)(value, context, token).WaitAsync(token);

    public static bool HasAsyncAnnotation(MemberInfo member) =>
        Supported && member.GetCustomAttributes<ValidationAttribute>(inherit: true).Any(Waits);

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "DataAnnotations reads the app's model by "
        + "reflection, as Blazor's DataAnnotationsValidator does; the Forms guide tells a trimmed app to keep the "
        + "model's properties.")]
    public static bool HasAsyncAnnotation(FieldIdentifier field) => Supported
        && field.Model.GetType().GetProperty(field.FieldName) is { } property && HasAsyncAnnotation(property);
}
