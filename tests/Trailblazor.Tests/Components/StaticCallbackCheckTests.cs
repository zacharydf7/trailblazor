using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class StaticCallbackCheckTests : BunitContext
{
    private readonly FakeLogCollector _logs = new();
    private bool _warns = true;

    public StaticCallbackCheckTests()
    {
        Services.AddSingleton<ILogger<StaticCallbackCheck>>(new FakeLogger<StaticCallbackCheck>(_logs));
        this.AddTrailblazor(options => options.WarnAboutStaticCallbacks = _warns);
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
    }

    private IEnumerable<string> Warnings => _logs.GetSnapshot().Select(log => log.Message);

    [Fact]
    public void Render_ShouldWarnOnceForEachHandler_WhenAPageRendersStatically()
    {
        for (var time = 0; time < 2; time++)
        {
            RenderPage((builder, page) =>
            {
                foreach (var name in new[] { "Edit", "Copy" })
                {
                    builder.OpenComponent<TbIconButton>(0);
                    builder.AddAttribute(1, nameof(TbIconButton.AriaLabel), name);
                    builder.AddAttribute(2, nameof(TbIconButton.OnClick),
                        EventCallback.Factory.Create<MouseEventArgs>(page, page.Save));
                    builder.CloseComponent();
                }

                builder.OpenComponent<TbTextField<string>>(3);
                builder.AddAttribute(4, nameof(TbTextField<string>.ValueChanged),
                    EventCallback.Factory.Create<string>(page, _ => { }));
                builder.CloseComponent();
            });
        }

        Assert.Equal([Warning("OnClick", "TbIconButton"), Warning("ValueChanged", "TbTextField")], Warnings);
    }

    [Fact]
    public void Render_ShouldNotWarn_WhenTheCallbackCanRunOrIsntThePages()
    {
        var value = "Pine";
        RenderPage((builder, page) =>
        {
            builder.OpenComponent<TbForm>(0);
            builder.AddAttribute(1, nameof(TbForm.OnValidSubmit), EventCallback.Factory.Create<EditContext>(page,
                page.Save));
            builder.AddAttribute(2, nameof(TbForm.ErrorsChanged),
                EventCallback.Factory.Create<IReadOnlyList<string>>(page, _ => { }));
            builder.AddAttribute(3, nameof(TbForm.IsSubmittingChanged),
                EventCallback.Factory.Create<bool>(page, _ => { }));
            builder.AddAttribute(4, nameof(TbForm.ChildContent), (RenderFragment)(content =>
            {
                content.OpenComponent<TbTextField<string>>(0);
                content.AddAttribute(1, nameof(TbTextField<string>.ValueChanged),
                    EventCallback.Factory.Create<string>(page, _ => { }));
                content.AddAttribute(2, nameof(TbTextField<string>.ValueExpression),
                    (Expression<Func<string>>)(() => value));
                content.CloseComponent();
            }));
            builder.CloseComponent();
            // Their own parts have callbacks of the pickers'.
            builder.OpenComponent<TbDatePicker<DateOnly>>(5);
            builder.CloseComponent();
            builder.OpenComponent<HikeDatePicker>(6);
            builder.CloseComponent();
            builder.OpenComponent<TbButton>(7);
            builder.AddAttribute(8, nameof(TbButton.OnClick), EventCallback.Factory.Create<MouseEventArgs>(page,
                (Action)null!));
            builder.CloseComponent();
        });

        Assert.Empty(Warnings);
    }

    [Fact]
    public void Render_ShouldWarnAboutARowAction_WhenItsGridRendersStatically()
    {
        RenderPage((builder, page) =>
        {
            builder.OpenComponent<TbDataGrid<string>>(0);
            builder.AddAttribute(1, nameof(TbDataGrid<string>.AriaLabel), "Trails");
            builder.AddAttribute(2, nameof(TbDataGrid<string>.Items), new[] { "Pine" }.AsQueryable());
            builder.AddAttribute(3, nameof(TbDataGrid<string>.ChildContent), (RenderFragment)(columns =>
            {
                columns.OpenComponent<TbActionColumn<string>>(0);
                columns.AddAttribute(1, nameof(TbActionColumn<string>.Title), "Actions");
                columns.AddAttribute(2, nameof(TbActionColumn<string>.ChildContent), (RenderFragment)(actions =>
                {
                    actions.OpenComponent<TbRowAction<string>>(0);
                    actions.AddAttribute(1, nameof(TbRowAction<string>.Label), "Edit");
                    actions.AddAttribute(2, nameof(TbRowAction<string>.OnClick),
                        EventCallback.Factory.Create<string>(page, page.Save));
                    actions.CloseComponent();
                }));
                columns.CloseComponent();
            }));
            builder.CloseComponent();
        });

        Assert.Equal([Warning("OnClick", "TbRowAction")], Warnings);
    }

    [Fact]
    public void Render_ShouldWarnAboutComponentsWithoutAttributes_WhenThePageRendersStatically()
    {
        RenderPage(AddComponentsWithoutAttributes);

        Assert.Equal([Warning("HiddenChanged", "TbLineSeries"), Warning("MatchesChanged", "TbMediaQuery"),
            Warning("ViewChanged", "TbXAxis"), Warning("WindowStateChanged", "TbDialogHeader")], Warnings.Order());
    }

    // Each of these makes the check itself, since it isn't built on TbComponentBase.
    private static void AddComponentsWithoutAttributes(RenderTreeBuilder builder, TrailPage page)
    {
        builder.OpenComponent<TbChart<int>>(0);
        builder.AddAttribute(1, nameof(TbChart<int>.Title), "Water level");
        builder.AddAttribute(2, nameof(TbChart<int>.Items), new[] { 1, 2 });
        builder.AddAttribute(3, nameof(TbChart<int>.X), (Func<int, object>)(day => day));
        builder.AddAttribute(4, nameof(TbChart<int>.ChildContent), (RenderFragment)(parts =>
        {
            parts.OpenComponent<TbXAxis>(0);
            parts.AddAttribute(1, nameof(TbXAxis.ViewChanged),
                EventCallback.Factory.Create<ChartView?>(page, page.Save));
            parts.CloseComponent();
            parts.OpenComponent<TbLineSeries<int>>(2);
            parts.AddAttribute(3, nameof(TbLineSeries<int>.Name), "Level");
            parts.AddAttribute(4, nameof(TbLineSeries<int>.Value), (Func<int, object?>)(day => day));
            parts.AddAttribute(5, nameof(TbLineSeries<int>.HiddenChanged),
                EventCallback.Factory.Create<bool>(page, page.Save));
            parts.CloseComponent();
        }));
        builder.CloseComponent();
        builder.OpenComponent<TbMediaQuery>(5);
        builder.AddAttribute(6, nameof(TbMediaQuery.Below), Breakpoint.Md);
        builder.AddAttribute(7, nameof(TbMediaQuery.MatchesChanged),
            EventCallback.Factory.Create<bool>(page, page.Save));
        builder.CloseComponent();
        builder.OpenComponent<TbDialog>(8);
        builder.AddAttribute(9, nameof(TbDialog.Title), "Trail map");
        builder.AddAttribute(10, "id", "trail-map");
        builder.AddAttribute(11, nameof(TbDialog.ChildContent), (RenderFragment)(content =>
        {
            content.OpenComponent<TbDialogHeader>(0);
            content.AddAttribute(1, nameof(TbDialogHeader.WindowStateChanged),
                EventCallback.Factory.Create<DialogWindowState>(page, page.Save));
            content.CloseComponent();
        }));
        builder.CloseComponent();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldNotWarn_WhenThePageIsOrWillBeInteractive(bool prerenders)
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: !prerenders));

        RenderPage((builder, page) =>
        {
            AddButton(builder, page);
            AddComponentsWithoutAttributes(builder, page);
        }, prerenders ? RenderMode.InteractiveServer : null);

        Assert.Empty(Warnings);
    }

    [Fact]
    public void Render_ShouldNotWarn_WhenTheOptionIsOff()
    {
        _warns = false;

        RenderPage(AddButton);

        Assert.Empty(Warnings);
    }

    private static void AddButton(RenderTreeBuilder builder, TrailPage page)
    {
        builder.OpenComponent<TbButton>(0);
        builder.AddAttribute(1, nameof(TbButton.OnClick),
            EventCallback.Factory.Create<MouseEventArgs>(page, page.Save));
        builder.CloseComponent();
    }

    private void RenderPage(Action<RenderTreeBuilder, TrailPage> content, IComponentRenderMode? mode = null) =>
        Render(builder =>
        {
            builder.OpenComponent<TrailPage>(0);
            builder.AddAttribute(1, nameof(TrailPage.Content), content);
            if (mode is not null)
            {
                builder.AddComponentRenderMode(mode);
            }

            builder.CloseComponent();
        });

    private static string Warning(string callback, string component) => $"TrailPage sets {callback} on {component}, "
        + "but renders it statically, so the callback never runs. Give the page or the whole app an interactive "
        + "render mode.";

    // An app's own field, built on one of Trailblazor's.
    private sealed class HikeDatePicker : TbDatePicker<DateOnly>;

    private sealed class TrailPage : ComponentBase
    {
        [Parameter] public Action<RenderTreeBuilder, TrailPage>? Content { get; set; }

        public void Save()
        {
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => Content!(builder, this);
    }
}
