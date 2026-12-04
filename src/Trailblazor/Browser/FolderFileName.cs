namespace Trailblazor;

// The browser takes only a plain file name in a folder, so a path or an empty name is refused before it's asked.
internal static class FolderFileName
{
    public static void Check(string fileName)
    {
        if (fileName is "" or "." or ".." || fileName.IndexOfAny(['/', '\\']) >= 0)
        {
            throw new ArgumentException($"\"{fileName}\" isn't a file name a folder can hold.", nameof(fileName));
        }
    }
}
