using System.Reflection;
using System.Text.Json.Nodes;
using Trailblazor.Docs.Examples;
using Trailblazor.Tests.Docs;
using Trailblazor.Tokens;

namespace Trailblazor.Tests;

public class TokenSetsTests
{
    private static readonly string Stylesheet =
        File.ReadAllText(Path.Combine(Repository.Root, "src", "Trailblazor", "wwwroot", "trailblazor.css"));

    private static readonly Dictionary<string, JsonObject> Files = TokenSets.Write(Stylesheet)
        .ToDictionary(file => file.Name, file => JsonNode.Parse(file.Json)!.AsObject());

    private static readonly string[] Types =
        ["color", "dimension", "fontFamily", "fontWeight", "duration", "cubicBezier", "number", "shadow"];

    private static readonly string[] ColorSpaces = ["srgb", "oklch"];

    [Fact]
    public void Write_ShouldListEveryTokenOfTheReferenceTable_WhenGivenTheStylesheet()
    {
        var tokens = Files["tokens.json"];
        var written = Tokens(tokens).Select(token => $"--tb-{token.Path.Replace('.', '-')}")
            .Concat(Css(tokens).Select(entry => entry.Key)).ToHashSet();
        var reference = DesignTokens.Reference().Select(token => token.Name)
            .Concat(DesignTokens.Ramps().SelectMany(ramp => ramp.Tokens)).ToList();

        Assert.NotEmpty(reference);
        Assert.All(reference, name => Assert.Contains(name, written));
    }

    [Fact]
    public void Write_ShouldResolveEveryAlias_WhenEachFileIsLoadedOverTheFilesBeneathIt()
    {
        Assert.All(Files.Keys, file =>
        {
            var loaded = Beneath(file).Append(file).SelectMany(name => Tokens(Files[name]))
                .GroupBy(token => token.Path).ToDictionary(group => group.Key, group => group.Last().Token);
            foreach (var (path, token) in Tokens(Files[file]))
            {
                var target = token;
                for (var hops = 0; target["$value"] is JsonValue alias && alias.ToString().StartsWith('{'); hops++)
                {
                    Assert.True(hops < 10, $"{path} in {file} aliases in a loop.");
                    Assert.True(loaded.TryGetValue(alias.ToString()[1..^1], out target), $"{path} in {file}: {alias}");
                    Assert.Equal((string?)token["$type"], (string?)target!["$type"]);
                }
            }
        });
    }

    [Fact]
    public void Write_ShouldGiveEveryTokenAKnownTypeAndAValueOfThatType_WhenGivenTheStylesheet()
    {
        Assert.All(Files, file =>
        {
            Assert.All(Groups(file.Value), group => Assert.All(group.Members.Select(member => member.Key),
                name => Assert.DoesNotMatch(@"[.{}]|^\$(?!description$|extensions$)", name)));
            Assert.All(Tokens(file.Value), token =>
            {
                Assert.Empty(token.Token.Select(member => member.Key).Except(["$type", "$value", "$description"]));
                var type = (string)token.Token["$type"]!;
                Assert.Contains(type, Types);
                Assert.True(IsValue(type, token.Token["$value"]!), $"{token.Path} in {file.Key}");
            });
        });
    }

    [Fact]
    public void Write_ShouldKeepOnlyCssWithNoDtcgFormAsCss_WhenGivenTheStylesheet()
    {
        Assert.Equal(
            ["--tb-control-height-lg", "--tb-control-height-sm", "--tb-letter-spacing-tight", "--tb-scrollbar-width"],
            Files.Values.SelectMany(Css).Select(entry => entry.Key).Distinct().Order());
    }

    [Fact]
    public void Write_ShouldWorkOutAToneStateFromItsFormula_WhenTheModeOrPaletteChangesTheTone()
    {
        // The default primary is graphite 900, oklch(0.33 0.0045 255), in light mode and graphite 50 in dark.
        Assert.Equal("[0.27,0.00414,255]", Components(Files["tokens.json"], "color-primary.hover"));
        Assert.Equal("[0.915,0.000648,255]", Components(Files["tokens.dark.json"], "color-primary.hover"));
        // Cobalt's primary is blue 600, oklch(0.52 0.17 260).
        Assert.Equal("[0.46,0.1564,260]", Components(Files["tokens.cobalt.json"], "color-primary.hover"));
        Assert.Equal("{blue.600}", Files["tokens.cobalt.json"]["color"]!["primary"]!["$value"]!.ToString());
    }

    [Fact]
    public void Write_ShouldWorkOutTheSubtleTextAndFocusColors_WhenTheDefaultPrimaryIsRead()
    {
        // Light: calc(0.89 + 0.055 * min(c / 0.05, 1)) calc(c * 0.3), min(l, 0.47) and min(l, 0.55) of graphite 900.
        Assert.Equal("[0.89495,0.00135,255]", Components(Files["tokens.json"], "color-primary.subtle"));
        Assert.Equal("[0.33,0.00414,255]", Components(Files["tokens.json"], "color-primary.text"));
        Assert.Equal("[0.33,0.0045,255]", Components(Files["tokens.json"], "focus-ring.color"));
        // Dark: max(l, 0.81) calc(c * 0.72) of graphite 50, oklch(0.975 0.0009 255), for both.
        Assert.Equal("[0.975,0.000648,255]", Components(Files["tokens.dark.json"], "color-primary.text"));
        Assert.Equal("[0.975,0.000648,255]", Components(Files["tokens.dark.json"], "focus-ring.color"));
    }

    [Fact]
    public void Write_ShouldGiveTheHoverLayerTheTextColorAtItsShare_WhenTheStylesheetMixesItWithTransparent()
    {
        var hover = Files["tokens.json"]["color"]!["hover"]!["$value"]!;

        Assert.Equal("[0.33,0.0045,255]", hover["components"]!.ToJsonString());
        Assert.Equal(0.06, (double)hover["alpha"]!);
    }

    [Fact]
    public void Write_ShouldLeaveOutWhatTheFileBeneathAlreadyHas_WhenWritingAnOverlay()
    {
        var dark = Tokens(Files["tokens.dark.json"]).Select(token => token.Path).ToList();

        Assert.Contains("color.background", dark);
        Assert.DoesNotContain("color.warning", dark);
        Assert.DoesNotContain("space.4", dark);
        Assert.Equal(["control.height", "control-padding.block", "control-padding.inline", "item.height", "row.height"],
            Tokens(Files["tokens.compact.json"]).Select(token => token.Path));
    }

    [Fact]
    public void BuiltTokens_ShouldMatchAFreshWrite_WhenTheLibraryIsBuilt()
    {
        var configuration = typeof(TokenSetsTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!
            .Configuration;
        var folder = Path.Combine(Repository.Root, "src", "Trailblazor", "obj", configuration, "net10.0", "tokens");
        var built = Directory.GetFiles(folder, "*.json").ToDictionary(file => Path.GetFileName(file), File.ReadAllText);

        Assert.Equal(TokenSets.Write(Stylesheet).OrderBy(file => file.Name, StringComparer.Ordinal),
            built.Select(file => (file.Key, file.Value)).OrderBy(file => file.Item1, StringComparer.Ordinal));
    }

    // The files a file is loaded over, in order.
    private static IEnumerable<string> Beneath(string file) => file switch
    {
        "tokens.json" => [],
        _ when file.EndsWith(".dark.json", StringComparison.Ordinal) && file != "tokens.dark.json" =>
            ["tokens.json", "tokens.dark.json", file.Replace(".dark.json", ".json", StringComparison.Ordinal)],
        _ => ["tokens.json"],
    };

    private static IEnumerable<(string Path, JsonObject Token)> Tokens(JsonObject file) =>
        Groups(file).SelectMany(group => group.Members.Where(member => !member.Key.StartsWith('$'))
            .Select(member => ($"{group.Key}.{member.Key}", member.Value!.AsObject())));

    private static IEnumerable<(string Key, JsonObject Members)> Groups(JsonObject file) =>
        file.Where(member => !member.Key.StartsWith('$')).Select(member => (member.Key, member.Value!.AsObject()));

    private static IEnumerable<KeyValuePair<string, JsonNode?>> Css(JsonObject file) =>
        file["$extensions"]?[TokenSets.Extension]?["css"]?.AsObject() ?? [];

    private static string Components(JsonObject file, string path)
    {
        var (group, name) = (path.Split('.')[0], path.Split('.')[1]);
        return file[group]![name]!["$value"]!["components"]!.ToJsonString();
    }

    private static bool IsValue(string type, JsonNode value) => value switch
    {
        JsonValue alias when alias.TryGetValue<string>(out var text) && text.StartsWith('{') => text.EndsWith('}'),
        _ => type switch
        {
            "color" => IsColor(value),
            "dimension" => IsMeasure(value, "px", "rem"),
            "duration" => IsMeasure(value, "ms", "s"),
            "number" => value is JsonValue number && number.TryGetValue<double>(out _),
            "fontWeight" => value is JsonValue weight && weight.TryGetValue<double>(out var w) && w is >= 1 and <= 1000,
            "fontFamily" => value is JsonArray fonts && fonts.All(font => font is JsonValue name
                && name.TryGetValue<string>(out _)),
            "cubicBezier" => value is JsonArray { Count: 4 } points && (double)points[0]! is >= 0 and <= 1
                && (double)points[2]! is >= 0 and <= 1,
            "shadow" => value is JsonObject shadow && IsValue("color", shadow["color"]!)
                && new[] { "offsetX", "offsetY", "blur", "spread" }.All(part => IsMeasure(shadow[part], "px", "rem")),
            _ => false,
        },
    };

    private static bool IsColor(JsonNode value) =>
        value is JsonObject color && ColorSpaces.Contains((string?)color["colorSpace"])
        && color["components"] is JsonArray { Count: 3 } components
        && components.Select(component => (double)component!).ToList() is [var first, var second, var third]
        && ((string?)color["colorSpace"] == "srgb"
            ? new[] { first, second, third }.All(channel => channel is >= 0 and <= 1)
            : first is >= 0 and <= 1 && second >= 0 && third is >= 0 and < 360)
        && (color["alpha"] is null || (double)color["alpha"]! is >= 0 and <= 1);

    private static bool IsMeasure(JsonNode? value, params string[] units) =>
        value is JsonObject measure && measure["value"] is JsonValue number && number.TryGetValue<double>(out _)
        && units.Contains((string?)measure["unit"]);
}
