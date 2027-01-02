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

    // Runs as the renderer runs its work: what is queued waits for the work before it to finish.
    private Task OnRendererAsync(Func<Task> work) => Renderer.Dispatcher.InvokeAsync(work);

    // On Blazor Server the next render can come before OnAfterRender, which waits for the browser.
    [Fact]
    public Task Add_ShouldNotKnowTheOrder_WhenAnItemComesAfterTheFirstItemsRenderButBeforeItsAfterRender() =>
        OnRendererAsync(async () =>
        {
            _order.Add(_items, "Pine");
            _order.Add(_items, "Cedar");
            Assert.False(_order.Unknown);

            await Task.Yield();
            _order.Add(_items, "Oak");

            Assert.True(_order.Unknown);
        });

    [Fact]
    public Task Add_ShouldKnowTheOrder_WhenTheFirstItemsComeAfterAllOthersWent() => OnRendererAsync(async () =>
    {
        _order.Add(_items, "Pine");
        await Task.Yield();
        _items.Clear();

        _order.Add(_items, "Cedar");
        _order.Add(_items, "Oak");

        Assert.False(_order.Unknown);
    });

    [Fact]
    public Task AskAsync_ShouldAskAgain_WhenAnItemComesWhileThePageAnswers() => OnRendererAsync(async () =>
    {
        var answers = JSInterop.SetupModule("./_content/Trailblazor/markup-order.js");
        var first = answers.Setup<int[]>("orderOf", call => ((Array)call.Arguments[0]!).Length == 2);
        answers.Setup<int[]>("orderOf", call => ((Array)call.Arguments[0]!).Length == 3).SetResult([2, 1, 0]);
        _order.Add(_items, "Pine");
        await Task.Yield();
        _order.Add(_items, "Cedar");

        var asking = _order.AskAsync(Modules, _items);
        Assert.Null(await _order.AskAsync(Modules, _items));
        Assert.True(_order.Unknown);
        _order.Add(_items, "Oak");
        first.SetResult([0, 1]);

        Assert.Equal(["Oak", "Cedar", "Pine"], await asking);
        Assert.False(_order.Unknown);
    });
}
