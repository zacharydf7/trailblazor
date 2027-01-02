using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Primitives;

namespace Trailblazor.Tests.Primitives;

public class MarkupOrderTests : BunitContext
{
    private readonly MarkupOrder<string> _order = new(_ => default);
    private readonly List<string> _items = [];

    public MarkupOrderTests()
    {
        JSInterop.Mode = JSRuntimeMode.Strict;
        this.AddTrailblazor();
    }

    private JsModuleLoader Modules => Services.GetRequiredService<JsModuleLoader>();

    private sealed class Item : ComponentBase
    {
        [Parameter]
        public Action Register { get; set; } = default!;

        protected override void OnInitialized() => Register();
    }

    private void RenderItems(params string[] names) => Render(builder =>
    {
        foreach (var name in names)
        {
            Action register = () => _order.Add(_items, name);
            builder.OpenComponent<Item>(0);
            builder.AddComponentParameter(1, nameof(Item.Register), register);
            builder.CloseComponent();
        }

        builder.AddContent(2, _order.End(_items));
    });

    [Fact]
    public void Add_ShouldNotKnowTheOrder_WhenAnItemComesAfterTheMarkupsEnd()
    {
        RenderItems("Pine", "Cedar");
        Assert.False(_order.Unknown);

        _order.Add(_items, "Oak");

        Assert.True(_order.Unknown);
    }

    // Components nested to different depths bring their items in an order of their own.
    [Fact]
    public void Add_ShouldNotKnowTheOrder_WhenTheMarkupHoldsNoItemItself()
    {
        RenderItems();

        _order.Add(_items, "Pine");
        Assert.False(_order.Unknown);
        _order.Add(_items, "Cedar");

        Assert.True(_order.Unknown);
    }

    [Fact]
    public void Add_ShouldKnowTheOrder_WhenTheFirstItemsComeAfterAllOthersWent()
    {
        RenderItems("Pine");
        _items.Clear();

        RenderItems("Cedar", "Oak");

        Assert.False(_order.Unknown);
    }

    [Fact]
    public async Task AskAsync_ShouldAskAgain_WhenAnItemComesWhileThePageAnswers()
    {
        var answers = JSInterop.SetupModule("./_content/Trailblazor/markup-order.js");
        var first = answers.Setup<int[]>("orderOf", call => ((Array)call.Arguments[0]!).Length == 2);
        answers.Setup<int[]>("orderOf", call => ((Array)call.Arguments[0]!).Length == 3).SetResult([2, 1, 0]);
        RenderItems("Pine");
        _order.Add(_items, "Cedar");

        var asking = _order.AskAsync(Modules, _items);
        Assert.Null(await _order.AskAsync(Modules, _items));
        Assert.True(_order.Unknown);
        _order.Add(_items, "Oak");
        first.SetResult([0, 1]);

        Assert.Equal(["Oak", "Cedar", "Pine"], await asking);
        Assert.False(_order.Unknown);
    }
}
