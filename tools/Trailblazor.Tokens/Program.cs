using Trailblazor.Tokens;

// Writes the stylesheet's theme tokens as DTCG JSON files into a folder. The library's build runs it:
// dotnet run --project tools/Trailblazor.Tokens -- src/Trailblazor/wwwroot/trailblazor.css <output folder>
if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: <trailblazor.css> <output folder>");
    return 1;
}

try
{
    var files = TokenSets.Write(File.ReadAllText(args[0]));
    Directory.CreateDirectory(args[1]);
    // A set the stylesheet no longer has, such as a removed palette, would otherwise still ship.
    foreach (var stale in Directory.GetFiles(args[1], "tokens*.json"))
    {
        File.Delete(stale);
    }

    foreach (var (name, json) in files)
    {
        File.WriteAllText(Path.Combine(args[1], name), json);
    }

    return 0;
}
catch (Exception exception) when (exception is InvalidOperationException or IOException)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}
