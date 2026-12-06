using System.Diagnostics;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// A Playwright helper that finds a button, link or field by a name or label nothing has gives up after a short wait and
// lists the names or labels that are there, rather than waiting out the action's 30 seconds.
public class LookupFailureTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldFailWithinTheShortWaitAndListTheButtons_WhenNoneHasTheName(string browser)
    {
        var page = await OpenAsync(browser, "/button-busy");
        var waited = Stopwatch.StartNew();

        var error = await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().Button("Sav").ClickAsync());

        Assert.InRange(waited.Elapsed, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15));
        Assert.Equal("No button named \"Sav\" appeared within 5 seconds. The buttons are named: \"Save\", \"Publish\", "
            + "\"Refresh\", \"Delete\", \"Send code\".", error.Message);
        Assert.False(await page.Tb().Button("Save").IsBusyAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldPointToPopover_WhenTheNameIsAPopoversOwnPlainTrigger(string browser)
    {
        var page = await OpenAsync(browser, "/popover-disabled");

        var error = await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().Button("Account").IsBusyAsync());

        Assert.Equal("No button named \"Account\" appeared within 5 seconds. The buttons are named: \"Help\". The "
            + "popover trigger named \"Account\" isn't a TbButton; use Popover(\"Account\") to open it.",
            error.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Link_ShouldFailWithinTheShortWaitAndListTheLinks_WhenNoneHasTheName(string browser)
    {
        var page = await OpenAsync(browser, "/link");

        var error = await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().Link("Trail guide").ClickAsync());

        Assert.StartsWith("No link named \"Trail guide\" appeared within 5 seconds. The links are named: "
            + "\"Trail guides\", ", error.Message);
        Assert.Contains("\"Open dialogs\"", error.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TextField_ShouldFailWithinTheShortWaitAndListTheTextFields_WhenNoneHasTheLabel(string browser)
    {
        var page = await OpenAsync(browser, "/field-box");
        var waited = Stopwatch.StartNew();

        var error = await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().TextField("Nam").EnterAsync("Ada"));

        Assert.InRange(waited.Elapsed, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15));
        Assert.Equal("No text field labeled \"Nam\" appeared within 5 seconds. The text fields are labeled: \"Name\", "
            + "\"Notes\", \"Price\", \"Locked\", \"Off\", \"Fenced\", \"Held\".", error.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Fields_ShouldFailWithinTheShortWaitAndListTheirKind_WhenAReadOrAGroupHasNoMatch(string browser)
    {
        var page = await OpenAsync(browser, "/every-field");

        var read = await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().CheckboxGroup("Days").CheckedAsync());
        var group = await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().ToggleGroup("View").ChooseAsync("Map"));

        // A required group's asterisk isn't part of its label.
        Assert.Equal("No checkbox group labeled \"Days\" appeared within 5 seconds. The checkbox groups are labeled: "
            + "\"Checkbox group\".", read.Message);
        Assert.Equal("No toggle group named \"View\" appeared within 5 seconds. The toggle groups are named: "
            + "\"Toggle group\", \"Repeat on\".", group.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TextField_ShouldListTheRowEditsTextFields_WhenAMisspelledLabelIsLookedUpInAGridRow(string browser)
    {
        var page = await OpenAsync(browser, "/grid-driver");
        var edit = await page.Tb().Grid("Hut rows").EditRowAsync("Moss hut");

        var error = await Assert.ThrowsAsync<TimeoutException>(() => edit.Tb().TextField("Nmae").EnterAsync("Moss"));

        // AllAsync leaves out a grid's editing fields, but the helper lists the fields it can find.
        Assert.Equal("No text field labeled \"Nmae\" appeared within 5 seconds. The text fields are labeled: "
            + "\"Name\".", error.Message);
    }
}
