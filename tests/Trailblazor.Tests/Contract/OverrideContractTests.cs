using System.Reflection;

namespace Trailblazor.Tests.Contract;

// C# lets an override of a Task method return a Task<bool>, whose answer the library would never read, so a method an
// app can override returns a ValueTask instead.
public class OverrideContractTests
{
    [Fact]
    public void OverridableMethods_ShouldNotReturnAPlainTask_WhenTheLibraryIsScanned()
    {
        var overridable = typeof(TbButton).Assembly.GetExportedTypes().Where(type => type.IsClass && !type.IsSealed)
            .SelectMany(type => type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance
                | BindingFlags.Public | BindingFlags.NonPublic))
            .Where(method => method is { IsVirtual: true, IsFinal: false }
                and ({ IsPublic: true } or { IsFamily: true } or { IsFamilyOrAssembly: true })
                && method.GetBaseDefinition() == method)
            .ToList();

        Assert.Contains(overridable, method => method.Name == "OnDismissAsync");
        Assert.DoesNotContain(overridable, method => method.ReturnType == typeof(Task));
    }
}
