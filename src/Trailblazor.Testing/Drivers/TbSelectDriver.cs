using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbSelect</c> or <c>TbMultiSelect</c>, found by its label.</summary>
public sealed class TbSelectDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbSelectDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
        : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The options' names, in order, leaving out a static select's placeholder, the extra option it adds to
    /// keep a value that matches no option, and the message an empty list shows. An option with content of its own is
    /// named by its <c>Text</c>. After <see cref="SearchAsync"/>, it leaves out the options the box hides.</summary>
    public IReadOnlyList<string> Options => ShownOptions().Select(Choices.NameOf).ToList();

    /// <summary>The option with this name, whether it's disabled and chosen, and the group it's in. Throws if no option
    /// or more than one option has this name.</summary>
    public OptionInfo Option(string name) => Choices.Describe(OptionElements(), name);

    /// <summary>The name of the select's value, as a screen reader hears it, or null while it shows its placeholder. A
    /// multiple select's chosen options are joined with ", ", ending with the count of those <c>MaxShown</c> leaves
    /// out.</summary>
    public string? Text
    {
        get
        {
            var control = _find();
            var shown = control.TagName == "SELECT" ? control.QuerySelectorAll("option[selected]:not([value='']):not([hidden])")
                : control.QuerySelectorAll("[data-part=value], [data-part=chip], [data-part=more]");
            var texts = shown.Select(Choices.NameOf).ToList();
            return texts.Count > 0 ? string.Join(", ", texts) : null;
        }
    }

    /// <summary>Chooses the options with these names, as clicking them does: the one option of a select, or each one
    /// not yet chosen in a multiple select, keeping what is already chosen. On a static page the select is a native
    /// one that posts with its form, so this throws, as it does for a disabled or read-only select, or a disabled
    /// option. As in a browser, the list is opened before each option if it's closed, so the app's
    /// <c>OpenChanged</c> runs. A multiple select's list that was open before the call stays open; otherwise the
    /// list is closed once they're chosen.</summary>
    public async Task ChooseAsync(params string[] options) => await SetChosenAsync(options, choose: true);

    /// <summary>The names of the selected options, in order. A list of more than 100 options shows only those in
    /// view, so for one that long this throws; read <see cref="Text"/> instead. It leaves out a chosen value that no
    /// option has and, with a <c>Search</c>, those not in the current results; <see cref="Text"/> names them.</summary>
    public IReadOnlyList<string> Selected
    {
        get
        {
            var control = _find();
            if (_findAll($"[id='{control.GetAttribute("aria-controls")}'][data-count], "
                    + $"[id='{control.GetAttribute("aria-controls")}'] [data-count]").Count > 0)
            {
                throw new InvalidOperationException(
                    "The list shows only the options in view, so their names can't all be read; read Text instead.");
            }

            // A multiple select's Select all row is an option, but it chooses the others rather than itself.
            return OptionElements().Where(option => !option.Matches("[data-part=select-all]")
                    && (option.GetAttribute("aria-selected") == "true" || option.HasAttribute("selected")))
                .Select(Choices.NameOf).ToList();
        }
    }

    /// <summary>Waits until the selected options are these, in order, as <see cref="Selected"/> reads them, such as
    /// when the app chooses them once a load has finished. Throws once bUnit's wait times out, naming the options last
    /// read.</summary>
    public Task ExpectSelectedAsync(params string[] options) => Retry.UntilAsync(_scripts, () => Selected,
        selected => selected.SequenceEqual(options), "the selected options", Retry.Quoted(options), Retry.Quoted);

    /// <summary>Unchooses the options with these names in a multiple select, as clicking them again does, leaving the
    /// others chosen. A select that takes one option throws; clear it with <see cref="ClearAsync"/>. On a static page,
    /// or when the select or the option is disabled, or the select is read-only, this throws too, as
    /// <see cref="ChooseAsync"/> does. Otherwise it opens and closes the list around the options the same way.
    /// </summary>
    public async Task UnchooseAsync(params string[] options) => await SetChosenAsync(options, choose: false);

    /// <summary>Types the text in the box above the list, as a user does, opening the list first, and waits for the
    /// options: the results of a <c>TbMultiSelect</c>'s <c>Search</c>, or with <c>NewItem</c> the option that adds
    /// the text. Without a <c>Search</c>, the box narrows the options to those whose text or keywords hold what
    /// was typed, ignoring case and accents, as the browser does, so <see cref="Options"/> and
    /// <see cref="ChooseAsync"/> see only those until the list closes. Choose one of them next with
    /// <see cref="ChooseAsync"/>, which keeps the list as it is. A select with no box throws.</summary>
    public async Task SearchAsync(string text)
    {
        await OpenAsync();
        // The box sits in the popup the combobox controls, beside the listbox.
        var popup = $"[id='{_find().GetAttribute("aria-controls")}']";
        var filter = _findAll($"{popup} [data-part=filter]").FirstOrDefault() ?? throw new InvalidOperationException(
            "This select has no box to type in; give it Filterable, or a Search or NewItem on a multiple select.");
        var searches = _findAll($"{popup} [role=listbox][data-search]").Count > 0;
        if (!searches)
        {
            _scripts.Typed[_find().Id!] = text.Trim();
        }

        if (_findAll($"{popup} [role=listbox][data-results-for]").Count > 0)
        {
            await filter.InputAsync(new ChangeEventArgs { Value = text });
        }

        if (!searches && IsVirtualized())
        {
            // A long list is filtered on the server, so pass it what was typed, as the browser does.
            var toggle = _scripts.Select(_find().Id);
            await _scripts.InvokeAsync(() => toggle.OnFilter(text.Trim()));
        }
    }

    /// <summary>Types the text in the box above a <c>TbMultiSelect</c>'s list, as <see cref="SearchAsync"/> does, and
    /// chooses the option that adds it as a new value through the select's <c>NewItem</c>, then closes the list. It
    /// throws when the list offers no such option, as when the select has no <c>NewItem</c> or an option already has
    /// that text, and when the option is disabled, as at <c>MaxSelected</c>.</summary>
    public async Task AddAsync(string text)
    {
        await SearchAsync(text);
        var add = _findAll($"[id='{_find().GetAttribute("aria-controls")}'] [data-part=add]").SingleOrDefault()
            ?? throw new InvalidOperationException($"The list offers no option to add \"{text}\": give the select a "
                + "NewItem, and check that no option has that text already.");
        if (Choices.IsDisabled(add))
        {
            throw new InvalidOperationException($"The option that adds \"{text}\" is disabled.");
        }

        await add.ClickAsync(new MouseEventArgs { Detail = 1 });
        if (StillOpen())
        {
            await CloseAsync();
        }
    }

    /// <summary>Whether the select's list is open.</summary>
    public bool IsOpen => _find().HasAttribute("data-open");

    /// <summary>Opens the select's list, as pressing Down on it does, and the app's <c>OpenChanged</c> runs. An open
    /// list is left as it is. A statically rendered, disabled or read-only select throws, since its list can't open.
    /// </summary>
    public async Task OpenAsync() => await SetOpenAsync(true);

    /// <summary>Closes the select's list, as pressing Escape does, and the app's <c>OpenChanged</c> runs. A closed list
    /// is left as it is.</summary>
    public async Task CloseAsync() => await SetOpenAsync(false);

    /// <summary>Clears the select with its clear button, as a user does. A select that isn't <c>Clearable</c>, or has
    /// nothing chosen, shows no clear button, so this throws, as it does on a static page or for a disabled select.
    /// </summary>
    public async Task ClearAsync()
    {
        var control = _find();
        Choices.ThrowIfStaticOrDisabled(control);
        var clear = control.Closest(".tb-field")?.QuerySelector("[data-part=clear]")
            ?? throw new InvalidOperationException(
                "The select shows no clear button; make it Clearable, and choose an option first.");
        await clear.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private async Task SetChosenAsync(string[] options, bool choose)
    {
        Choices.ThrowIfStaticOrDisabled(_find());
        var keepOpen = IsOpen && Choosable().Multiple;
        SelectToggle? closing = null;
        await Choices.SetChosenAsync(Choosable, options, choose, async () =>
        {
            await OpenAsync();
            // A single select closes with the choice, and reports the close even when the choice removes the select.
            closing = Choosable().Multiple ? null : _scripts.Select(_find().Id);
        });
        if (closing is not null && ShownId() != closing.ComboboxId)
        {
            await _scripts.InvokeAsync(() => closing.OnToggle(false));
        }
        else if (!keepOpen && StillOpen())
        {
            await CloseAsync();
        }
    }

    private bool StillOpen() => ShownId() is not null && IsOpen;

    // The app can take the select away once it has the choice, as a grid's cell editor does, or show another instead.
    private string? ShownId()
    {
        try
        {
            return _find().Id;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private async Task SetOpenAsync(bool open)
    {
        var control = _find();
        if (open && control.TagName == "SELECT")
        {
            throw new InvalidOperationException("On a static page this field renders as a native select, which posts "
                + "with its form; render it on an interactive page to open its list.");
        }

        if (open && (Choices.IsDisabled(control) || control.GetAttribute("aria-readonly") == "true"))
        {
            throw new InvalidOperationException("This select is disabled or read-only, so its list can't open.");
        }

        if (!control.HasAttribute("data-open"))
        {
            await ForgetTypedAsync(control.Id!);
        }

        if (control.HasAttribute("data-open") == open)
        {
            return;
        }

        // A select that attaches on first use does so when it gets focus.
        if (control.HasAttribute("data-attach-on-use"))
        {
            await control.FocusAsync(new FocusEventArgs());
        }

        var toggle = _scripts.Select(_find().Id);
        await _scripts.InvokeAsync(() => toggle.OnToggle(open));
        if (!open)
        {
            await ForgetTypedAsync(control.Id!);
        }
    }

    // The browser empties the box whenever the list closes, even when the app closes it, which shows every option
    // again.
    private async Task ForgetTypedAsync(string id)
    {
        if (_scripts.Typed.Remove(id, out var typed) && typed != "" && IsVirtualized())
        {
            var toggle = _scripts.Select(id);
            await _scripts.InvokeAsync(() => toggle.OnFilter(""));
        }
    }

    private (IEnumerable<IElement> Options, bool Multiple) Choosable()
    {
        var control = _find();
        Choices.ThrowIfStaticOrDisabled(control);
        // A filterable select points to the dialog that holds its filter and listbox.
        var controls = control.GetAttribute("aria-controls");
        return (ShownOptions(), _findAll($"[id='{controls}'][aria-multiselectable=true], "
            + $"[id='{controls}'] [aria-multiselectable=true]").Count > 0);
    }

    private bool IsVirtualized()
    {
        var controls = _find().GetAttribute("aria-controls");
        return _findAll($"[id='{controls}'][data-count], [id='{controls}'] [data-count]").Count > 0;
    }

    // As the browser's filter does, keep a long list's options (the server filtered them) and the "Add" option, and
    // hide "Select all" while anything is typed.
    private IEnumerable<IElement> ShownOptions()
    {
        var control = _find();
        if (!IsOpen || !_scripts.Typed.TryGetValue(control.Id!, out var typed) || typed == "")
        {
            return OptionElements();
        }

        return OptionElements().Where(option => option.HasAttribute("data-index")
            || option.GetAttribute("data-part") == "add" || (option.GetAttribute("data-part") != "select-all"
                && TextFold.Contains($"{TextOf(option)}\n{option.GetAttribute("data-keywords")}", typed)));
    }

    // The text the browser's filter reads, which leaves out the reason an option is off.
    private static string TextOf(IElement option) => option.GetAttribute("data-text") is { Length: > 0 } text ? text
        : string.Concat(option.ChildNodes.Where(node => node is not IComment
            && (node as IElement)?.GetAttribute("data-part") != "reason").Select(node => node.TextContent));

    private IEnumerable<IElement> OptionElements()
    {
        var control = _find();
        return control.TagName == "SELECT"
            ? control.QuerySelectorAll("option:not([value='']):not([data-unmatched]):not([data-part=status])")
            : _findAll($"[id='{control.GetAttribute("aria-controls")}'] [role=option]");
    }
}
