using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor.Testing;

/// <summary>bUnit helpers that find Trailblazor components by their labels and names, as a user would, mostly with the
/// same names as the Playwright helpers in Trailblazor.Testing.Playwright.</summary>
public static class TrailblazorMarkupExtensions
{
    /// <summary>The Trailblazor components in this rendered markup.</summary>
    public static TrailblazorMarkup Tb<TComponent>(this IRenderedComponent<TComponent> rendered)
        where TComponent : IComponent
    {
        var dialogs = rendered.Services.GetService<FakeDialogService>();
        return new(FindAll, new ScriptCalls(rendered.Services, rendered.InvokeAsync,
            done => rendered.WaitForStateAsync(done), () => ((IRenderedComponent<IComponent>)rendered)
                .FindComponents<ListeningInputFile>().Select(input => (IRenderedComponent<InputFile>)input),
            // FindComponents leaves out the rendered component itself, which may be the editor.
            () => ((IRenderedComponent<IComponent>)rendered).FindComponents<TbRichTextEditor>()
                .Select(editor => editor.Instance).Append(rendered.Instance as TbRichTextEditor)
                .OfType<TbRichTextEditor>(), () => rendered.Render()));

        IReadOnlyList<IElement> FindAll(string selector)
        {
            // The test is using the page, and maybe a dialog on it, so an open dialog gets more time.
            dialogs?.RestartAnswerTimer();
            return rendered.FindAll(selector);
        }
    }
}
