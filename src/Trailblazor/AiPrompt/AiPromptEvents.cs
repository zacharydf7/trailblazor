using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears an inline AI prompt's script close it: Escape while nothing streams, a press outside it, or focus leaving it.
internal sealed class AiPromptEvents(Func<Exception, Task> onException, Action onClose) : ScriptListener(onException)
{
    [JSInvokable]
    public Task OnClose() => Run(onClose);
}
