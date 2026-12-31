using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;

namespace Trailblazor.Tests;

public class TbContractTests
{
    // An app's own field, built on a Trailblazor one, which keeps every rule.
    private sealed class NameField : ComponentBase
    {
        [Parameter, EditorRequired]
        public string Label { get; set; } = "";

        [Parameter]
        public string? Value { get; set; }

        [Parameter]
        public EventCallback<string?> ValueChanged { get; set; }

        [Parameter]
        public bool Disabled { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbTextField<string>>(0);
            builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), Label);
            builder.AddComponentParameter(2, nameof(TbTextField<string>.Value), Value);
            builder.AddComponentParameter(3, nameof(TbTextField<string>.ValueChanged), ValueChanged);
            builder.AddComponentParameter(4, nameof(TbTextField<string>.Disabled), Disabled);
            builder.CloseComponent();
        }
    }

    // A field that breaks the rules: it reports the value it's given, keeps listening after it's gone, and gives its
    // buttons new handlers on every render.
    private sealed class CarelessField : ComponentBase
    {
        [Inject]
        private NavigationManager Navigation { get; set; } = default!;

        [Parameter]
        public string? Value { get; set; }

        [Parameter]
        public EventCallback<string?> ValueChanged { get; set; }

        protected override void OnInitialized() => Navigation.LocationChanged += (_, _) => { };

        protected override Task OnParametersSetAsync() => ValueChanged.InvokeAsync(Value);

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            foreach (var choice in new[] { "Pine", "Cedar" })
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, () => Value = choice));
                builder.AddAttribute(2, "onblur", EventCallback.Factory.Create(this, () => Value = choice));
                builder.AddContent(3, choice);
                builder.CloseElement();
            }
        }
    }

    // A field that takes no notice of Disabled.
    private sealed class StubbornField : ComponentBase
    {
        [Parameter]
        public string? Value { get; set; }

        [Parameter]
        public EventCallback<string?> ValueChanged { get; set; }

        [Parameter]
        public bool Disabled { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, Choose));
            builder.CloseElement();
        }

        private Task Choose() => ValueChanged.InvokeAsync("Cedar");
    }

    // A watch that keeps its timer and its browser callback when it's gone.
    private sealed class LingeringWatch : ComponentBase
    {
        // Held in a field like a real component's timer: one nothing refers to can be garbage-collected and never fire.
        private ITimer? _timer;

        [Inject]
        private TimeProvider Time { get; set; } = default!;

        [Inject]
        private IJSRuntime Script { get; set; } = default!;

        [Parameter]
        public EventCallback OnTick { get; set; }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                _timer = Time.CreateTimer(_ => InvokeAsync(OnTick.InvokeAsync), null, TimeSpan.FromMinutes(1),
                    Timeout.InfiniteTimeSpan);
                await Script.InvokeVoidAsync("watch", DotNetObjectReference.Create(this));
            }
        }
    }

    // A list whose rows each have a checkbox and a remove button, with handlers kept from render to render.
    private sealed class TrailList : ComponentBase
    {
        private readonly List<string> _trails = ["Pine", "Cedar"];
        private readonly Dictionary<string, Action> _removes = [];
        private readonly Action _check = () => { };

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            foreach (var trail in _trails)
            {
                builder.OpenElement(0, "li");
                builder.SetKey(trail);
                builder.OpenElement(1, "input");
                builder.AddAttribute(2, "type", "checkbox");
                builder.AddAttribute(3, "onchange", EventCallback.Factory.Create(this, _check));
                builder.CloseElement();
                builder.OpenElement(4, "button");
                builder.AddAttribute(5, "aria-label", $"Remove {trail}");
                builder.AddAttribute(6, "onclick", EventCallback.Factory.Create(this, RemoveOf(trail)));
                builder.CloseElement();
                builder.CloseElement();
            }
        }

        private Action RemoveOf(string trail) =>
            _removes.TryGetValue(trail, out var remove) ? remove : _removes[trail] = () => _trails.Remove(trail);
    }

    // An app's own list, built on a sortable one. Each move handle's menu attaches its script when the handle is
    // first used, and the handle listens for that use only.
    private sealed class TrailOrder : ComponentBase
    {
        private static readonly string[] Trails = ["Pine", "Cedar"];

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbSortable<string>>(0);
            builder.AddComponentParameter(1, nameof(TbSortable<string>.Items), Trails);
            builder.AddComponentParameter(2, nameof(TbSortable<string>.Label), "Trails");
            builder.AddComponentParameter(3, nameof(TbSortable<string>.ItemTemplate),
                (RenderFragment<string>)(trail => text => text.AddContent(0, trail)));
            builder.CloseComponent();
        }
    }

    // An app's own table, built on a data grid whose rows can be moved. Each row's handle waits for its first use too.
    private sealed class TrailTable : ComponentBase
    {
        private static readonly string[] Trails = ["Pine", "Cedar"];

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbDataGrid<string>>(0);
            builder.AddComponentParameter(1, nameof(TbDataGrid<string>.Items), Trails);
            builder.AddComponentParameter(2, nameof(TbDataGrid<string>.AriaLabel), "Trails");
            builder.AddComponentParameter(3, nameof(TbDataGrid<string>.OnMove),
                EventCallback.Factory.Create<SortableMove<string>>(this, _ => { }));
            builder.AddComponentParameter(4, nameof(TbDataGrid<string>.ChildContent), (RenderFragment)(columns =>
            {
                columns.OpenComponent<TbColumn<string, object?>>(0);
                columns.AddComponentParameter(1, nameof(TbColumn<string, object?>.Field),
                    (Expression<Func<string, object?>>)(name => name));
                columns.AddComponentParameter(2, nameof(TbColumn<string, object?>.Title), "Name");
                columns.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    // How a CarelessTrigger departs from a Trailblazor trigger that waits for its first use. Whatever its flaw, it
    // drops its key handler once used, which no Trailblazor trigger does.
    public enum TriggerFlaw
    {
        // Otherwise like a Trailblazor trigger: the mark and the focus and click handlers are dropped together.
        DropsItsKeyHandler,
        CarriesNoMark,
        KeepsItsMark,
        SwapsItsFocusHandler,
    }

    // A trigger that waits for its first use. It keeps its blur handler, so it is still a part with events once it
    // has been used.
    private sealed class CarelessTrigger : ComponentBase
    {
        private bool _used;

        [Parameter]
        public TriggerFlaw Flaw { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "data-attach-on-use",
                Flaw != TriggerFlaw.CarriesNoMark && (!_used || Flaw == TriggerFlaw.KeepsItsMark));
            if (!_used)
            {
                builder.AddAttribute(2, "onclick", EventCallback.Factory.Create(this, Use));
                builder.AddAttribute(3, "onfocus", EventCallback.Factory.Create(this, Use));
                builder.AddAttribute(4, "onkeydown", EventCallback.Factory.Create(this, Press));
            }
            else if (Flaw == TriggerFlaw.SwapsItsFocusHandler)
            {
                builder.AddAttribute(3, "onfocus", EventCallback.Factory.Create(this, Press));
            }

            builder.AddAttribute(5, "onblur", EventCallback.Factory.Create(this, Press));
            builder.AddContent(6, "Move");
            builder.CloseElement();
        }

        private void Use() => _used = true;

        private static void Press()
        {
        }
    }

    private sealed class LinkField : ComponentBase
    {
        [Parameter]
        public Uri? Link { get; set; }

        [Parameter]
        public EventCallback<Uri?> LinkChanged { get; set; }
    }

    private sealed class LinksField : ComponentBase
    {
        [Parameter]
        public IReadOnlyList<Uri>? Links { get; set; }

        [Parameter]
        public EventCallback<IReadOnlyList<Uri>?> LinksChanged { get; set; }
    }

    private sealed class DistanceField : ComponentBase
    {
        [Parameter]
        public SliderRange<double> Distance { get; set; }

        [Parameter]
        public EventCallback<SliderRange<double>> DistanceChanged { get; set; }
    }

    public enum StaticFlaw
    {
        None,
        CallsAScript,
        LosesItsName,
        Throws,
    }

    // A field for a form on a static page: it passes its ValueExpression on, unless its flaw is to lose it.
    private sealed class PostedField : ComponentBase
    {
        [Inject]
        private IJSRuntime Script { get; set; } = default!;

        [Parameter]
        public string? Value { get; set; }

        [Parameter]
        public EventCallback<string?> ValueChanged { get; set; }

        [Parameter]
        public Expression<Func<string?>>? ValueExpression { get; set; }

        [Parameter]
        public StaticFlaw Flaw { get; set; }

        protected override async Task OnInitializedAsync()
        {
            if (Flaw is StaticFlaw.CallsAScript)
            {
                await Script.InvokeVoidAsync("remember");
            }
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (Flaw is StaticFlaw.Throws && !RendererInfo.IsInteractive)
            {
                throw new NotSupportedException("Only on an interactive page.");
            }

            builder.OpenComponent<TbTextField<string>>(0);
            builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), "Name");
            builder.AddComponentParameter(2, nameof(TbTextField<string>.Value), Value);
            builder.AddComponentParameter(3, nameof(TbTextField<string>.ValueChanged), ValueChanged);
            if (Flaw is not StaticFlaw.LosesItsName)
            {
                builder.AddComponentParameter(4, nameof(TbTextField<string>.ValueExpression), ValueExpression);
            }

            builder.CloseComponent();
        }
    }

    private sealed class InteractiveServerAttribute(bool prerender = true) : RenderModeAttribute
    {
        public override IComponentRenderMode Mode => new InteractiveServerRenderMode(prerender);
    }

    // Interactive by its own render mode. It needs a cascading value, and its map needs a service the test hasn't got.
    [InteractiveServer]
    private sealed class RegionBanner : ComponentBase
    {
        [CascadingParameter]
        public TrailNames Names { get; set; } = default!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, Names.First);
            builder.OpenComponent<RegionMap>(1);
            builder.CloseComponent();
        }
    }

    private sealed class RegionMap : ComponentBase
    {
        protected override void OnInitialized() => throw new NotSupportedException("There's no map service.");
    }

    // Reads from a script only once interactive: TbAsyncContent waits for that, and the map isn't prerendered.
    [InteractiveServer]
    private sealed class LiveConditions(IJSRuntime script) : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbAsyncContent>(0);
            builder.AddComponentParameter(1, nameof(TbAsyncContent.Label), "conditions");
            builder.AddComponentParameter(2, nameof(TbAsyncContent.Load),
                (Func<CancellationToken, Task>)(token => script.InvokeVoidAsync("readConditions", token).AsTask()));
            builder.CloseComponent();
            builder.OpenComponent<LiveMap>(3);
            builder.CloseComponent();
        }
    }

    [InteractiveServer(prerender: false)]
    private sealed class LiveMap(IJSRuntime script) : ComponentBase
    {
        protected override Task OnInitializedAsync() => script.InvokeVoidAsync("drawMap").AsTask();
    }

    // Shows its field once it has loaded, which waits on the clock.
    private sealed class SlowField(TimeProvider time) : ComponentBase
    {
        private bool _loaded;

        [Parameter]
        public Expression<Func<string?>>? ValueExpression { get; set; }

        protected override async Task OnInitializedAsync()
        {
            await Task.Delay(TimeSpan.FromSeconds(30), time);
            _loaded = true;
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (_loaded)
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), "Name");
                builder.AddComponentParameter(2, nameof(TbTextField<string>.ValueExpression), ValueExpression);
                builder.CloseComponent();
            }
        }
    }

    // Trailblazor's announcer is a scoped service.
    private sealed class SpokenNotice(IAnnouncer announcer) : ComponentBase
    {
        protected override void OnAfterRender(bool firstRender) => announcer.Polite("The trail is open.");
    }

    private sealed class TrailNames
    {
        public string First => "Pine";
    }

    private sealed class TrailNameText : ComponentBase
    {
        [Inject]
        private TrailNames Names { get; set; } = default!;

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Names.First);
    }

    [Fact]
    public async Task VerifyAsync_ShouldPass_WhenTheComponentKeepsEveryRule()
    {
        await TbContract.VerifyAsync<NameField>(setup => setup.Parameter(nameof(NameField.Label), "Name"));
    }

    [Fact]
    public async Task VerifyAsync_ShouldListEachRuleItBreaks_WhenTheComponentBreaksThem()
    {
        var error = await Assert.ThrowsAsync<TbContractException>(() => TbContract.VerifyAsync<CarelessField>());

        Assert.Contains(error.Failures, failure => failure.Contains("raised ValueChanged"));
        Assert.Contains(error.Failures, failure => failure.Contains("left a handler behind"));
        Assert.Contains(error.Failures, failure => failure.Contains("lost its onclick handler"));
        Assert.Contains(error.Failures, failure => failure.Contains("lost its onblur handler"));
    }

    [Fact]
    public async Task VerifyAsync_ShouldAskForSamples_WhenABoundTypeHasNone()
    {
        var error = await Assert.ThrowsAsync<TbContractException>(() => TbContract.VerifyAsync<LinkField>());

        Assert.Equal("Call Sample with two Uri values, so Link can be set from the parent.",
            Assert.Single(error.Failures));
    }

    [Fact]
    public async Task VerifyAsync_ShouldSetTheSamplesGiven_WhenABoundTypeHasThem()
    {
        await TbContract.VerifyAsync<LinkField>(setup =>
            setup.Sample(new Uri("https://example.com/pine"), new Uri("https://example.com/cedar")));
    }

    [Fact]
    public async Task VerifyAsync_ShouldSetSamplesOfATypeTheBoundOneAccepts_WhenGivenThem()
    {
        await TbContract.VerifyAsync<LinksField>(setup =>
            setup.Sample(new[] { new Uri("https://example.com/pine") },
                new[] { new Uri("https://example.com/cedar") }));
    }

    [Fact]
    public async Task VerifyAsync_ShouldNeedNoSamples_WhenTheBoundTypeIsARangeOfATypeWithSamples()
    {
        await TbContract.VerifyAsync<DistanceField>();
    }

    [Fact]
    public async Task VerifyAsync_ShouldPass_WhenRemovingARowMovesTheNextRowsPartsIntoItsPlace()
    {
        await TbContract.VerifyAsync<TrailList>();
    }

    [Fact]
    public async Task VerifyAsync_ShouldPass_WhenAListsMoveHandlesDropTheirFirstUseHandlersOnceUsed()
    {
        await TbContract.VerifyAsync<TrailOrder>();
    }

    [Fact]
    public async Task VerifyAsync_ShouldPass_WhenAGridsRowHandlesDropTheirFirstUseHandlersOnceUsed()
    {
        await TbContract.VerifyAsync<TrailTable>();
    }

    [Fact]
    public async Task VerifyAsync_ShouldReportTheOtherHandler_WhenATriggerDropsItWithItsFirstUseHandlers()
    {
        var error = await Assert.ThrowsAsync<TbContractException>(() => TbContract.VerifyAsync<CarelessTrigger>());

        Assert.Contains("lost its onkeydown handler", Assert.Single(error.Failures));
    }

    [Theory]
    [InlineData(TriggerFlaw.CarriesNoMark)]
    [InlineData(TriggerFlaw.KeepsItsMark)]
    [InlineData(TriggerFlaw.SwapsItsFocusHandler)]
    public async Task VerifyAsync_ShouldReportTheFocusHandlerToo_WhenGivenATriggerThatIsNotDoneWaitingAsItsMarkSays(
        TriggerFlaw flaw)
    {
        var error = await Assert.ThrowsAsync<TbContractException>(() => TbContract.VerifyAsync<CarelessTrigger>(
            setup => setup.Parameter(nameof(CarelessTrigger.Flaw), flaw)));

        Assert.Contains(error.Failures, failure => failure.Contains("lost its onkeydown handler"));
        Assert.Contains(error.Failures, failure => failure.Contains("lost its onfocus handler"));
    }

    [Fact]
    public async Task VerifyAsync_ShouldReportAChangedValue_WhenTheFieldChangesItWhileDisabled()
    {
        var error = await Assert.ThrowsAsync<TbContractException>(() => TbContract.VerifyAsync<StubbornField>());

        Assert.Contains("StubbornField changed its value while Disabled.", error.Failures);
    }

    [Fact]
    public async Task VerifyAsync_ShouldReportWhatKeepsRunning_WhenTheComponentIsDisposed()
    {
        var error = await Assert.ThrowsAsync<TbContractException>(() => TbContract.VerifyAsync<LingeringWatch>(
            setup => setup.Context(context => context.JSInterop.SetupVoid("watch", _ => true))));

        Assert.Equal(["LingeringWatch left a reference to LingeringWatch that the browser can still call.",
            "LingeringWatch called its parent after it was disposed."], error.Failures);
    }

    [Fact]
    public async Task VerifyAsync_ShouldPass_WhenAFieldPostsItsValueFromAStaticPage()
    {
        await TbContract.VerifyAsync<PostedField>();
    }

    [Fact]
    public async Task VerifyAsync_ShouldRenderTheStaticPageAsTheTestIsSetUp_WhenItCascadesAValueAndStubsAComponent()
    {
        await TbContract.VerifyAsync<RegionBanner>(setup => setup.Context(context =>
        {
            context.RenderTree.Add<CascadingValue<TrailNames>>(parameters => parameters
                .Add(cascade => cascade.Value, new TrailNames()));
            context.ComponentFactories.AddStub<RegionMap>();
        }));
    }

    [Fact]
    public async Task VerifyAsync_ShouldPass_WhenAConstructorTakesAScopedService()
    {
        await TbContract.VerifyAsync<SpokenNotice>();
    }

    [Fact]
    public async Task VerifyAsync_ShouldPass_WhenScriptsAreCalledOnlyWhereARenderModeAllowsThem()
    {
        await TbContract.VerifyAsync<LiveConditions>(setup => setup.Context(context =>
        {
            context.JSInterop.SetupVoid("readConditions", _ => true).SetVoidResult();
            context.JSInterop.SetupVoid("drawMap", _ => true).SetVoidResult();
        }));
    }

    [Fact]
    public async Task CheckStaticAsync_ShouldWaitForTheField_WhenAComponentLoadsBeforeShowingIt()
    {
        var time = new FakeTimeProvider();
        await using var context = new TbContractSetup().CreateContext(time);

        Assert.Empty(await ContractRules.CheckStaticAsync(context, time, typeof(SlowField), []));
    }

    [Fact]
    public async Task VerifyAsync_ShouldLeaveOutTheStaticPage_WhenTheComponentIsInteractiveOnly()
    {
        await TbContract.VerifyAsync<PostedField>(setup => setup.InteractiveOnly()
            .Parameter(nameof(PostedField.Flaw), StaticFlaw.LosesItsName));
    }

    [Theory]
    [InlineData(StaticFlaw.CallsAScript, "PostedField called the script remember while it rendered, which throws on a "
        + "static or prerendered page. Call it from OnAfterRenderAsync.")]
    [InlineData(StaticFlaw.LosesItsName, "PostedField takes a ValueExpression, but renders no input with a name on a "
        + "static page, so a form there wouldn't post its value. Pass the ValueExpression on to the field inside, or "
        + "call InteractiveOnly if it isn't meant for a static page.")]
    [InlineData(StaticFlaw.Throws, "PostedField failed on a static page: System.NotSupportedException: Only on an "
        + "interactive page.")]
    public async Task VerifyAsync_ShouldReportWhatFailsOnAStaticPage_WhenGivenAFieldThatOnlyWorksWhenInteractive(
        StaticFlaw flaw, string expected)
    {
        var error = await Assert.ThrowsAsync<TbContractException>(() => TbContract.VerifyAsync<PostedField>(setup =>
            setup.Parameter(nameof(PostedField.Flaw), flaw)
                .Context(context => context.JSInterop.SetupVoid("remember").SetVoidResult())));

        Assert.StartsWith(expected, Assert.Single(error.Failures), StringComparison.Ordinal);
    }

    [Fact]
    public async Task VerifyAsync_ShouldRenderWithTheServicesGiven_WhenTheComponentNeedsThem()
    {
        await TbContract.VerifyAsync<TrailNameText>(setup =>
            setup.Services(services => services.AddSingleton<TrailNames>()));
    }
}
