using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests;

public class ToneTests : BunitContext
{
    public ToneTests() => this.AddTrailblazor();

    private static RenderFragment Words(string words) => builder => builder.AddContent(0, words);

    [Theory]
    [InlineData(Tone.Success)]
    [InlineData(Tone.Danger)]
    public void Tone_ShouldReadAComponentsTone_WhenItHasOne(Tone tone)
    {
        var chip = Render<TbChip>(chip => chip.Add(each => each.Tone, tone).Add(each => each.ChildContent, Words("Open")));
        var button = Render<TbButton>(button => button.Add(each => each.Tone, tone)
            .Add(each => each.ChildContent, Words("Save")));
        var alert = Render<TbAlert>(alert => alert.Add(each => each.Tone, tone)
            .Add(each => each.ChildContent, Words("Bridge out")));
        var banner = Render<TbBanner>(banner => banner.Add(each => each.Tone, tone).Add(each => each.Title, "Closed")
            .Add(each => each.ChildContent, Words("Tonight")));
        var badge = Render<TbBadge>(badge => badge.Add(each => each.Tone, tone).Add(each => each.Count, 3));

        Assert.Equal(tone, chip.Tb().Chip("Open").Tone);
        Assert.Equal(tone, button.Tb().Button("Save").Tone);
        Assert.Equal(tone, alert.Tb().Alert("Bridge out").Tone);
        Assert.Equal(tone, banner.Tb().Banner("Closed").Tone);
        Assert.Equal(tone, badge.Tb().Badge().Tone);
    }

    [Fact]
    public void Tone_ShouldBeNull_WhenTheBadgeDoesNotShow() =>
        Assert.Null(Render<TbBadge>(badge => badge.Add(each => each.Count, 0)).Tb().Badge().Tone);

    [Fact]
    public async Task ToneAsync_ShouldReadAToastsTone_WhenItShows()
    {
        var cut = Render<TbRoot>();
        var toasts = Services.GetRequiredService<IToastService>();

        await cut.InvokeAsync(() => toasts.Show("Trail deleted", Tone.Danger));

        Assert.Equal(Tone.Danger, await cut.Tb().Toasts.ToneAsync("Trail deleted"));
    }

    [Theory]
    [InlineData(true, null, true)]
    [InlineData(true, Tone.Danger, false)]
    [InlineData(false, Tone.Info, false)]
    [InlineData(false, null, false)]
    public void Text_ShouldFindPlainTextAndReadItsColor_WhenItIsNeverCut(bool muted, Tone? tone, bool isMuted)
    {
        var text = Render<TbText>(text => text.Add(each => each.Muted, muted).Add(each => each.Tone, tone)
            .Add(each => each.ChildContent, Words("Updated\n  today"))).Tb().Text("Updated today");

        Assert.Equal((isMuted, tone, false), (text.IsMuted, text.Tone, text.IsCut));
        Assert.Equal(("Updated today", "Updated today"), (text.FullText, text.ShownText));
    }

    [Fact]
    public void IsCut_ShouldThrow_WhenOnlyABrowserCanTell()
    {
        var text = Render<TbText>(text => text.Add(each => each.Text, "Pine Hollow").Add(each => each.MaxLines, 1))
            .Tb().Text("Pine Hollow");

        var error = Assert.Throws<InvalidOperationException>(() => text.IsCut);

        Assert.Contains("Give it ShowFullText", error.Message);
    }
}
