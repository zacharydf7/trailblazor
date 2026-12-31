using System.ComponentModel.DataAnnotations;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// An app's own data annotation can ask one of the app's services about a value, in a grid as in a form.
public class AnnotationServicesTests : BunitContext
{
    private readonly Hut _hut = new();

    public AnnotationServicesTests()
    {
        Services.AddSingleton(new TakenNames("Lake hut"));
        this.AddTrailblazor();
    }

    [Fact]
    public async Task TbPropertyGrid_ShouldRefuseAValue_WhenItsAnnotationAsksAService()
    {
        var name = Render<TbPropertyGrid<Hut>>(parameters => parameters.Add(grid => grid.Model, _hut)
            .Add(grid => grid.Label, "Hut")).Tb().PropertyGrid("Hut").TextField("Name");

        await name.EnterAsync("Lake hut");

        Assert.Equal(("Ridge hut", "Lake hut is taken."), (_hut.Name, name.Error));
    }

    [Fact]
    public async Task TbDataGrid_ShouldRefuseAValue_WhenItsAnnotationAsksAService()
    {
        var cut = Render<TbDataGrid<Hut>>(parameters => parameters.Add(grid => grid.Items, [_hut])
            .Add(grid => grid.AriaLabel, "Huts").Add(grid => grid.EditMode, GridEditMode.Cell)
            .AddChildContent<TbColumn<Hut, string>>(column => column.Add(c => c.Field, hut => hut.Name)
                .Add(c => c.Editable, true)));

        await cut.Tb().Grid("Huts").EditCellAsync("Ridge hut", "Name",
            cell => cell.TextField("Name").EnterAsync("Lake hut"));

        Assert.Equal("Ridge hut", _hut.Name);
        Assert.Contains("Lake hut is taken.", cut.Find("[data-part=editor]").TextContent);
    }

    public sealed class Hut
    {
        [NotTaken]
        public string Name { get; set; } = "Ridge hut";
    }

    private sealed record TakenNames(string Name);

    private sealed class NotTakenAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
            Equals(validationContext.GetService<TakenNames>()?.Name, value)
                ? new ValidationResult($"{value} is taken.") : ValidationResult.Success;
    }
}
