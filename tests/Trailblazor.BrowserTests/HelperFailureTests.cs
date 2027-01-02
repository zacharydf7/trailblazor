using System.Reflection;
using Microsoft.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// How the Playwright helpers fail when a name or a setting is wrong. They fail the same way in every browser.
public class HelperFailureTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // These say what shows now, such as whether a dialog is open, so they answer even when nothing is on the page.
    private static readonly string[] AnswerWithoutTheComponent =
    [
        "TbAiPromptLocator.IsOpenAsync", "TbDialogLocator.IsOpenAsync", "TbOverlayLocator.IsOpenAsync",
        "TbSpeechToTextLocator.IsAvailableAsync", "TbTourLocator.IsOpenAsync",
        "TbValidationSummaryLocator.MessagesAsync",
    ];

    // Otherwise a test that expects an empty answer would pass with a misspelled name.
    [Fact]
    public async Task Reads_ShouldThrow_WhenTheirComponentIsNotOnThePage()
    {
        var page = await OpenStaticAsync("chromium", "about:blank");
        page.SetDefaultTimeout(500);
        var reads = LocatorsFrom(page).SelectMany(locator => Members(locator.GetType()).Where(IsRead)
            .Select(read => (Name: $"{locator.GetType().Name}.{read.Name}", Locator: locator, Read: read))).ToList();

        var answered = await Task.WhenAll(reads.Select(async each =>
        {
            var read = (Task)each.Read.Invoke(each.Locator, Arguments(each.Read, page))!;
            return await Record.ExceptionAsync(() => read) is null ? each.Name : null;
        }));

        Assert.Empty(answered.OfType<string>().Except(AnswerWithoutTheComponent));
        Assert.Empty(AnswerWithoutTheComponent.Except(answered));
    }

    [Fact]
    public async Task Helpers_ShouldSayWhatIsWrong_WhenANameOrASettingIsWrong()
    {
        var files = (await OpenAsync("chromium", "/tree-grid")).Tb().Grid("Folders");
        var tabs = (await OpenAsync("chromium", "/fixtures/helper-reads")).Tb().Tabs("Group");
        var days = (await OpenAsync("chromium", "/examples/checkbox-group")).Tb().CheckboxGroup("Shuttle days");
        var boards = (await OpenAsync("chromium", "/examples/kanban")).Tb();
        var (plan, crews) = (boards.Kanban("Season plan"), boards.Kanban("Crew board"));

        await Task.WhenAll(
            FailsAsync<InvalidOperationException>(files.SelectAsync("Music"), "can't be selected; set its SelectionMode"),
            FailsAsync<InvalidOperationException>(files.UnselectAsync("Music"), "set its SelectionMode to Multiple"),
            FailsAsync<InvalidOperationException>(files.SelectAllAsync(), "no checkbox that selects every row"),
            FailsAsync<InvalidOperationException>(files.SortAsync("Size"), "make it Sortable"),
            FailsAsync<InvalidOperationException>(files.SortAsync("Sise"), "No column is titled \"Sise\""),
            FailsAsync<InvalidOperationException>(files.FilterAsync("Sise", "3"), "No column is titled \"Sise\""),
            FailsAsync<InvalidOperationException>(files.FilterAsync("Size", "3"), "make it Filterable"),
            FailsAsync<InvalidOperationException>(files.TotalAsync("Sise"), "No column is titled \"Sise\""),
            FailsAsync<InvalidOperationException>(files.ExpandAsync("Music"), "has no child rows to show"),
            FailsAsync<InvalidOperationException>(tabs.SelectAsync("Off"), "is disabled"),
            FailsAsync<TimeoutException>(tabs.SelectAsync("Of"), "The tabs are named: \"On\", \"Off\"."),
            FailsAsync<TimeoutException>(tabs.IsDisabledAsync("Of"), "The tabs are named: \"On\", \"Off\"."),
            FailsAsync<InvalidOperationException>(tabs.CloseAsync("On"), "can't be closed"),
            FailsAsync<InvalidOperationException>(tabs.AddAsync(), "no add button"),
            FailsAsync<TimeoutException>(days.CheckAsync("Sunny"), "\"Saturday\", \"Sunday\""),
            FailsAsync<TimeoutException>(plan.CardsAsync("Paste"), "The columns are named: \"Ideas\""),
            FailsAsync<InvalidOperationException>(plan.Column("Planned").IsMovableAsync("Wintr lantern walk"),
                "No item is named"),
            FailsAsync<TimeoutException>(crews.CardsAsync("Dune", "North crew"), "The columns are named: \"To do\""),
            FailsAsync<TimeoutException>(crews.CardsAsync("Done", "Nort crew"), "The lanes are named: \"North crew\""),
            FailsAsync<TimeoutException>(crews.IsFullAsync("Done", "Nort crew"), "The lanes are named: \"North crew\""));
    }

    // Playwright would wait for 30 seconds, and then not say why.
    private static async Task FailsAsync<TException>(Task helper, string says)
        where TException : Exception =>
        Assert.Contains(says, (await Assert.ThrowsAsync<TException>(
            () => helper.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken))).Message);

    // The helpers the page offers, and those they lead to, such as a tree's branch.
    private static IEnumerable<object> LocatorsFrom(IPage page)
    {
        var seen = new HashSet<Type>();
        var left = new Queue<object>([page.Tb()]);
        while (left.TryDequeue(out var from))
        {
            var found = Members(from.GetType()).Where(method => IsLocator(method.ReturnType))
                .Select(method => method.Invoke(from, Arguments(method, page))!)
                .Concat(from.GetType().GetProperties().Where(property => IsLocator(property.PropertyType))
                    .Select(property => property.GetValue(from)!));
            foreach (var locator in found.Where(locator => seen.Add(locator.GetType())))
            {
                left.Enqueue(locator);
                yield return locator;
            }
        }
    }

    private static IEnumerable<MethodInfo> Members(Type type) => type
        .GetMethods(BindingFlags.Public | BindingFlags.Instance)
        .Where(method => method.DeclaringType!.Assembly == typeof(TrailblazorPage).Assembly && !method.IsSpecialName);

    private static bool IsLocator(Type type) => type.Assembly == typeof(TrailblazorPage).Assembly
        && type.Name.EndsWith("Locator", StringComparison.Ordinal);

    private static bool IsRead(MethodInfo method) => method.ReturnType.IsGenericType
        && method.ReturnType.GetGenericTypeDefinition() == typeof(Task<>);

    private static object?[] Arguments(MethodInfo method, IPage page) => [.. method.GetParameters().Select(parameter =>
        parameter.ParameterType == typeof(string) ? "Missing"
        : parameter.ParameterType == typeof(string[]) ? new[] { "Missing" }
        : parameter.ParameterType == typeof(ILocator) ? page.Locator("#missing")
        : parameter.ParameterType == typeof(GridRowMatch) ? (GridRowMatch)"Missing"
        : parameter.ParameterType.IsArray ? Array.CreateInstance(parameter.ParameterType.GetElementType()!, 0)
        : parameter.ParameterType == typeof(int) ? 1
        : Nullable.GetUnderlyingType(parameter.ParameterType) is not null || !parameter.ParameterType.IsValueType
            ? null
            : Activator.CreateInstance(parameter.ParameterType))];
}
