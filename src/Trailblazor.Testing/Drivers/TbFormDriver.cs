using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>A <c>TbForm</c>, found by its name.</summary>
public sealed class TbFormDriver
{
    private readonly Func<IElement> _find;

    internal TbFormDriver(Func<IElement> find) => _find = find;

    /// <summary>The form.</summary>
    public IElement Element => _find();

    /// <summary>The messages the form's fields show, in order.</summary>
    public IReadOnlyList<string> Errors => [.. _find().QuerySelectorAll("[data-part=error] [data-part=message]")
        .Select(message => message.TextContent.Trim())];

    /// <summary>Submits the form as its submit button does: it raises <c>OnSubmit</c> when it has one, and otherwise
    /// checks the fields and raises <c>OnValidSubmit</c> or <c>OnInvalidSubmit</c>. A disabled form ignores it, and so
    /// does a form still handling an earlier submit. Throws on a static page, where the form would post with the
    /// browser.</summary>
    public async Task SubmitAsync()
    {
        var form = _find();
        if (form.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the form posts with the browser; render it on an "
                + "interactive page to submit it.");
        }

        await form.SubmitAsync();
    }
}
