using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// The dialog behind IDialogService.PromptAsync: one labeled line of text, checked before it closes. C#, so it can stay
// internal.
internal sealed class PromptDialog : TbDialogContent<string>, IDisposable
{
    private string _text = "";
    private string? _error;
    // Set while a check runs. Editing the text or closing the dialog cancels it and drops its answer.
    private CancellationTokenSource? _checking;

    [Parameter]
    public string Label { get; set; } = "";

    [Parameter]
    public string? Initial { get; set; }

    [Parameter]
    public Func<string, CancellationToken, Task<string?>> Validate { get; set; } = default!;

    [Parameter]
    public string ConfirmText { get; set; } = "";

    [Parameter]
    public string CancelText { get; set; } = "";

    protected override void OnInitialized() => _text = Initial ?? "";

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbTextField<string>>(0);
        builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), Label);
        builder.AddComponentParameter(2, nameof(TbTextField<string>.Value), _text);
        builder.AddComponentParameter(3, nameof(TbTextField<string>.ValueChanged),
            EventCallback.Factory.Create<string>(this, Changed));
        builder.AddComponentParameter(4, nameof(TbTextField<string>.UpdateOnInput), true);
        builder.AddComponentParameter(5, nameof(TbTextField<string>.Error), _error);
        builder.AddComponentParameter(6, nameof(TbTextField<string>.AutoFocus), true);
        builder.AddComponentParameter(7, nameof(TbTextField<string>.OnEnter),
            EventCallback.Factory.Create(this, SubmitAsync));
        builder.CloseComponent();
        builder.OpenComponent<TbDialogActions>(8);
        builder.AddComponentParameter(9, nameof(TbDialogActions.ChildContent), (RenderFragment)(actions =>
        {
            var attributes = Dialog.Options.AnswerButtonAttributes;
            DialogButtons.Add(actions, 0, this, CancelText, Variant.Outlined, Tone.Neutral, Dialog.CancelAsync,
                attributes: attributes?.Cancel);
            DialogButtons.Add(actions, 10, this, ConfirmText, Variant.Filled, Tone.Primary, SubmitAsync,
                attributes: attributes?.Confirm, loading: _checking is not null);
        }));
        builder.CloseComponent();
    }

    // Editing the text clears the last check's message until it's submitted again.
    private void Changed(string? text)
    {
        (_text, _error) = (text ?? "", null);
        StopChecking();
    }

    private async Task SubmitAsync()
    {
        if (_checking is not null)
        {
            return;
        }

        var checking = _checking = new CancellationTokenSource();
        string? message;
        try
        {
            // The wait ends as the check is canceled, even one that ignores its token.
            message = await Validate(_text, checking.Token).WaitAsync(checking.Token);
        }
        catch (OperationCanceledException) when (checking.IsCancellationRequested)
        {
            return;
        }
        finally
        {
            if (_checking == checking)
            {
                _checking = null;
            }
        }

        // The text can change after the answer arrives and before this runs, and the answer is only for the old text.
        if (checking.IsCancellationRequested)
        {
            return;
        }

        // A blank message accepts the text, as no message does.
        _error = string.IsNullOrWhiteSpace(message) ? null : message;
        if (_error is null)
        {
            await Dialog.CloseAsync(_text);
        }
    }

    private void StopChecking()
    {
        _checking?.Cancel();
        _checking = null;
    }

    public void Dispose() => StopChecking();
}
