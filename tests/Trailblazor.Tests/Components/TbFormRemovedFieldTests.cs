using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor.Tests.Components;

// A component inside the form that adds, removes or replaces a field, which doesn't render the form.
public class TbFormRemovedFieldTests : BunitContext
{
    // What IsValidChanged reported; a form's IsValid starts out false.
    private readonly List<bool> _valid = [];
    private readonly List<FieldValidationStatus> _statuses = [];
    private IReadOnlyList<string> _errors = [];

    public TbFormRemovedFieldTests() => this.AddTrailblazor();

    [Fact]
    public async Task Remove_ShouldMakeTheFormValid_WhenANestedComponentRemovesAnInvalidField()
    {
        var (form, section) = RenderForm(key: 1);
        await form.InvokeAsync(form.Instance.ValidateAsync);
        Assert.Single(_errors);

        await section.InvokeAsync(() => section.Instance.Show(null));

        Assert.Equal([true], _valid);
        Assert.Empty(_errors);
        Assert.Equal([FieldValidationStatus.Invalid, FieldValidationStatus.None], _statuses);
    }

    [Fact]
    public async Task Add_ShouldMakeTheFormInvalid_WhenANestedComponentAddsAnEmptyRequiredField()
    {
        var (_, section) = RenderForm(key: null);

        await section.InvokeAsync(() => section.Instance.Show(1));

        Assert.Equal([true, false], _valid);
        Assert.Empty(_errors);
    }

    [Fact]
    public async Task Replace_ShouldReportNoStatusOnce_WhenANewFieldTakesAnInvalidOnesPlace()
    {
        var (form, section) = RenderForm(key: 1);
        await form.InvokeAsync(form.Instance.ValidateAsync);

        await section.InvokeAsync(() => section.Instance.Show(2));

        Assert.Empty(_valid);
        Assert.Empty(_errors);
        Assert.Equal([FieldValidationStatus.Invalid, FieldValidationStatus.None], _statuses);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(null, false)]
    public async Task Change_ShouldCheckTheModelAgain_WhenOnlyRenderedFieldsCountAndANestedOneComesOrGoes(int? key,
        bool validAfter)
    {
        var trail = new Trail();
        var form = Render<TbForm>(parameters => parameters.Add(form => form.Model, trail)
            .Add(form => form.DataAnnotations, true).Add(form => form.ValidateRenderedFieldsOnly, true)
            .AddChildContent<Section>(section => section.Add(found => found.Key, key).Add(found => found.Model, trail)));
        Assert.Equal(!validAfter, form.Instance.IsValid);
        var section = form.FindComponent<Section>();

        await section.InvokeAsync(() => section.Instance.Show(key is null ? 1 : null));

        Assert.Equal(validAfter, form.Instance.IsValid);
    }

    private (IRenderedComponent<TbForm> Form, IRenderedComponent<Section> Section) RenderForm(int? key)
    {
        var form = Render<TbForm>(parameters => parameters
            .Add(form => form.IsValidChanged, (bool valid) => _valid.Add(valid))
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
            .AddChildContent<Section>(section => section.Add(found => found.Key, key)
                .Add(found => found.OnStatus, (FieldValidationStatus status) => _statuses.Add(status))));
        return (form, form.FindComponent<Section>());
    }

    private sealed class Trail
    {
        [EmailAddress]
        public string Contact { get; set; } = "nobody";
    }

    // Holds a field, unless its key is null: the model's, or with no model, a required one. A new key makes a new field.
    private sealed class Section : ComponentBase
    {
        private int? _key;

        [Parameter]
        public int? Key { get; set; }

        [Parameter]
        public Trail? Model { get; set; }

        [Parameter]
        public EventCallback<FieldValidationStatus> OnStatus { get; set; }

        public void Show(int? key)
        {
            _key = key;
            StateHasChanged();
        }

        protected override void OnInitialized() => _key = Key;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (_key is null)
            {
                return;
            }

            builder.OpenComponent<TbTextField<string>>(0);
            builder.SetKey(_key);
            builder.AddComponentParameter(1, nameof(TbTextField<>.Label), "Name");
            builder.AddComponentParameter(2, nameof(TbTextField<>.Required), Model is null);
            builder.AddComponentParameter(3, nameof(TbTextField<>.ValidationStatusChanged), OnStatus);
            if (Model is not null)
            {
                builder.AddComponentParameter(4, nameof(TbTextField<>.Value), Model.Contact);
                builder.AddComponentParameter(5, nameof(TbTextField<>.ValueExpression),
                    (Expression<Func<string>>)(() => Model.Contact));
            }

            builder.CloseComponent();
        }
    }
}
