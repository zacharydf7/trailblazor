using System.Reflection;
using System.Text.RegularExpressions;
using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Icons.Generator;
using Trailblazor.Icons.Material;

namespace Trailblazor.Tests.Docs;

public partial class ComingFromGuideTests : DocsTest
{
    private const string GuidePath = "guides/coming-from-another-library";

    private static readonly Type[] PublicTypes =
        [.. typeof(TbButton).Assembly.GetExportedTypes(), .. typeof(MaterialSymbols).Assembly.GetExportedTypes()];

    [Fact]
    public void ComingFromGuide_ShouldNameOnlyRealMembers_WhenRendered()
    {
        var code = PageAt(GuidePath).FindAll(".docs-article__body td code").Select(element => element.TextContent)
            .ToList();

        var tokens = code.SelectMany(text => CustomProperties().Matches(text)).Select(match => match.Value)
            .Where(token => !token.Contains('*'));
        var names = code.Select(text => CustomProperties().Replace(text, ""))
            .Select(text => AttributeValue().Replace(ElementText().Replace(text, "><"), " $1 "))
            .SelectMany(text => Name().Matches(text)).Select(match => match.Value);

        Assert.NotEmpty(code);
        Assert.Equal([], tokens.Where(token => !TbTokens.Theme.Concat(TbTokens.Component).Contains(token)));
        Assert.Equal([], names.Where(name => !Exists(name.Split('.'))).Distinct());
    }

    [Fact]
    public void ComingFromGuide_ShouldLinkOnlyPagesAndSectionsTheSiteHas_WhenRendered()
    {
        var links = PageAt(GuidePath).FindAll(".docs-article__body a[href]").Select(link => link.GetAttribute("href")!)
            .Where(href => href.StartsWith("components/", StringComparison.Ordinal)
                || href.StartsWith("guides/", StringComparison.Ordinal)
                && !href.EndsWith(".md", StringComparison.Ordinal))
            .Distinct().ToList();

        Assert.NotEmpty(links);
        // Each page renders once, as two copies of a page's examples would share their move groups' list ids.
        Dictionary<string, string> pages = [];
        Assert.All(links, link =>
        {
            var parts = link.Split('#');
            var path = parts[0];
            var section = parts.Length > 1 ? parts[1] : null;
            var name = path.StartsWith("components/", StringComparison.Ordinal) ? path["components/".Length..] : null;
            var known = name is null ? GuideCatalog.All.Any(guide => guide.Path == path)
                : ExampleCatalog.Find(name) is not null;
            Assert.True(known, $"{path} isn't a page the site has.");
            if (section is not null)
            {
                if (!pages.TryGetValue(path, out var markup))
                {
                    pages[path] = markup = name is null ? PageAt(path).Markup : ComponentPage(name).Markup;
                }

                Assert.True(markup.Contains($"id=\"{section}\"", StringComparison.Ordinal),
                    $"{link} has no such section.");
            }
        });
    }

    [Fact]
    public void ComingFromGuide_ShouldListOnlyOlderIconNamesThePackageLacks_WhenRendered()
    {
        var names = PageAt(GuidePath).FindAll("[aria-label='Icon names with no alias'] code")
            .Select(code => code.TextContent).ToList();

        Assert.Contains("image_not_supported", names);
        Assert.Equal([], names.Where(name => typeof(MaterialSymbols.Outlined).GetProperty(IconSet.PropertyName(name)!)
            is not null));
    }

    // A dotted name such as Tone.Danger or TrailblazorOptions.Theme.Mode must lead from a public type through its
    // members; a name that starts with a variable, such as trail.Name, or stands alone needs only to be a member.
    private static bool Exists(string[] parts)
    {
        if (!char.IsUpper(parts[0][0]) && !parts[0].StartsWith('_'))
        {
            return parts.Skip(1).All(part => !char.IsUpper(part[0]) || IsMember(part));
        }

        IEnumerable<Type> current = PublicTypes.Where(type => NameOf(type) == parts[0]);
        foreach (var part in parts.Skip(1))
        {
            current = [.. current.SelectMany(type => Step(type, part))];
        }

        return current.Any() || parts.Length == 1 && (IsMember(parts[0]) || IsTypeParameter(parts[0]));
    }

    private static IEnumerable<Type> Step(Type type, string name) =>
        type.GetMember(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static
            | BindingFlags.FlattenHierarchy).Select(member => member switch
        {
            Type nested => nested,
            PropertyInfo property => property.PropertyType,
            FieldInfo field => field.FieldType,
            MethodInfo method => method.ReturnType,
            _ => typeof(object),
        });

    private static bool IsMember(string name) => PublicTypes.Any(type => Step(type, name).Any());

    private static bool IsTypeParameter(string name) => PublicTypes.Any(type =>
        type.GetGenericArguments().Any(argument => argument.Name == name)
        || type.GetMethods().Any(method => method.GetGenericArguments().Any(argument => argument.Name == name)));

    private static string NameOf(Type type) => type.Name.Split('`')[0];

    [GeneratedRegex("--tb-[a-z0-9*-]+")]
    private static partial Regex CustomProperties();

    // Text inside an element, such as Save in <TbButton>Save</TbButton>, is content rather than a name.
    [GeneratedRegex(">[^<]*<")]
    private static partial Regex ElementText();

    // An attribute's value, such as Tone="Tone.Danger", is pulled out between spaces so it doesn't run into its name.
    [GeneratedRegex("=\"([^\"]*)\"")]
    private static partial Regex AttributeValue();

    [GeneratedRegex(@"[A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_][A-Za-z0-9_]*)*")]
    private static partial Regex Name();
}
