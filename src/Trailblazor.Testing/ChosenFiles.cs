using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor.Testing;

// bUnit's UploadFiles blocks until the app's change handler ends, so a handler that awaits a dialog would hang the test
// before it could answer; this raises the change itself and returns the handler's task.
internal static class ChosenFiles
{
    public static Task ChooseAsync(IRenderedComponent<InputFile> input, InputFileContent[] files)
    {
        var args = new InputFileChangeEventArgs([.. files.Select(ToBrowserFile)]);
        return input.InvokeAsync(() => input.Instance.OnChange.InvokeAsync(args));
    }

    // InputFileContent's properties are internal, so they're read by reflection, by the names bUnit's UploadFiles uses.
    private static ChosenFile ToBrowserFile(InputFileContent file) => new(Read<string?>(file, "Filename") ?? "",
        Read<DateTimeOffset?>(file, "LastModified") ?? default, Read<long>(file, "Size"),
        Read<string?>(file, "ContentType") ?? "", Read<byte[]>(file, "Content"));

    private static T Read<T>(InputFileContent file, string name) =>
        (T)(typeof(InputFileContent).GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"This version of bUnit's InputFileContent has no {name}."))
        .GetValue(file)!;

    // Behaves as the file bUnit's UploadFiles hands the field, which matches the browser's limit and message.
    private sealed class ChosenFile(string name, DateTimeOffset lastModified, long size, string contentType,
        byte[] content) : IBrowserFile
    {
        public string Name => name;

        public DateTimeOffset LastModified => lastModified;

        public long Size => size;

        public string ContentType => contentType;

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) =>
            size > maxAllowedSize
                ? throw new IOException($"Supplied file with size {size} bytes exceeds the maximum of {maxAllowedSize} "
                    + "bytes.")
                : new MemoryStream(content);
    }
}
