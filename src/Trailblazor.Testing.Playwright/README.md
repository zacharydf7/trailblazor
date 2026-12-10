# Trailblazor.Testing.Playwright

Playwright helpers for testing apps built with [Trailblazor](https://www.nuget.org/packages/Trailblazor) in a real
browser. `page.Tb()` finds components by role and label and drives them the way a user does, and after each step
waits until the app has finished the work that step started. For bUnit tests, use Trailblazor.Testing; to move the
timers of an app running in its own process, add Trailblazor.Testing.Server to the app.

## Set up

Add it to the test project, at the same version as Trailblazor:

```shell
dotnet add package Trailblazor.Testing.Playwright --prerelease
```

```csharp
using Trailblazor.Testing.Playwright;

await page.GotoAsync("/order");
await page.Tb().InteractiveAsync();
await page.Tb().Select("Size").ChooseAsync("Medium");
await page.Tb().Dialog("Confirm order").ChooseAsync("Place order");
```

The testing guide is at [trailblazor.dev/guides/testing](https://trailblazor.dev/guides/testing). MIT license.
