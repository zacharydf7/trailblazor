using System.Text.RegularExpressions;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests.Contract;

// Free text runs the way its first letter does in every box people type it in, through the tb-free-text class.
public partial class FreeTextContractTests
{
    // The components whose input takes no free text: a date, a number, a code or a choice.
    private static readonly string[] Others =
    [
        "TbCalendarBase.razor", "TbCheckbox.razor", "TbCheckboxItem.razor", "TbCodeField.razor",
        "TbColorPicker.razor", "TbDataGrid.razor", "TbDatePicker.razor", "TbDateRangePicker.razor",
        "TbDateTimePicker.razor", "TbDurationField.razor", "TbKanban.razor", "TbMultiSlider.razor",
        "TbNumberField.razor", "TbRadio.razor", "TbRangeSlider.razor", "TbRating.razor", "TbSlider.razor",
        "TbTimePicker.razor",
    ];

    [Fact]
    public void Inputs_ShouldHaveTheFreeTextClass_WhenPeopleTypeFreeTextInThem()
    {
        var built = $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}";
        var without = Directory.EnumerateFiles(Path.Combine(Repository.Root, "src", "Trailblazor"), "*.*",
                SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".razor"
                && !file.Contains(built, StringComparison.Ordinal))
            .Where(file => File.ReadAllText(file) is var text && InputElements().IsMatch(text)
                && !text.Contains("tb-free-text", StringComparison.Ordinal))
            .Select(file => Path.GetFileName(file));

        Assert.Equal(Others, without.Order(StringComparer.Ordinal));
    }

    [GeneratedRegex("""<(input|textarea)\s|OpenElement\(\d+, "(input|textarea)"\)""")]
    private static partial Regex InputElements();
}
