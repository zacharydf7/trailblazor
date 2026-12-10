# Trailblazor.Testing

bUnit setup and a driver for each component, for testing apps built with
[Trailblazor](https://www.nuget.org/packages/Trailblazor). `this.AddTrailblazor()` registers fakes for the dialog,
announcer, browser and theme services and sets up the components' scripts, and `Tb()` finds fields by their labels
and drives them the way a user does. For browser tests, use Trailblazor.Testing.Playwright.

## Set up

Add it to the test project, at the same version as Trailblazor:

```shell
dotnet add package Trailblazor.Testing --prerelease
```

```csharp
using Bunit;
using Trailblazor.Testing;

public class OrderPageTests : BunitContext
{
    public OrderPageTests() => this.AddTrailblazor();

    [Fact]
    public async Task Size_ShouldShowTheChoice_WhenChosen()
    {
        var page = Render<OrderPage>();

        await page.Tb().Select("Size").ChooseAsync("Medium");

        Assert.Equal("Medium", page.Tb().Select("Size").Text);
    }
}
```

The testing guide is at [trailblazor.dev/guides/testing](https://trailblazor.dev/guides/testing). MIT license.
