using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// The component a dialog opened from code shows. C#, so it can stay internal.
internal sealed class DialogContent : ComponentBase, IDisposable
{
    private bool _initialized;
    private IReadOnlyDictionary<string, object?> _parameters = new Dictionary<string, object?>();

    [Parameter, EditorRequired]
    public DialogReference Dialog { get; set; } = default!;

    // A re-render of the frame would push the dialog's parameters back in, undoing changes it made to them, so
    // only an update from the caller renders it again, with just the parameters the update names.
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (_initialized)
        {
            return Task.CompletedTask;
        }

        _initialized = true;
        return base.SetParametersAsync(parameters);
    }

    protected override void OnInitialized()
    {
        _parameters = Dialog.Parameters;
        Dialog.ParametersChanged += OnParametersChanged;
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent(0, Dialog.ContentType!);
        foreach (var (name, value) in _parameters)
        {
            builder.AddComponentParameter(1, name, value);
        }

        builder.CloseComponent();
    }

    private void OnParametersChanged(IReadOnlyDictionary<string, object?> parameters) => InvokeAsync(() =>
    {
        _parameters = parameters;
        StateHasChanged();
    });

    public void Dispose() => Dialog.ParametersChanged -= OnParametersChanged;
}
