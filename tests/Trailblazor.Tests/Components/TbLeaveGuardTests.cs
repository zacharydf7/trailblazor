using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbLeaveGuardTests : BunitContext
{
    public TbLeaveGuardTests() => this.AddTrailblazor();

    private FakeDialogService Dialogs => Services.GetRequiredService<FakeDialogService>();

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Theory]
    [InlineData(false, "http://localhost/")]
    [InlineData(true, "http://localhost/trails")]
    public void Navigate_ShouldAskAndGoOnlyWhenTheUserLeaves_WhenTheGuardIsOn(bool leave, string expected)
    {
        Dialogs.Answer = _ => leave;
        Render<TbLeaveGuard>(parameters => parameters.Add(guard => guard.When, true));

        Navigation.NavigateTo("/trails");

        Assert.Equal(expected, Navigation.Uri);
        var asked = Assert.Single(Dialogs.Opened);
        Assert.Equal(("Leave this page?", "Changes you made won't be saved."), (asked.Title, asked.Message));
    }

    [Fact]
    public void Navigate_ShouldGoWithoutAsking_WhenTheGuardIsOff()
    {
        Render<TbLeaveGuard>(parameters => parameters.Add(guard => guard.When, false));

        Navigation.NavigateTo("/trails");

        Assert.Equal("http://localhost/trails", Navigation.Uri);
        Assert.Empty(Dialogs.Opened);
    }

    [Fact]
    public void Labels_ShouldWordTheDialog_WhenGiven()
    {
        Dialogs.Answer = _ => false;
        Render<TbLeaveGuard>(parameters => parameters.Add(guard => guard.When, true).Add(guard => guard.Labels, new()
        {
            Title = "Discard the trail?", Message = "The route is unsaved.", Leave = "Discard", Stay = "Keep editing",
        }));

        Navigation.NavigateTo("/trails");

        var asked = Dialogs.Opened[0];
        Assert.Equal(("Discard the trail?", "The route is unsaved.", "Discard", "Keep editing"),
            (asked.Title, asked.Message, asked.Parameters["ConfirmText"], asked.Parameters["CancelText"]));
    }

    [Fact]
    public void Navigate_ShouldAskOnce_WhenAnotherNavigationStartsWhileTheDialogIsOpen()
    {
        Render<TbLeaveGuard>(parameters => parameters.Add(guard => guard.When, true)
            .Add(guard => guard.TelemetryName, "trail-leave"));

        Navigation.NavigateTo("/trails");
        Navigation.NavigateTo("/maps");

        var asked = Assert.Single(Dialogs.Opened);
        Assert.Equal("trail-leave", asked.Options.TelemetryName);
    }

    [Fact]
    public async Task Form_ShouldAskOnlyWhileDirty_WhenConfirmLeaveIsSet()
    {
        Dialogs.Answer = _ => false;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ConfirmLeave, true)
            .Add(form => form.TelemetryName, "trail-route")
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Trail");
                builder.AddAttribute(2, nameof(TbTextField<string>.Value), "Ridge loop");
                builder.CloseComponent();
            })));

        Navigation.NavigateTo("/clean");
        cut.Find("input").Change("Creek path");
        Navigation.NavigateTo("/dirty");
        var asked = Dialogs.Opened.Count;
        await cut.InvokeAsync(cut.Instance.MarkAsSavedAsync);
        Navigation.NavigateTo("/saved");

        Assert.Equal((1, "http://localhost/saved"), (asked, Navigation.Uri));
        Assert.Equal("trail-route", Dialogs.Opened[0].Options.TelemetryName);
    }
}
