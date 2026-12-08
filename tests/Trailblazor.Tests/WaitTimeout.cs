using System.Runtime.CompilerServices;
using Bunit;

namespace Trailblazor.Tests;

// bUnit waits for a second, which a busy CI machine can take to finish an example's short load.
internal static class WaitTimeout
{
    [ModuleInitializer]
    internal static void Raise() => BunitContext.DefaultWaitTimeout = TimeSpan.FromSeconds(3);
}
