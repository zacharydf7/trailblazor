using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Internal.Events;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbTextFieldTests : BunitContext
{
    public TbTextFieldTests()
    {
        this.AddTrailblazor();
    }

    [Theory]
    [InlineData(TextAlign.Start, "tb-field--text-align-start")]
    [InlineData(TextAlign.Center, "tb-field--text-align-center")]
    [InlineData(TextAlign.End, "tb-field--text-align-end")]
    public void TextAlign_ShouldMarkTheFieldWithItsAlignment_WhenSet(TextAlign align, string modifier)
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Amount")
            .Add(field => field.TextAlign, align));

        Assert.Contains(modifier, cut.Find(".tb-field").ClassList);
    }

    [Fact]
    public void TextAlign_ShouldLeaveTheFieldsOwnAlignment_WhenNotSet()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Amount"));

        Assert.DoesNotContain(cut.Find(".tb-field").ClassList, name => name.StartsWith("tb-field--text-align"));
    }

    [Fact]
    public void Render_ShouldPutTheInputsOwnAttributesOnTheInput_WhenTheyAreWrittenOnTheField()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Email")
            .AddUnmatched("autocomplete", "email").AddUnmatched("MinLength", "4").AddUnmatched("data-testid", "email")
            .AddUnmatched("inputmode", "email")
            .Add(field => field.InputAttributes, new Dictionary<string, object> { ["minlength"] = "6" }));

        var input = cut.Find("input");
        var root = cut.Find("[data-testid=email]");
        // InputAttributes win over the same attribute written on the field, whatever its case.
        Assert.Equal(("email", "6", "email"),
            (input.GetAttribute("autocomplete"), input.GetAttribute("minlength"), input.GetAttribute("inputmode")));
        Assert.False(root.HasAttribute("autocomplete") || root.HasAttribute("minlength"));
        Assert.Equal("tb-field", root.ClassList[0]);
    }

    [Fact]
    public void Render_ShouldTakeTheInputModeWrittenOnTheField_WhenItsMaskTakesDigits()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Code")
            .Add(field => field.Mask, "000").AddUnmatched("inputmode", "tel"));

        Assert.Equal("tel", cut.Find("input").GetAttribute("inputmode"));
    }

    [Fact]
    public void Render_ShouldLeaveDataReadyToTheMaskScript_WhenTheFieldHasAMask()
    {
        var masked = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Code")
            .Add(field => field.Mask, "000"));
        var plain = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Name"));

        Assert.Equal([false, true],
            [masked.Find("input").HasAttribute("data-ready"), plain.Find("input").HasAttribute("data-ready")]);
    }

    [Fact]
    public void Render_ShouldKeepTheInputsOwnAttributesOffTheRoot_WhenTheFieldHasAnId()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Email")
            .AddUnmatched("id", "email").AddUnmatched("spellcheck", "false"));

        Assert.Equal("false", cut.Find("input#email").GetAttribute("spellcheck"));
        Assert.Empty(cut.FindAll("[spellcheck]:not(input)"));
    }

    [Fact]
    public async Task Enter_ShouldRaiseOnEnterOnceTheValueIsCommitted_WhenTheBrowserSendsIt()
    {
        string? name = null;
        var heard = new List<string?>();
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Name")
            .Add(field => field.ValueChanged, (string value) => name = value)
            .Add(field => field.OnEnter, () => heard.Add(name)));

        // The browser sends the change Enter commits, then its own event once the key is released.
        cut.Find("input").Change("Ada");
        await cut.Find("input").TriggerEventAsync("ontbenter", EventArgs.Empty);

        Assert.Equal(["Ada"], heard);
        Assert.False(cut.Find("input").HasAttribute("blazor:onkeydown"));
    }

    [Fact]
    public async Task PressEnter_ShouldRaiseOnEnterAndCountIt_WhenTheFieldHasOne()
    {
        var heard = 0;
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Name")
            .Add(field => field.OnEnter, () => heard++));

        await cut.Tb().TextField("Name").PressEnterAsync();

        Assert.Equal((1, "1"), (heard, cut.Find("input").GetAttribute("data-enter")));
    }

    [Fact]
    public async Task PressEnter_ShouldThrow_WhenTheFieldHasNoOnEnterOrTakesSeveralLines()
    {
        var cut = Render<TbStack>(parameters => parameters
            .AddChildContent<TbTextField<string>>(field => field.Add(f => f.Label, "Name"))
            .AddChildContent<TbTextField<string>>(field => field.Add(f => f.Label, "Notes").Add(f => f.Lines, 3)
                .Add(f => f.OnEnter, () => { })));

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().TextField("Name").PressEnterAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().TextField("Notes").PressEnterAsync());
    }

    [Fact]
    public void Render_ShouldNotListenForEnter_WhenTheFieldTakesSeveralLines()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Notes")
            .Add(field => field.Lines, 3).Add(field => field.OnEnter, () => { }));

        Assert.False(cut.Find("textarea").HasAttribute("blazor:ontbenter"));
    }

    [Theory]
    [InlineData(null, "Name is required.")]
    [InlineData("Tell us your name.", "Tell us your name.")]
    public void Change_ShouldShowTheRequiredMessage_WhenARequiredFieldIsEmptied(string? message, string expected)
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Name")
            .Add(field => field.Value, "Ada").Add(field => field.Required, true)
            .Add(field => field.RequiredMessage, message));
        Assert.Empty(cut.FindAll("[data-part=error]"));

        cut.Find("input").Change("  ");

        Assert.Equal(expected, cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));
        cut.Find("input").Change("Ada");
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Change_ShouldShowOnlyTheRequiredMessage_WhenTheFieldsOwnValidationAlsoRejectsItsEmptiness()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Name")
            .Add(field => field.Value, "Ada").Add(field => field.Required, true)
            .Add(field => field.Validation, (string? name) => name?.Trim().Length switch
            {
                null or 0 => ["Enter a name."],
                1 => ["Too short."],
                _ => [],
            }));

        cut.Find("input").Change(" ");
        Assert.Equal(["Name is required."], cut.FindAll("[data-part=error] > div").Select(error => error.TextContent));

        cut.Find("input").Change("A");
        Assert.Equal(["Too short."], cut.FindAll("[data-part=error] > div").Select(error => error.TextContent));
    }

    [Fact]
    public void Render_ShouldLinkTheLabelAndHelperToTheInput_WhenBothAreSet()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Name")
            .Add(field => field.HelperText, "As on your badge")
            .Add(field => field.Required, true));

        var input = cut.Find("[data-part=input]");
        Assert.Equal(input.Id, cut.Find("label").GetAttribute("for"));
        Assert.Equal(cut.Find("[data-part=helper]").Id, input.GetAttribute("aria-describedby"));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.Null(input.GetAttribute("aria-invalid"));
    }

    [Fact]
    public void HelperContent_ShouldShowInPlaceOfTheHelperTextAndDescribeTheInput_WhenSet()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Permit")
            .Add(field => field.HelperText, "As on your permit")
            .Add(field => field.HelperContent, "As on your <b>permit card</b>."));

        var helper = cut.Find("[data-part=helper]");
        Assert.Equal("permit card", helper.QuerySelector("b")!.TextContent);
        Assert.Equal("As on your permit card.", helper.TextContent.Trim());
        Assert.Equal(helper.Id, cut.Find("input").GetAttribute("aria-describedby"));
    }

    [Theory]
    [InlineData(1, false, null, "onchange")]
    [InlineData(1, true, null, "oninput")]
    [InlineData(1, true, 300, "onchange")]
    [InlineData(3, false, null, "onchange")]
    [InlineData(3, true, null, "oninput")]
    public async Task Change_ShouldReachTheField_WhenItRendersBetweenATestReadingTheInputAndRaisingItsEvent(int lines,
        bool updateOnInput, int? delay, string committing)
    {
        string? name = null;
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Lines, lines)
            .Add(field => field.UpdateOnInput, updateOnInput)
            .Add(field => field.UpdateDelay, delay is { } ms ? TimeSpan.FromMilliseconds(ms) : null)
            .Add(field => field.ValueChanged, (string value) => name = value));
        var handler = HandlerIds.Read(cut.Find("[data-part=input]"), committing);

        // As when a background continuation renders the field while a test is raising the event it found.
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, handler, cut.ComponentId, "Ada",
            new ChangeEventArgs { Value = "Ada" });

        Assert.Equal("Ada", name);
    }

    [Fact]
    public async Task Change_ShouldAwaitValueChanged_WhenTheTextIsCommitted()
    {
        var handler = new TaskCompletionSource();
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.ValueChanged, (string _) => handler.Task));

        var change = cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "Ada" });
        Assert.False(change.IsCompleted);
        handler.SetResult();
        await change;
    }

    [Fact]
    public async Task FocusAsync_ShouldFocusTheInput_WhenCalled()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Lines, 3));

        await cut.InvokeAsync(() => cut.Instance.FocusAsync());

        JSInterop.VerifyFocusAsyncInvoke().Arguments[0].ShouldBeElementReferenceTo(cut.Find("textarea"));
    }

    [Fact]
    public async Task SelectTextAsync_ShouldSelectTheInputsText_WhenCalled()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/field.js");
        module.SetupVoid("selectText", _ => true).SetVoidResult();
        var cut = Render<TbTextField<string>>();

        await cut.InvokeAsync(() => cut.Instance.SelectTextAsync());

        module.VerifyInvoke("selectText").Arguments[0].ShouldBeElementReferenceTo(cut.Find("input"));
    }

    [Theory]
    [InlineData(1, "input")]
    [InlineData(3, "textarea")]
    public void Render_ShouldMakeTheInputReadOnlyButNotDisabled_WhenReadOnly(int lines, string element)
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.ReadOnly, true)
            .Add(field => field.Lines, lines));

        var input = cut.Find(element);
        Assert.True(input.HasAttribute("readonly"));
        Assert.False(input.HasAttribute("disabled"));
        Assert.Contains("tb-field--readonly", cut.Find(".tb-field").ClassList);
    }

    [Fact]
    public void Render_ShouldNotRaiseValueChanged_WhenTheParentSetsTheValue()
    {
        var raised = false;
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Value, "Ada")
            .Add(field => field.ValueChanged, (string _) => raised = true));

        cut.Render(parameters => parameters.Add(field => field.Value, "Grace"));

        Assert.Equal("Grace", cut.Find("input").GetAttribute("value"));
        Assert.False(raised);
    }

    [Fact]
    public void Input_ShouldNotBeWired_WhenUpdateOnInputIsOff()
    {
        var cut = Render<TbTextField<string>>();

        Assert.Throws<MissingEventHandlerException>(() => cut.Find("input").Input("A"));
    }

    [Fact]
    public void Input_ShouldUpdateTheValue_WhenUpdateOnInputIsOn()
    {
        string? value = null;
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.UpdateOnInput, true)
            .Add(field => field.ValueChanged, (string text) => value = text));

        cut.Find("input").Input("A");

        Assert.Equal("A", value);
        Assert.Throws<MissingEventHandlerException>(() => cut.Find("input").Change("AB"));
    }

    [Fact]
    public void Input_ShouldUpdateAtOnceAndLeaveTheWaitToTheBrowser_WhenGivenAnUpdateDelay()
    {
        var values = new List<string?>();
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.UpdateOnInput, true)
            .Add(field => field.UpdateDelay, TimeSpan.FromMilliseconds(300))
            .Add(field => field.ValueChanged, (string text) => values.Add(text)));

        cut.Find("input").Input("tea");

        Assert.Equal(["tea"], values);
        Assert.Equal("300", cut.Find("input").GetAttribute("data-input-delay"));
    }

    [Fact]
    public void Change_ShouldUpdateTheValueAtOnce_WhenTheFieldHasAnUpdateDelay()
    {
        var values = new List<string?>();
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.UpdateOnInput, true)
            .Add(field => field.UpdateDelay, TimeSpan.FromMilliseconds(300))
            .Add(field => field.ValueChanged, (string text) => values.Add(text)));

        cut.Find("input").Change("tea");

        Assert.Equal(["tea"], values);
    }

    [Fact]
    public void Render_ShouldThrow_WhenAClearableFieldsValueTypeIsNotNullable()
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbTextField<int>>(parameters => parameters
            .Add(field => field.Clearable, true)));
    }

    [Theory]
    [InlineData(null, false, "")]
    [InlineData(true, false, null)]
    [InlineData(null, true, null)]
    [InlineData(false, true, "")]
    public void Change_ShouldGiveNullForAnEmptiedText_WhenTheFieldOrElseTheAppConvertsIt(bool? field, bool app,
        string? expected)
    {
        this.AddTrailblazor(options => options.Fields.ConvertEmptyStringToNull = app);
        string? value = "tea";
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(self => self.Value, value)
            .Add(self => self.ValueChanged, changed => value = changed)
            .Add(self => self.ConvertEmptyStringToNull, field));

        cut.Find("input").Change("");

        Assert.Equal(expected, value);
        cut.Find("input").Change(" ");
        Assert.Equal(" ", value);
    }

    [Fact]
    public void Change_ShouldGiveNullForAnEmptiedMask_WhenTheFieldConvertsIt()
    {
        string? value = "5550100";
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(self => self.Value, value)
            .Add(self => self.ValueChanged, changed => value = changed).Add(self => self.Mask, "000-0000")
            .Add(self => self.ConvertEmptyStringToNull, true));

        cut.Find("input").Change("-");

        Assert.Null(value);
    }

    [Fact]
    public void Render_ShouldLeaveOutTheClearButton_WhenThePageIsStatic()
    {
        Renderer.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Clearable, true)
            .Add(field => field.Value, "tea"));

        Assert.Empty(cut.FindAll("[data-part=clear]"));
    }

    [Fact]
    public void Render_ShouldKeepTheEndContentsComponents_WhenTheClearButtonComesAndGoes()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Clearable, true)
            .Add(field => field.End, builder =>
            {
                builder.OpenComponent<TbButton>(0);
                builder.CloseComponent();
            }));
        var button = cut.FindComponent<TbButton>().Instance;

        cut.Render(parameters => parameters.Add(field => field.Value, "tea"));

        Assert.Single(cut.FindAll("[data-part=clear]"));
        Assert.Same(button, cut.FindComponent<TbButton>().Instance);

        cut.Render(parameters => parameters.Add(field => field.Value, ""));

        Assert.Empty(cut.FindAll("[data-part=clear]"));
        Assert.Same(button, cut.FindComponent<TbButton>().Instance);
    }

    [Fact]
    public void Render_ShouldDescribeTheClearButtonByTheFieldsLabel_WhenTheFieldHasALabel()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Search")
            .Add(field => field.Clearable, true).Add(field => field.Value, "tea"));

        var clear = cut.Find("[data-part=clear]");
        Assert.Equal("Search", cut.Find($"[id='{clear.GetAttribute("aria-describedby")}']").TextContent.Trim());
        // A name holding the label would also match a test that finds the field by its label.
        Assert.Empty(cut.FindAll("[aria-label*=Search]"));
    }

    [Theory]
    [InlineData("tea", false, false, true)]
    [InlineData("", false, false, false)]
    [InlineData("tea", true, false, false)]
    [InlineData("tea", false, true, false)]
    public void Render_ShouldShowTheClearButtonOnlyForTextThatCanChange_WhenClearable(string text, bool disabled,
        bool readOnly, bool shown)
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Clearable, true)
            .Add(field => field.Value, text).Add(field => field.Disabled, disabled)
            .Add(field => field.ReadOnly, readOnly));

        var clear = cut.FindAll("[data-part=clear]");
        Assert.Equal(shown, clear.Count == 1);
        if (shown)
        {
            Assert.Equal("Clear", clear[0].GetAttribute("aria-label"));
        }
    }

    [Fact]
    public void Render_ShouldAddAShowPasswordButtonThatDoesntSubmit_WhenRevealable()
    {
        var cut = RenderPassword();

        var button = cut.Find("[data-part=reveal]");
        Assert.Equal(("button", "Show password", "false", cut.Find("label").Id),
            (button.GetAttribute("type"), button.GetAttribute("aria-label"), button.GetAttribute("aria-pressed"),
                button.GetAttribute("aria-describedby")));
        Assert.Equal("password", cut.Find("input").GetAttribute("type"));
    }

    [Fact]
    public void Render_ShouldAddAShowPasswordButton_WhenRevealableOnAStaticPage()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderPassword();

        var button = cut.Find("[data-part=reveal]");
        var input = cut.Find("input");
        Assert.Equal(("button", "false", BuiltInIcons.EyeOff.Svg),
            (button.GetAttribute("type"), button.GetAttribute("aria-pressed"), button.GetAttribute("data-other-icon")));
        Assert.Equal(("false", "off", "off"), (input.GetAttribute("spellcheck"), input.GetAttribute("autocorrect"),
            input.GetAttribute("autocapitalize")));
    }

    [Fact]
    public async Task Reveal_ShouldShowThePasswordUntilPressedAgain_WhenPressed()
    {
        var cut = RenderPassword();
        var field = cut.Tb().TextField("Password");

        await field.ShowPasswordAsync();
        var shown = cut.Find("input");
        Assert.Equal(("text", "false", "off", "off", "true"), (shown.GetAttribute("type"),
            shown.GetAttribute("spellcheck"), shown.GetAttribute("autocorrect"), shown.GetAttribute("autocapitalize"),
            cut.Find("[data-part=reveal]").GetAttribute("aria-pressed")));
        Assert.True(field.IsPasswordShown);

        await field.HidePasswordAsync();
        var hidden = cut.Find("input");
        Assert.Equal(("password", null, null), (hidden.GetAttribute("type"), hidden.GetAttribute("spellcheck"),
            hidden.GetAttribute("autocorrect")));
        Assert.False(field.IsPasswordShown);
    }

    [Theory]
    [InlineData(TextFieldType.Text, 1)]
    [InlineData(TextFieldType.Email, 1)]
    [InlineData(TextFieldType.Password, 3)]
    public void Render_ShouldThrow_WhenARevealableFieldIsntAOneLinePassword(TextFieldType type, int lines)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Revealable, true).Add(field => field.Type, type).Add(field => field.Lines, lines)));

        Assert.Equal("TbTextField is Revealable, but only a field with one line and its Type set to Password can show "
            + "and hide its text.", error.Message);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Render_ShouldHideThePasswordAndTurnTheButtonOff_WhenTheFieldCantChange(bool disabled,
        bool readOnly)
    {
        var cut = RenderPassword();
        var field = cut.Tb().TextField("Password");
        await field.ShowPasswordAsync();

        cut.Render(parameters => parameters.Add(password => password.Disabled, disabled)
            .Add(password => password.ReadOnly, readOnly));

        Assert.Equal("password", cut.Find("input").GetAttribute("type"));
        Assert.True(cut.Find("[data-part=reveal]").HasAttribute("disabled"));
        Assert.False(field.IsPasswordShown);
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(field.ShowPasswordAsync);
        Assert.Contains("read-only or disabled", refused.Message);
    }

    [Fact]
    public async Task Render_ShouldHideThePassword_WhenTheFieldStopsBeingRevealable()
    {
        var cut = RenderPassword();
        await cut.Tb().TextField("Password").ShowPasswordAsync();

        cut.Render(parameters => parameters.Add(password => password.Revealable, false));

        var input = cut.Find("input");
        Assert.Equal(("password", null), (input.GetAttribute("type"), input.GetAttribute("spellcheck")));
        Assert.Empty(cut.FindAll("[data-part=reveal]"));
    }

    [Fact]
    public void Render_ShouldNameTheShowPasswordButtonFromLabels_WhenGiven()
    {
        var cut = RenderPassword(new TextFieldLabels { ShowPassword = "Show passphrase" });

        Assert.Equal("Show passphrase", cut.Find("[data-part=reveal]").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task ShowPasswordAsync_ShouldThrow_WhenTheFieldIsntRevealable()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Password")
            .Add(field => field.Type, TextFieldType.Password));

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(
            cut.Tb().TextField("Password").ShowPasswordAsync);

        Assert.Contains("make it Revealable", refused.Message);
    }

    [Theory]
    [InlineData(1, "input")]
    [InlineData(3, "textarea")]
    public void Render_ShouldPutTheLimitOnTheBox_WhenGivenAMaxLength(int lines, string element)
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Note")
            .Add(field => field.Lines, lines).Add(field => field.MaxLength, 40));

        Assert.Equal("40", cut.Find(element).GetAttribute("maxlength"));
    }

    [Fact]
    public void Render_ShouldKeepTheInputAttributesLimit_WhenMaxLengthIsntSet()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Note")
            .Add(field => field.InputAttributes, new Dictionary<string, object> { ["MaxLength"] = "60" }));

        Assert.Equal("60", cut.Find("input").GetAttribute("maxlength"));
    }

    [Theory]
    [InlineData(null, "5", "5 characters")]
    [InlineData(200, "5 / 200", "5 of 200 characters")]
    public void Render_ShouldShowTheCountAndDescribeTheFieldWithIt_WhenShowCount(int? maxLength, string shown,
        string said)
    {
        var cut = RenderCounted("Ridge", maxLength);

        var count = cut.Find("[data-part=count]");
        Assert.Equal((shown, said), (count.QuerySelector("[data-part=count-shown]")!.TextContent,
            count.QuerySelector("[data-part=count-said]")!.TextContent));
        Assert.Equal("true", count.QuerySelector("[data-part=count-shown]")!.GetAttribute("aria-hidden"));
        Assert.Contains(count.Id, cut.Find("input").GetAttribute("aria-describedby")!.Split(' '));
    }

    [Fact]
    public void Render_ShouldSayOneCharacterAndGiveTheScriptBothForms_WhenTheFieldHoldsOneWithoutALimit()
    {
        var cut = RenderCounted("R", maxLength: null);

        var count = cut.Find("[data-part=count]");
        Assert.Equal(("1 character", "{0} characters", "{0} character"),
            (count.QuerySelector("[data-part=count-said]")!.TextContent, count.GetAttribute("data-said"),
                count.GetAttribute("data-said-one")));
    }

    [Fact]
    public void Render_ShouldGiveTheScriptTheWordsForTheLimit_WhenGivenAMaxLength()
    {
        var cut = RenderCounted("Ridge", 200);

        var count = cut.Find("[data-part=count]");
        Assert.Equal(("200", "{0} of 200 characters", null), (count.GetAttribute("data-limit"),
            count.GetAttribute("data-said"), count.GetAttribute("data-said-one")));
    }

    [Fact]
    public void Render_ShouldLeaveTheCounterOut_WhenShowCountIsOff()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.MaxLength, 40));

        Assert.Empty(cut.FindAll("[data-part=count]"));
        Assert.Null(cut.Find("input").GetAttribute("data-count"));
    }

    [Fact]
    public async Task CharactersLeft_ShouldAnnounceWhatsLeft_WhenTheScriptReportsAThreshold()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderCounted("Ridge", 200);

        await cut.Find("input").TriggerEventAsync("ontbcharactersleft", new CharactersLeftEventArgs { Left = 20 });
        await cut.Find("input").TriggerEventAsync("ontbcharactersleft", new CharactersLeftEventArgs { Left = 1 });

        Assert.Equal(["20 characters left.", "1 character left."], Spoken(announcer));
    }

    [Fact]
    public async Task Render_ShouldUseTheLabelsWords_WhenLabelsGiveThem()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderCounted("Ridge", 200, new TextFieldLabels
        {
            CountOfLimit = "{0} of {1} letters", CharactersLeft = "{0} letters to go",
        });

        await cut.Find("input").TriggerEventAsync("ontbcharactersleft", new CharactersLeftEventArgs { Left = 0 });

        Assert.Equal("5 of 200 letters", cut.Find("[data-part=count-said]").TextContent);
        Assert.Equal(["0 letters to go"], Spoken(announcer));
    }

    [Fact]
    public void Submit_ShouldBlockTheFormAndExplain_WhenAValueSetFromCodeIsLongerThanMaxLength()
    {
        var model = new Person { Name = "Pine Hollow Ridge" };
        var submitted = false;
        var cut = Render<EditForm>(parameters => parameters.Add(form => form.Model, model)
            .Add(form => form.OnValidSubmit, () => submitted = true)
            .Add(form => form.ChildContent, (EditContext _) => builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddAttribute(1, "Value", model.Name);
                builder.AddAttribute(2, "ValueExpression", (Expression<Func<string>>)(() => model.Name!));
                builder.AddAttribute(3, "Label", "Name");
                builder.AddAttribute(4, "MaxLength", 10);
                builder.CloseComponent();
            }));

        cut.Find("form").Submit();

        Assert.False(submitted);
        Assert.Equal("Name can be at most 10 characters.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Submit_ShouldCountALineBreakAsOneCharacter_WhenTheValueWritesItAsTwo()
    {
        var submitted = false;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
            .Add(form => form.OnValidSubmit, () => submitted = true)
            .AddChildContent<TbTextField<string>>(field => field.Add(input => input.Label, "Notes")
                .Add(input => input.Value, "Pine\r\nridge\r\n").Add(input => input.ShowCount, true)
                .Add(input => input.MaxLength, 11)));

        cut.Find("form").Submit();

        Assert.True(submitted);
        Assert.Equal("11 / 11", cut.Find("[data-part=count-shown]").TextContent);
    }

    [Fact]
    public void Render_ShouldThrow_WhenMaxLengthIsBelowOne()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbTextField<string>>(parameters =>
            parameters.Add(field => field.MaxLength, 0)));

        Assert.Equal("TbTextField has a MaxLength of 0; it has to be at least 1.", error.Message);
    }

    [Fact]
    public async Task Clear_ShouldEmptyTheFieldAndFocusIt_WhenPressed()
    {
        var values = new List<string?>();
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Clearable, true)
            .Add(field => field.Labels, new() { Clear = "Clear search" }).Add(field => field.UpdateOnInput, true)
            .Add(field => field.UpdateDelay, TimeSpan.FromMilliseconds(300))
            .Add(field => field.ValueChanged, (string text) => values.Add(text)));
        // bUnit leaves the reference out of the markup once the input re-renders.
        var input = cut.Find("input").GetAttribute("blazor:elementreference");
        cut.Find("input").Input("tea");

        var clear = cut.Find("[data-part=clear]");
        Assert.Equal("Clear search", clear.GetAttribute("aria-label"));
        await cut.InvokeAsync(() => clear.Click());

        Assert.Equal(["tea", null], values);
        Assert.Null(cut.Find("input").GetAttribute("value"));
        Assert.Equal(input, ((ElementReference)JSInterop.VerifyFocusAsyncInvoke().Arguments[0]!).Id);
    }

    [Theory]
    [InlineData(null, "min-height: 8rem")]
    [InlineData(8, "--_tb-field-lines: 3; --_tb-field-max-lines: 8; min-height: 8rem")]
    public void Render_ShouldKeepTheTextAreasOwnStyle_WhenItIsGivenOne(int? maxLines, string style)
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Lines, 3)
            .Add(field => field.MaxLines, maxLines)
            .Add(field => field.InputAttributes, new Dictionary<string, object> { ["style"] = "min-height: 8rem" }));

        Assert.Equal(style, cut.Find("textarea").GetAttribute("style"));
    }

    [Theory]
    [InlineData(3, 8, "8")]
    [InlineData(3, null, null)]
    [InlineData(3, 3, null)]
    [InlineData(1, 8, null)]
    public void Render_ShouldLetATextAreaGrowToMaxLines_WhenMaxLinesIsAboveLines(int lines, int? maxLines,
        string? grows)
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Lines, lines)
            .Add(field => field.MaxLines, maxLines));

        var input = cut.Find("[data-part=input]");
        Assert.Equal(grows, input.GetAttribute("data-max-lines"));
        Assert.Equal(grows is null ? null : "--_tb-field-lines: 3; --_tb-field-max-lines: 8",
            input.GetAttribute("style"));
    }

    [Fact]
    public void Change_ShouldKeepTheTextAndShowAnError_WhenTheTextDoesNotParse()
    {
        var raised = false;
        var cut = Render<TbTextField<int>>(parameters => parameters
            .Add(field => field.Label, "Age")
            .Add(field => field.Value, 30)
            .Add(field => field.ValueChanged, (int _) => raised = true));

        cut.Find("input").Change("thirty");

        var input = cut.Find("input");
        Assert.Equal("thirty", input.GetAttribute("value"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal(cut.Find("[data-part=error]").Id, input.GetAttribute("aria-describedby"));
        Assert.Equal("Age isn't valid.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.False(raised);
    }

    [Fact]
    public void Format_ShouldShowTheDateInItAndReadItBack_WhenGivenADateFormat()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var changed = new List<DateTime>();
        var cut = Render<TbTextField<DateTime>>(parameters => parameters.Add(field => field.Label, "Start")
            .Add(field => field.Value, new DateTime(2026, 11, 28)).Add(field => field.Format, "dd/MM/yyyy")
            .Add(field => field.Culture, CultureInfo.GetCultureInfo("en-US"))
            .Add(field => field.ValueChanged, (DateTime date) => changed.Add(date)));
        var shown = cut.Find("input").GetAttribute("value");

        cut.Find("input").Change("03/04/2026");
        cut.Find("input").Change("5/6/2026");
        cut.Find("input").Change("May 5, 2026");

        Assert.Equal("28/11/2026", shown);
        Assert.Equal([new DateTime(2026, 4, 3), new DateTime(2026, 6, 5)], changed);
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));
    }

    [Fact]
    public void Culture_ShouldShowTheNumberInItAndReadItBack_WhenGivenAGermanCulture()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var changed = new List<decimal>();
        var cut = Render<TbTextField<decimal>>(parameters => parameters.Add(field => field.Label, "Price")
            .Add(field => field.Value, 1234.5m).Add(field => field.Culture, CultureInfo.GetCultureInfo("de-DE"))
            .Add(field => field.ValueChanged, (decimal price) => changed.Add(price)));
        var shown = cut.Find("input").GetAttribute("value");

        cut.Find("input").Change("2.000,75");
        cut.Find("input").Change("zwei");

        Assert.Equal("1234,5", shown);
        Assert.Equal([2000.75m], changed);
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));
    }

    [Fact]
    public void Change_ShouldReadAnyDigitsButKeepThemInText_WhenTypedInAnotherScript()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var changed = new List<object?>();
        var numbers = Render<TbTextField<decimal>>(parameters => parameters.Add(field => field.Label, "Price")
            .Add(field => field.ValueChanged, (decimal price) => changed.Add(price)));
        var days = Render<TbTextField<DateOnly>>(parameters => parameters.Add(field => field.Label, "Day")
            .Add(field => field.Format, "d").Add(field => field.Culture, CultureInfo.GetCultureInfo("ar-EG"))
            .Add(field => field.ValueChanged, (DateOnly day) => changed.Add(day)));
        var texts = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Name")
            .Add(field => field.ValueChanged, (string name) => changed.Add(name)));

        numbers.Find("input").Change("٤٫٥");
        days.Find("input").Change("٢٠/٣/٢٠٢٦");
        days.Find("input").Change("21/3/2026");
        texts.Find("input").Change("شقة ٤");

        Assert.Equal([4.5m, new DateOnly(2026, 3, 20), new DateOnly(2026, 3, 21), "شقة ٤"], changed);
    }

    [Fact]
    public void Change_ShouldKeepTheMinutes_WhenATimeIsTypedAsCanadianFrenchWritesIt()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var french = CultureInfo.GetCultureInfo("fr-CA");
        var changed = new List<object>();
        var times = Render<TbTextField<TimeOnly>>(parameters => parameters.Add(field => field.Label, "Time")
            .Add(field => field.Culture, french)
            .Add(field => field.ValueChanged, (TimeOnly time) => changed.Add(time)));
        var moments = Render<TbTextField<DateTime>>(parameters => parameters.Add(field => field.Label, "Sent")
            .Add(field => field.Culture, french)
            .Add(field => field.ValueChanged, (DateTime sent) => changed.Add(sent)));
        var instants = Render<TbTextField<DateTimeOffset>>(parameters => parameters.Add(field => field.Label, "Booked")
            .Add(field => field.Culture, french)
            .Add(field => field.ValueChanged, (DateTimeOffset booked) => changed.Add(booked)));

        times.Find("input").Change("21 h 45");
        moments.Find("input").Change("2026-11-23 21 h 45");
        moments.Find("input").Change("2026-11-24 21h45");
        instants.Find("input").Change("2026-11-23 21 h 45 -05:00");
        instants.Find("input").Change("2026-11-24 21 h 45");

        var (first, second) = (new DateTime(2026, 11, 23, 21, 45, 0), new DateTime(2026, 11, 24, 21, 45, 0));
        Assert.Equal([new TimeOnly(21, 45), first, second, new DateTimeOffset(first, TimeSpan.FromHours(-5)),
            new DateTimeOffset(second)], changed);
    }

    [Fact]
    public void Format_ShouldShowAndReadEachDateType_WhenGivenATimeOrDateFormat()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var us = CultureInfo.GetCultureInfo("en-US");
        DateOnly? day = null;
        TimeOnly? time = null;
        DateTimeOffset? offset = null;
        DateTime? nullable = null;
        var days = Render<TbTextField<DateOnly>>(parameters => parameters.Add(field => field.Label, "Day")
            .Add(field => field.Value, new DateOnly(2026, 11, 28)).Add(field => field.Format, "dd.MM.yyyy")
            .Add(field => field.Culture, us).Add(field => field.ValueChanged, (DateOnly next) => day = next));
        var times = Render<TbTextField<TimeOnly>>(parameters => parameters.Add(field => field.Label, "Time")
            .Add(field => field.Value, new TimeOnly(9, 5)).Add(field => field.Format, "HH:mm")
            .Add(field => field.Culture, us).Add(field => field.ValueChanged, (TimeOnly next) => time = next));
        var offsets = Render<TbTextField<DateTimeOffset>>(parameters => parameters.Add(field => field.Label, "Sent")
            .Add(field => field.Value, new DateTimeOffset(2026, 11, 28, 0, 0, 0, TimeSpan.Zero))
            .Add(field => field.Format, "yyyy/MM/dd zzz").Add(field => field.Culture, us)
            .Add(field => field.ValueChanged, (DateTimeOffset next) => offset = next));
        var nullables = Render<TbTextField<DateTime?>>(parameters => parameters.Add(field => field.Label, "Due")
            .Add(field => field.Format, "dd/MM/yyyy").Add(field => field.Culture, us)
            .Add(field => field.ValueChanged, (DateTime? next) => nullable = next));
        var shown = (days.Find("input").GetAttribute("value"), times.Find("input").GetAttribute("value"));

        days.Find("input").Change("3.4.2026");
        times.Find("input").Change("7:30");
        offsets.Find("input").Change("2026/04/03 +02:00");
        nullables.Find("input").Change("03/04/2026");

        Assert.Equal(("28.11.2026", "09:05"), shown);
        Assert.Equal((new DateOnly(2026, 4, 3), new TimeOnly(7, 30)), (day, time));
        Assert.Equal(new DateTimeOffset(2026, 4, 3, 0, 0, 0, TimeSpan.FromHours(2)), offset);
        Assert.Equal(new DateTime(2026, 4, 3), nullable);
    }

    [Fact]
    public void Format_ShouldReadAStandardFormatAsTheCultureWritesIt_WhenGivenOne()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var changed = new List<DateOnly>();
        var cut = Render<TbTextField<DateOnly>>(parameters => parameters.Add(field => field.Label, "Day")
            .Add(field => field.Format, "d").Add(field => field.Culture, CultureInfo.GetCultureInfo("de-DE"))
            .Add(field => field.ValueChanged, (DateOnly next) => changed.Add(next)));

        var iso = Render<TbTextField<DateOnly>>(parameters => parameters.Add(field => field.Label, "Since")
            .Add(field => field.Format, "o").Add(field => field.Culture, CultureInfo.GetCultureInfo("de-DE"))
            .Add(field => field.ValueChanged, (DateOnly next) => changed.Add(next)));

        cut.Find("input").Change("5.6.2026");
        cut.Find("input").Change("5");
        iso.Find("input").Change("2026-11-28");

        Assert.Equal([new DateOnly(2026, 6, 5), new DateOnly(2026, 11, 28)], changed);
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));
    }

    [Fact]
    public async Task Paste_ShouldKeepWhatTheFormatRoundsOff_WhenTheFieldHasAFormat()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var price = 0m;
        var cut = Render<TbTextField<decimal>>(parameters => parameters.Add(field => field.Label, "Price")
            .Add(field => field.Format, "N0").Add(field => field.Culture, CultureInfo.GetCultureInfo("en-US"))
            .Add(field => field.ValueChanged, (decimal next) => price = next));

        await cut.InvokeAsync(() => ((IFormField)cut.Instance).PasteAsync("1234.56"));

        Assert.Equal(1234.56m, price);
    }

    [Fact]
    public void Format_ShouldLeaveTheInvariantText_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var plain = Render<TbTextField<decimal>>(parameters => parameters.Add(field => field.Label, "Price")
            .Add(field => field.Value, 1234.5m));
        var formatted = Render<TbTextField<decimal>>(parameters => parameters.Add(field => field.Label, "Price")
            .Add(field => field.Value, 1234.5m).Add(field => field.Format, "N2")
            .Add(field => field.Culture, CultureInfo.GetCultureInfo("de-DE")));

        Assert.Equal("1234.5", plain.Find("input").GetAttribute("value"));
        Assert.Equal("1234.5", formatted.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Render_ShouldDropTheUnparsedTextAndError_WhenTheParentSetsAnotherValue()
    {
        var cut = Render<TbTextField<int>>(parameters => parameters
            .Add(field => field.Label, "Age")
            .Add(field => field.Value, 30));
        cut.Find("input").Change("thirty");

        cut.Render(parameters => parameters.Add(field => field.Value, 40));

        Assert.Equal("40", cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Render_ShouldKeepTheUnparsedTextAndError_WhenTheParentRendersTheSameValue()
    {
        var cut = Render<TbTextField<int>>(parameters => parameters
            .Add(field => field.Label, "Age")
            .Add(field => field.Value, 30));
        cut.Find("input").Change("thirty");

        cut.Render(parameters => parameters.Add(field => field.Value, 30));

        Assert.Equal("thirty", cut.Find("input").GetAttribute("value"));
        Assert.Equal("Age isn't valid.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldDropTheUnparsedText_WhenTheFieldIsReboundToAPropertyWithTheSameValue()
    {
        var first = new Ages();
        var second = new Ages();
        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.Model, first)
            .Add(form => form.ChildContent, (EditContext _) => AgeField(first)));
        cut.Find("input").Change("thirty");

        cut.Render(parameters => parameters.Add(form => form.ChildContent, (EditContext _) => AgeField(second)));

        Assert.Equal("0", cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Change_ShouldClearTheParseError_WhenValidTextFollows()
    {
        var cut = Render<TbTextField<int>>(parameters => parameters.Add(field => field.Label, "Age"));
        cut.Find("input").Change("thirty");

        cut.Find("input").Change("31");

        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Equal("31", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Change_ShouldShowValidationMessages_WhenValidationFails()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Validation, (string? text) => text?.Length < 3 ? ["Too short."] : []));

        cut.Find("input").Change("Al");

        Assert.Equal("Too short.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Change_ShouldAddEachPartsClass_WhenClassesAreSet()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Label, "Name")
            .Add(field => field.HelperText, "As on your badge")
            .Add(field => field.Start, (RenderFragment)(start => start.AddContent(0, "@")))
            .Add(field => field.End, (RenderFragment)(end => end.AddContent(0, "!")))
            .Add(field => field.Validation, (string? text) => text?.Length < 3 ? ["Too short."] : [])
            .Add(field => field.Classes, new FieldClasses
            {
                Label = "my-label",
                Control = "my-control",
                Input = "my-input",
                Start = "my-start",
                End = "my-end",
                Helper = "my-helper",
                Error = "my-error",
            }));

        cut.Find("input").Change("Al");

        foreach (var part in new[] { "label", "control", "input", "start", "end", "helper", "error" })
        {
            Assert.Contains($"my-{part}", cut.Find($"[data-part={part}]").ClassList);
        }
    }

    [Fact]
    public void Change_ShouldSpeakOnlyNewMessages_WhenEditsAddAndKeepThem()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Validation, Password));

        cut.Find("input").Change("abc");
        cut.Find("input").Change("abcd");

        Assert.Equal(["At least 8 characters. Include a digit."], Spoken(announcer));
    }

    [Fact]
    public void Change_ShouldWithdrawAnAnnouncedError_WhenAnEditFixesIt()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Validation, Password));
        cut.Find("input").Change("abcdefgh");
        Assert.Equal(["Include a digit."], Spoken(announcer));

        cut.Find("input").Change("abcdefg1");

        Assert.Empty(Spoken(announcer));
    }

    [Fact]
    public void Change_ShouldWithdrawAMessageWithoutSpeakingAgain_WhenAnEditFixesOneOfItsErrors()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Validation, Password));
        cut.Find("input").Change("abc");
        Assert.Equal(["At least 8 characters. Include a digit."], Spoken(announcer));

        cut.Find("input").Change("abc1");

        Assert.Equal("At least 8 characters.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Empty(Spoken(announcer));
    }

    [Fact]
    public void Change_ShouldWithdrawTheFormsAnnouncedMessage_WhenAnEditFixesIt()
    {
        var announcer = Render<AnnouncerHost>();
        var signup = new Signup { Email = "ada@example.com" };
        var cut = Render<EditForm>(parameters => parameters.Add(form => form.Model, signup)
            .Add(form => form.ChildContent, (EditContext _) => EmailField(signup)));
        cut.Find("input").Change("");
        Assert.Equal(["Enter an email."], Spoken(announcer));

        cut.Find("input").Change("ada@example.com");

        Assert.Empty(Spoken(announcer));
    }

    [Fact]
    public void Render_ShouldWithdrawTheParentsAnnouncedError_WhenTheParentClearsIt()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbTextField<string>>(parameters =>
            parameters.Add(field => field.Error, "That name is taken."));
        Assert.Equal(["That name is taken."], Spoken(announcer));

        cut.Render(parameters => parameters.Add(field => field.Error, null));

        Assert.Empty(Spoken(announcer));
    }

    [Fact]
    public void Render_ShouldLeaveAnotherFieldsSameMessage_WhenOneFieldsErrorIsCleared()
    {
        var announcer = Render<AnnouncerHost>();
        var first = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Error, "That name is taken."));
        Render<TbTextField<string>>(parameters => parameters.Add(field => field.Error, "That name is taken."));
        Assert.Equal(["That name is taken.", "That name is taken."], Spoken(announcer));

        first.Render(parameters => parameters.Add(field => field.Error, null));

        Assert.Equal(["That name is taken."], Spoken(announcer));
    }

    [Fact]
    public void Dispose_ShouldWithdrawTheFieldsAnnouncedErrors_WhenTheFieldGoesAway()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<CascadingValue<int>>(parameters => parameters.Add(parent => parent.Value, 0)
            .AddChildContent<TbTextField<int>>(field => field.Add(age => age.Label, "Age")));
        cut.Find("input").Change("twelve");
        Assert.Equal(["Age isn't valid."], Spoken(announcer));

        cut.Render(parameters => parameters.Add(parent => parent.Value, 0)
            .Add(parent => parent.ChildContent, (RenderFragment)(_ => { })));

        Assert.Empty(Spoken(announcer));
    }

    [Fact]
    public void Change_ShouldSpeakTheParseError_WhenTheTextDoesNotParse()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbTextField<int>>(parameters => parameters.Add(field => field.Label, "Age"));

        cut.Find("input").Change("twelve");

        Assert.Equal(["Age isn't valid."], Spoken(announcer));
    }

    [Fact]
    public void Change_ShouldSpeakTheFormsMessage_WhenAnEditBreaksARuleOnTheModel()
    {
        var announcer = Render<AnnouncerHost>();
        var signup = new Signup { Email = "ada@example.com" };
        var cut = Render<EditForm>(parameters => parameters.Add(form => form.Model, signup)
            .Add(form => form.ChildContent, (EditContext _) => EmailField(signup)));

        cut.Find("input").Change("");

        Assert.Equal(["Enter an email."], Spoken(announcer));
    }

    private static IEnumerable<string> Password(string? text) => new[]
    {
        text?.Length < 8 ? "At least 8 characters." : null,
        text?.Any(char.IsDigit) == true ? null : "Include a digit.",
    }.OfType<string>();

    private static RenderFragment EmailField(Signup signup) => builder =>
    {
        builder.OpenComponent<DataAnnotationsValidator>(0);
        builder.CloseComponent();
        builder.OpenComponent<TbTextField<string>>(1);
        builder.AddAttribute(2, "Value", signup.Email);
        builder.AddAttribute(3, "ValueChanged",
            EventCallback.Factory.Create<string>(new object(), (string email) => signup.Email = email));
        builder.AddAttribute(4, "ValueExpression",
            (System.Linq.Expressions.Expression<Func<string>>)(() => signup.Email!));
        builder.CloseComponent();
    };

    [Fact]
    public void Submit_ShouldSpeakNoMessage_WhenTheFormChecksEveryField()
    {
        var announcer = Render<AnnouncerHost>();
        var model = new Person();
        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.Model, model)
            .Add(form => form.ChildContent, (EditContext _) => NameField(model)));

        cut.Find("form").Submit();

        Assert.Equal("Enter a name.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Empty(Spoken(announcer));
    }

    [Fact]
    public void Render_ShouldAnnounceTheParentsErrorOnce_WhenTheParentSetsOne()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Name")
            .Add(field => field.Error, "That name is taken."));

        cut.Render(parameters => parameters.Add(field => field.HelperText, "As on your badge"));

        Assert.Equal(["That name is taken."], Spoken(announcer));
        Assert.Contains(cut.Find("[data-part=error]").Id!, cut.Find("input").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Change_ShouldShowAndSpeakTheMessageOnce_WhenTheParentsErrorIsTheFieldsOwn()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Name")
            .Add(field => field.Value, "Ada").Add(field => field.Required, true)
            .Add(field => field.Error, "Name is required."));

        cut.Find("input").Change("");

        Assert.Equal(["Name is required."], cut.FindAll("[data-part=error]").Select(error => error.TextContent.Trim()));
        Assert.Equal(["Name is required."], Spoken(announcer));
    }

    [Fact]
    public async Task Change_ShouldAnnounceTheParentsErrorOnce_WhenTheParentSetsItWhileTheEditIsAwaited()
    {
        var announcer = Render<AnnouncerHost>();
        var check = new TaskCompletionSource();
        var cut = Render<UsernameForm>(parameters => parameters.Add(form => form.Check, check.Task));

        var change = cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "robin" });
        await cut.InvokeAsync(check.SetResult);
        await change;

        Assert.Equal("That username is taken.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Equal(["That username is taken."], Spoken(announcer));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Render_ShouldLeaveTheFieldValid_WhenGivenABlankError(string error)
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Error, error));

        Assert.Null(cut.Find("input").GetAttribute("aria-invalid"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Empty(Spoken(announcer));
    }

    [Fact]
    public void Submit_ShouldBlockTheFormAndShowBothMessages_WhenTheParentSetsAnErrorInAnEditForm()
    {
        var model = new Person { Name = "Ada" };
        var submitted = false;
        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.Model, model)
            .Add(form => form.OnValidSubmit, () => submitted = true)
            .Add(form => form.ChildContent, (EditContext _) => builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddComponentParameter(1, nameof(TbTextField<string>.Value), model.Name);
                builder.AddComponentParameter(2, nameof(TbTextField<string>.ValueExpression),
                    (Expression<Func<string>>)(() => model.Name!));
                builder.AddComponentParameter(3, nameof(TbTextField<string>.Error), "That name is taken.");
                builder.AddComponentParameter(4, nameof(TbTextField<string>.Validation),
                    (Func<string?, IEnumerable<string>>)(_ => ["Too plain."]));
                builder.CloseComponent();
            }));

        cut.Find("form").Submit();

        Assert.False(submitted);
        Assert.Equal(["That name is taken.", "Too plain."],
            cut.FindAll("[data-part=error] > div").Select(error => error.TextContent));
    }

    [Fact]
    public void Render_ShouldUpdateTheFormsSummary_WhenTheParentSetsAnErrorLater()
    {
        var model = new Person();
        string? error = null;
        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.Model, model)
            .Add(form => form.ChildContent, (EditContext _) => builder =>
            {
                builder.OpenComponent<ValidationSummary>(0);
                builder.CloseComponent();
                builder.OpenComponent<TbTextField<string>>(1);
                builder.AddComponentParameter(2, nameof(TbTextField<string>.ValueExpression),
                    (Expression<Func<string>>)(() => model.Name!));
                builder.AddComponentParameter(3, nameof(TbTextField<string>.Error), error);
                builder.CloseComponent();
            }));

        error = "That name is taken.";
        cut.Render();

        Assert.Equal("That name is taken.", cut.Find(".validation-message").TextContent);
    }

    [Fact]
    public void Submit_ShouldBlockTheFormAndShowTheMessage_WhenValidationFailsInAnEditForm()
    {
        var model = new Person();
        var submitted = false;
        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.Model, model)
            .Add(form => form.OnValidSubmit, () => submitted = true)
            .Add(form => form.ChildContent, (EditContext _) => NameField(model)));

        cut.Find("form").Submit();

        Assert.False(submitted);
        Assert.Equal("Enter a name.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Submit_ShouldShowOnlyTheRequiredMessage_WhenARequiredFieldsOwnValidationAlsoRejectsItsEmptiness()
    {
        var model = new Person();
        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.Model, model)
            .Add(form => form.ChildContent, (EditContext _) => NameField(model, required: true)));

        cut.Find("form").Submit();

        Assert.Equal(["Name is required."], cut.FindAll("[data-part=error] > div").Select(error => error.TextContent));
    }

    [Fact]
    public void Render_ShouldNameTheInputAfterTheBoundProperty_WhenValueExpressionIsSet()
    {
        var model = new Person();
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.ValueExpression, () => model.Name!));

        Assert.Equal("model.Name", cut.Find("input").GetAttribute("name"));
    }

    [Fact]
    public void Submit_ShouldGoThrough_WhenTheFieldIsFixedAfterAFailedSubmit()
    {
        var model = new Person();
        var submitted = false;
        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.Model, model)
            .Add(form => form.OnValidSubmit, () => submitted = true)
            .Add(form => form.ChildContent, (EditContext _) => NameField(model)));
        cut.Find("form").Submit();

        cut.Find("input").Change("Ada");
        cut.Find("form").Submit();

        Assert.True(submitted);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Submit_ShouldGoThrough_WhenAFieldWithAMessageIsReboundToAValidProperty()
    {
        var first = new Person();
        var second = new Person { Name = "Grace" };
        var submitted = false;
        var cut = Render<EditForm>(parameters => parameters
            .Add(form => form.Model, first)
            .Add(form => form.OnValidSubmit, () => submitted = true)
            .Add(form => form.ChildContent, (EditContext _) => NameField(first)));
        cut.Find("form").Submit();

        cut.Render(parameters => parameters.Add(form => form.ChildContent, (EditContext _) => NameField(second)));
        cut.Find("form").Submit();

        Assert.True(submitted);
    }

    [Fact]
    public async Task Change_ShouldNotValidate_WhenTheFieldIsDisposedWhileValueChangedRuns()
    {
        var handler = new TaskCompletionSource();
        var validations = 0;
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.ValueChanged, (string _) => handler.Task)
            .Add(field => field.Validation, (string? _) =>
            {
                validations++;
                return [];
            }));
        var change = cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "Ada" });

        await DisposeComponentsAsync();
        handler.SetResult();
        await change;

        Assert.Equal(0, validations);
    }

    [Fact]
    public void Render_ShouldKeepTheConsumerNameAndDescription_WhenTheFieldHasNoneOfItsOwn()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.InputAttributes, new Dictionary<string, object>
            {
                ["name"] = "lines[0].qty", ["aria-describedby"] = "qty-hint",
            })
            .Add(field => field.HelperText, "Whole units"));

        var input = cut.Find("input");
        Assert.Equal("lines[0].qty", input.GetAttribute("name"));
        Assert.Equal($"{cut.Find("[data-part=helper]").Id} qty-hint", input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Change_ShouldUpdateTheElement_WhenBoundToAListElement()
    {
        var tags = new List<string> { "red" };
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Value, tags[0])
            .Add(field => field.ValueChanged, (string tag) => tags[0] = tag)
            .Add(field => field.ValueExpression, () => tags[0]));

        cut.Find("input").Change("blue");

        Assert.Equal("blue", tags[0]);
    }

    [Fact]
    public void InputAttributes_ShouldNameTheInput_WhenTheFieldIsBoundToo()
    {
        var name = "red";
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Value, name)
            .Add(field => field.ValueExpression, () => name)
            .Add(field => field.InputAttributes, new Dictionary<string, object> { ["name"] = "Model.Tags[0]" }));

        Assert.Equal("Model.Tags[0]", cut.Find("input").GetAttribute("name"));
    }

    [Fact]
    public void Render_ShouldNotThrow_WhenGivenAnExpressionFormsCannotIdentifyOutsideAForm()
    {
        var tags = new List<string> { "red" };
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.Value, tags.First())
            .Add(field => field.ValueExpression, () => tags.First()));

        Assert.Equal("red", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Render_ShouldRenderATextArea_WhenLinesIsMoreThanOne()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Lines, 4));

        Assert.Equal("4", cut.Find("textarea").GetAttribute("rows"));
    }

    [Fact]
    public void Render_ShouldPutInputAttributesOnTheInput_WhenTheyArePassed()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters
            .Add(field => field.InputAttributes, new Dictionary<string, object> { ["autocomplete"] = "name" }));

        Assert.Equal("name", cut.Find("input").GetAttribute("autocomplete"));
    }

    // What the page's polite live region holds, which a screen reader reads out.
    private static IEnumerable<string> Spoken(IRenderedComponent<AnnouncerHost> announcer) =>
        announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent);

    // A name field bound to the model, whose own validation requires a name.
    private static RenderFragment NameField(Person model, bool required = false) => builder =>
    {
        builder.OpenComponent<TbTextField<string>>(0);
        builder.AddAttribute(1, "Value", model.Name);
        builder.AddAttribute(2, "ValueChanged",
            EventCallback.Factory.Create<string>(new object(), (string name) => model.Name = name));
        builder.AddAttribute(3, "ValueExpression", (System.Linq.Expressions.Expression<Func<string>>)(() => model.Name!));
        builder.AddAttribute(4, "Validation", (Func<string?, IEnumerable<string>>)(name =>
            string.IsNullOrEmpty(name) ? ["Enter a name."] : []));
        builder.AddAttribute(5, "Required", required);
        builder.AddAttribute(6, "Label", "Name");
        builder.CloseComponent();
    };

    private static RenderFragment AgeField(Ages ages) => builder =>
    {
        builder.OpenComponent<TbTextField<int>>(0);
        builder.AddAttribute(1, "Label", "Age");
        builder.AddAttribute(2, "Value", ages.Age);
        builder.AddAttribute(3, "ValueExpression", (System.Linq.Expressions.Expression<Func<int>>)(() => ages.Age));
        builder.CloseComponent();
    };

    private sealed class Ages
    {
        public int Age { get; set; }
    }

    // Its rule lives on the model, so only the form's validator knows the message.
    private sealed class Signup
    {
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Enter an email.")]
        public string? Email { get; set; }
    }

    private sealed class Person
    {
        public string? Name { get; set; }
    }

    // A parent that checks the name with a server as it changes, and shows the answer as the field's error.
    private sealed class UsernameForm : ComponentBase
    {
        private string? _name;
        private string? _error;

        [Parameter]
        public Task Check { get; set; } = Task.CompletedTask;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbTextField<string>>(0);
            builder.AddComponentParameter(1, nameof(TbTextField<string>.Value), _name);
            builder.AddComponentParameter(2, nameof(TbTextField<string>.ValueChanged),
                EventCallback.Factory.Create<string>(this, CheckAsync));
            builder.AddComponentParameter(3, nameof(TbTextField<string>.Error), _error);
            builder.CloseComponent();
        }

        private async Task CheckAsync(string name)
        {
            _name = name;
            await Check;
            _error = name == "robin" ? "That username is taken." : null;
        }
    }

    private IRenderedComponent<TbTextField<string>> RenderPassword(TextFieldLabels? labels = null) =>
        Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Password")
            .Add(field => field.Type, TextFieldType.Password).Add(field => field.Revealable, true)
            .Add(field => field.Value, "ridge-42").Add(field => field.Labels, labels ?? new()));

    private IRenderedComponent<TbTextField<string>> RenderCounted(string text, int? maxLength,
        TextFieldLabels? labels = null) =>
        Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Value, text).Add(field => field.ShowCount, true)
            .Add(field => field.MaxLength, maxLength).Add(field => field.Labels, labels ?? new()));
}
