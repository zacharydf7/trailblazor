using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Trailblazor.Docs.Examples;

namespace Trailblazor.Docs.Shared;

// Notes written as plain text, as the example catalog keeps them, in CatalogMarkup's syntax.
public static class DocsText
{
    // Text for a list item, a table cell or a callout. One paragraph renders inline, so it can also sit in a paragraph;
    // text with more blocks needs a place that can hold them.
    public static RenderFragment Render(string text) =>
        CatalogMarkup.Blocks(text) is [CatalogParagraph paragraph] ? Inline(paragraph.Text) : Blocks(text);

    // Text for a place that holds blocks, such as a section: each paragraph a TbText, each list and table its own.
    public static RenderFragment Blocks(string text) => Blocks(CatalogMarkup.Blocks(text));

    public static RenderFragment Blocks(IEnumerable<CatalogBlock> blocks) => builder =>
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case CatalogParagraph paragraph:
                    builder.OpenComponent<TbText>(0);
                    builder.AddComponentParameter(1, nameof(TbText.ChildContent), Inline(paragraph.Text));
                    builder.CloseComponent();
                    break;
                case CatalogList list:
                    builder.OpenElement(2, "ul");
                    builder.AddAttribute(3, "class", "docs-list");
                    foreach (var item in list.Items)
                    {
                        builder.OpenElement(4, "li");
                        builder.AddContent(5, Inline(item));
                        builder.CloseElement();
                    }

                    builder.CloseElement();
                    break;
                case CatalogTable table:
                    Table(builder, table);
                    break;
            }
        }
    };

    private static void Table(RenderTreeBuilder builder, CatalogTable table)
    {
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "docs-api docs-text-table");
        builder.OpenElement(2, "table");
        builder.OpenElement(3, "thead");
        Row(builder, table.Rows[0], "th");
        builder.CloseElement();
        builder.OpenElement(4, "tbody");
        foreach (var row in table.Rows.Skip(1))
        {
            Row(builder, row, "td");
        }

        builder.CloseElement();
        builder.CloseElement();
        builder.CloseElement();
    }

    private static void Row(RenderTreeBuilder builder, IReadOnlyList<string> cells, string cell)
    {
        builder.OpenElement(0, "tr");
        foreach (var text in cells)
        {
            builder.OpenElement(1, cell);
            builder.AddAttribute(2, "scope", cell == "th" ? "col" : null);
            builder.AddContent(3, Inline(text));
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    // Renders the catalog's code as a <code> element and its links as <a> elements.
    private static RenderFragment Inline(string text) => builder =>
    {
        var at = 0;
        foreach (Match match in CatalogMarkup.Pattern().Matches(text))
        {
            builder.AddContent(0, text[at..match.Index]);
            if (match.Groups["code"].Success)
            {
                builder.OpenElement(1, "code");
                builder.AddContent(2, match.Groups["code"].Value);
                builder.CloseElement();
            }
            else
            {
                builder.OpenElement(3, "a");
                builder.AddAttribute(4, "href", match.Groups["path"].Value);
                builder.AddContent(5, match.Groups["link"].Value);
                builder.CloseElement();
            }

            at = match.Index + match.Length;
        }

        builder.AddContent(6, text[at..]);
    };
}
