using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears the browser open and close a tag input's suggestions, and ask for them with the input's text when the user
// opens the list without typing, so the public field needn't expose [JSInvokable] methods.
internal sealed class TagInputEvents(Func<Exception, Task> onException, Func<bool, Task> onToggle,
    Func<string, Task> onBrowse) : ScriptListener(onException)
{
    [JSInvokable]
    public Task OnToggle(bool open) => Run(() => onToggle(open));

    [JSInvokable]
    public Task OnBrowse(string text) => Run(() => onBrowse(text));
}
