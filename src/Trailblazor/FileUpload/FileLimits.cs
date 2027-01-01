using System.Globalization;
using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor;

// Which files a field takes, and the words that say why it leaves one out.
internal sealed record FileLimits(string? Accept, long MaxFileSize, int MaxFiles, FileUploadLabels Labels,
    ITbLocalizer Localizer)
{
    public bool RejectAllWhenTooMany { get; init; }

    // kept is the files the choice adds to, or null when it replaces them. saved counts only toward MaxFiles.
    public FileChoice Check(InputFileChangeEventArgs args, IReadOnlyList<IBrowserFile>? kept, int saved = 0)
    {
        var chosen = new List<IBrowserFile>();
        var rejected = new List<string>();
        var (listed, leftOut) = (saved + (kept?.Count ?? 0), 0);
        foreach (var file in args.GetMultipleFiles(args.FileCount))
        {
            if (kept?.Concat(chosen).Any(other => SameFile(other, file)) == true)
            {
                rejected.Add(Say(Labels.AlreadyListed ?? Localizer[TbStrings.FileUploadAlreadyListed], file.Name));
            }
            else if (!Accepts(file))
            {
                rejected.Add(Say(Labels.WrongType ?? Localizer[TbStrings.FileUploadWrongType], file.Name, Accept));
            }
            else if (file.Size > MaxFileSize)
            {
                rejected.Add(Say(Labels.TooLarge ?? Localizer[TbStrings.FileUploadTooLarge], file.Name,
                    SizeText(MaxFileSize)));
            }
            else if (listed + chosen.Count >= MaxFiles)
            {
                leftOut++;
            }
            else
            {
                chosen.Add(file);
            }
        }

        if (leftOut > 0)
        {
            var total = listed + chosen.Count + leftOut;
            if (RejectAllWhenTooMany)
            {
                chosen.Clear();
            }

            rejected.Add(Say((MaxFiles == 1 ? Labels.TooManyOne : Labels.TooMany)
                ?? Localizer.Plural(TbStrings.FileUploadTooMany, MaxFiles), MaxFiles, total));
        }

        var count = Say((chosen.Count == 1 ? Labels.ChosenOne : Labels.Chosen)
            ?? Localizer.Plural(TbStrings.FileUploadChosen, chosen.Count), chosen.Count);
        return new(chosen, rejected, string.Join(" ", [count, .. rejected]));
    }

    public string SizeText(long bytes) => bytes switch
    {
        < 1_000 => SizeText(Labels.Bytes ?? Localizer[TbStrings.FileUploadBytes], bytes),
        < 1_000_000 => SizeText(Labels.Kilobytes ?? Localizer[TbStrings.FileUploadKilobytes], bytes / 1_000d),
        < 1_000_000_000 => SizeText(Labels.Megabytes ?? Localizer[TbStrings.FileUploadMegabytes], bytes / 1_000_000d),
        _ => SizeText(Labels.Gigabytes ?? Localizer[TbStrings.FileUploadGigabytes], bytes / 1_000_000_000d),
    };

    private static string SizeText(string template, double amount) =>
        Say(template, amount.ToString("0.#", CultureInfo.CurrentCulture));

    private static string Say(string template, params object?[] values) =>
        string.Format(CultureInfo.CurrentCulture, template, values);

    private static bool SameFile(IBrowserFile one, IBrowserFile other) => one.Name == other.Name
        && one.Size == other.Size && one.LastModified == other.LastModified;

    // An accept list names extensions such as .pdf, types such as application/pdf, or families such as image/*.
    private bool Accepts(IBrowserFile file) => string.IsNullOrWhiteSpace(Accept) || Accept
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Any(type => type.StartsWith('.') ? file.Name.EndsWith(type, StringComparison.OrdinalIgnoreCase)
            : type.EndsWith("/*", StringComparison.Ordinal)
                ? file.ContentType.StartsWith(type[..^1], StringComparison.OrdinalIgnoreCase)
                : string.Equals(file.ContentType, type, StringComparison.OrdinalIgnoreCase));
}
