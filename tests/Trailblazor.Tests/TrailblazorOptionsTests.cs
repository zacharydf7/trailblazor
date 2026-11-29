using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Trailblazor.Tests;

public class TrailblazorOptionsTests : BunitContext
{
    private readonly FakeTimeProvider _time = new();

    public TrailblazorOptionsTests()
    {
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor(options => options.UseTestDefaults());
    }

    [Fact]
    public void UseTestDefaults_ShouldShowTooltipsAtOnceKeepToastsAndStopCarousels_WhenCalled()
    {
        var tooltip = Render<TbTooltip>(parameters => parameters.Add(tooltip => tooltip.Text, "Delete"));
        var host = Render<ToastHost>();
        var toast = Services.GetRequiredService<IToastService>().Show("Saved");
        host.WaitForElement("[data-part=toast]");

        _time.Advance(TimeSpan.FromMinutes(10));

        var bubble = tooltip.Find("[role=tooltip]");
        Assert.Equal(("0", "0"), (bubble.GetAttribute("data-show-delay"), bubble.GetAttribute("data-hide-delay")));
        Assert.True(toast.IsOpen);
        Assert.False(Services.GetRequiredService<IOptions<TrailblazorOptions>>().Value.Carousels.AutoPlay);
    }
}
