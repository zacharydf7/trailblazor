using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears the reader near the top of the messages, so the public chat needn't expose [JSInvokable] methods.
internal sealed class ChatEvents(Func<Exception, Task> onException, string feedId, Func<Task> onLoadOlder)
    : ScriptListener(onException)
{
    // The id of the chat's feed, by which the bUnit driver finds these events.
    public string FeedId => feedId;

    [JSInvokable]
    public Task OnLoadOlder() => Run(onLoadOlder);
}
