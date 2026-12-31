#if NET11_0_OR_GREATER
using System.ComponentModel.DataAnnotations;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Internal.Events;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Only .NET 11 has async annotations, so CI's dotnet11 job is the one that runs these.
public class TbPropertyGridAsyncAnnotationsTests : BunitContext
{
    private const string Taken = "That name is taken.";
    private const string NotChecked = "Couldn't check Name. Try again.";

    private readonly NameChecks _checks = new();
    private readonly List<string> _changed = [];
    private Hut _hut = new();

    public TbPropertyGridAsyncAnnotationsTests()
    {
        this.AddTrailblazor();
        Services.AddSingleton(_checks);
    }

    public sealed class Hut
    {
        [FreeName, CustomValidation(typeof(Hut), nameof(FitsTheSign))]
        public string? Name { get; set; } = "Ridge";

        public int SignLength { get; set; } = 10;

        public static ValidationResult? FitsTheSign(string? name, ValidationContext context) =>
            name?.Length > ((Hut)context.ObjectInstance).SignLength ? new("Too long for the sign.") : null;
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Change_ShouldShowTheValueBeingCheckedAndSetItOnlyIfItPasses_WhenAnAsyncAnnotationIsAsked(bool free)
    {
        var cut = RenderHut();

        Name(cut).Change("Lake");

        Assert.Equal(("Lake", "true"), (Name(cut).GetAttribute("value"), Name(cut).GetAttribute("aria-busy")));
        Assert.Equal("Checking…", Status(cut));
        Assert.Equal("Ridge", _hut.Name);
        _checks.Answer(free);
        cut.WaitForAssertion(() => Assert.Null(Name(cut).GetAttribute("aria-busy")));
        Assert.Equal(free ? ("Lake", null) : ("Ridge", Taken), (_hut.Name, Error(cut)));
        Assert.Equal(free ? ["Name"] : [], _changed);
        Assert.Equal("Lake", Name(cut).GetAttribute("value"));
        Assert.Equal(free ? [] : [Taken], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public void Change_ShouldNotAskAnAsyncAnnotation_WhenAnotherCheckRefusesTheValue()
    {
        var cut = RenderHut();

        Name(cut).Change("Ridge above the lake");

        Assert.Equal("Too long for the sign.", Error(cut));
        Assert.Equal(0, _checks.Asked);
    }

    [Fact]
    public void Change_ShouldKeepThePropertyAndAskAgainWhenFocusLeaves_WhenAnAsyncAnnotationThrows()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderHut();
        Name(cut).Change("Lake");

        _checks.Fail();

        cut.WaitForAssertion(() => Assert.Equal(NotChecked, Error(cut)));
        Assert.Equal(("Ridge", "Lake"), (_hut.Name, Name(cut).GetAttribute("value")));
        Assert.Single(telemetry.Failed("hut", "validate"));
        Name(cut).FocusOut();
        Assert.Equal((null, "Checking…"), (Error(cut), Status(cut)));
        _checks.Answer(free: true);
        cut.WaitForAssertion(() => Assert.Equal(("Lake", null), (_hut.Name, Error(cut))));
        Assert.Equal(2, _checks.Asked);
        Assert.DoesNotContain(cut.FindAll("[data-part=property]"), row => row.HasAttribute("blazor:onfocusout"));
    }

    [Fact]
    public void Change_ShouldSetOnlyTheNewestValue_WhenItChangesWhileAnAsyncAnnotationIsAsked()
    {
        _checks.IgnoresCancellation = true;
        var cut = RenderHut();
        Name(cut).Change("Lake");

        Name(cut).Change("Summit");
        _checks.Answer(free: true, "Lake");
        _checks.Answer(free: true, "Summit");

        cut.WaitForAssertion(() => Assert.Equal("Summit", _hut.Name));
        Assert.Equal(["Name"], _changed);
    }

    [Theory]
    [InlineData("The old value")]
    [InlineData("The app's value")]
    [InlineData("Another object")]
    [InlineData("Another object during a search")]
    [InlineData("Read-only")]
    [InlineData("Other fields")]
    [InlineData("Removed")]
    public async Task Change_ShouldKeepThePropertyAndAskNoLonger_WhenTheValueIsReplacedBeforeTheAnswerComes(
        string replacement)
    {
        var first = _hut;
        var cut = RenderHut();
        Name(cut).Change("Lake");

        switch (replacement)
        {
            case "The old value":
                Name(cut).Change("Ridge");
                break;
            case "The app's value":
                _hut.Name = "Summit";
                cut.Render();
                break;
            case "Another object":
                _hut = new() { Name = "Summit" };
                cut.Render(parameters => parameters.Add(grid => grid.Model, _hut));
                break;
            case "Another object during a search":
                cut.Render(parameters => parameters.Add(grid => grid.Searchable, true));
                await cut.Find("[data-part=search] input").InputAsync("Sign");
                cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-name=Name]")));
                _hut = new();
                cut.Render(parameters => parameters.Add(grid => grid.Model, _hut));
                break;
            case "Read-only":
                cut.Render(parameters => parameters.Add(grid => grid.ReadOnly, true));
                break;
            case "Other fields":
                cut.Render(parameters => parameters.Add(grid => grid.Fields,
                    [.. PropertyGridField.For(_hut).Where(field => field.Name != "Name")]));
                break;
            default:
                await DisposeComponentsAsync();
                break;
        }

        Assert.Empty(_checks.Waiting);
        Assert.Equal(replacement == "The app's value" ? "Summit" : "Ridge", first.Name);
        Assert.Empty(_changed);
        if (replacement == "Other fields")
        {
            cut.Render(parameters => parameters.Add(grid => grid.Fields, null));
            Assert.Equal(("Ridge", null), (Name(cut).GetAttribute("value"), Name(cut).GetAttribute("aria-busy")));
        }
    }

    [Fact]
    public async Task Change_ShouldRefuseTheValue_WhenAnotherPropertyMakesItWrongBeforeTheAnswerComes()
    {
        var cut = RenderHut();
        var length = cut.Tb().PropertyGrid("Hut").NumberField("Sign length");
        Name(cut).Change("Lakeside");

        await length.EnterAsync("6");
        _checks.Answer(free: true);

        cut.WaitForAssertion(() => Assert.Equal("Too long for the sign.", Error(cut)));
        Assert.Equal(("Ridge", 6), (_hut.Name, _hut.SignLength));
        Assert.Equal(["SignLength"], _changed);
        var change = length.EnterAsync("12");
        _checks.Answer(free: true);
        await change.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("Lakeside", _hut.Name);
        Assert.Equal(["SignLength", "SignLength", "Name"], _changed);
    }

    [Fact]
    public async Task Change_ShouldAskNothingMore_WhenTheGridIsRemovedWhileTheAppHandlesTheChange()
    {
        var handled = new TaskCompletionSource();
        var cut = RenderHut();
        cut.Render(parameters => parameters.Add(grid => grid.OnChange, _ => handled.Task));
        Name(cut).Change("Ridge above the lake");

        var change = cut.Find("[data-name=SignLength] input").TriggerEventAsync("ontbnumberchange",
            new NumberChangeEventArgs { Value = "40" });
        await DisposeComponentsAsync();
        handled.SetResult();
        await change.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

        Assert.Equal((40, 0), (_hut.SignLength, _checks.Asked));
    }

    private IRenderedComponent<TbPropertyGrid<Hut>> RenderHut() => Render<TbPropertyGrid<Hut>>(parameters =>
        parameters.Add(grid => grid.Label, "Hut").Add(grid => grid.Model, _hut)
            .Add(grid => grid.TelemetryName, "hut").Add(grid => grid.OnChange, field => _changed.Add(field.Name)));

    private static AngleSharp.Dom.IElement Name(IRenderedComponent<TbPropertyGrid<Hut>> cut) =>
        cut.Find("[data-name=Name] input");

    private static string Status(IRenderedComponent<TbPropertyGrid<Hut>> cut) =>
        cut.Find("[data-name=Name] [data-part=validation-status]").TextContent.Trim();

    private static string? Error(IRenderedComponent<TbPropertyGrid<Hut>> cut) =>
        cut.FindAll("[data-name=Name] [data-part=error]").SingleOrDefault()?.TextContent.Trim();
}
#endif
