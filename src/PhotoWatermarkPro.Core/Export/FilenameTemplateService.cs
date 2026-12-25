using System.Text.RegularExpressions;
using PhotoWatermarkPro.Core.Models;

namespace PhotoWatermarkPro.Core.Export;

public sealed record ResolvedOutputPath(string FullPath, bool ExistsOnDisk, bool SameAsSource, bool ShouldSkip);

public static partial class FilenameTemplateService
{
    private static readonly char[] InvalidFileChars = Path.GetInvalidFileNameChars();

    public static string BuildBaseName(
        string sourcePath,
        ExportSettings settings,
        int sequenceNumber,
        string extensionWithoutDot,
        int width,
        int height,
        DateTime? timestamp = null)
    {
        var now = timestamp ?? DateTime.Now;
        var originalName = Path.GetFileNameWithoutExtension(sourcePath);
        var template = string.IsNullOrWhiteSpace(settings.FilenameTemplate)
            ? "{prefix}{name}{suffix}"
            : settings.FilenameTemplate;

        var result = template
            .Replace("{name}", originalName, StringComparison.OrdinalIgnoreCase)
            .Replace("{prefix}", settings.Prefix ?? string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("{suffix}", settings.Suffix ?? string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("{date}", now.ToString("yyyyMMdd"), StringComparison.OrdinalIgnoreCase)
            .Replace("{time}", now.ToString("HHmmss"), StringComparison.OrdinalIgnoreCase)
            .Replace("{format}", extensionWithoutDot.ToLowerInvariant(), StringComparison.OrdinalIgnoreCase)
            .Replace("{w}", width.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("{h}", height.ToString(), StringComparison.OrdinalIgnoreCase);

        // Handle {seq} and {seq:000}
        result = SeqTokenRegex().Replace(result, m =>
        {
            var fmt = m.Groups[1].Success ? m.Groups[1].Value : "0";
            return sequenceNumber.ToString(fmt);
        });

        result = SanitizeFileName(result);
        if (string.IsNullOrWhiteSpace(result))
            result = $"{originalName}_watermarked";

        return result;
    }

    public static ResolvedOutputPath ResolveOutputPath(
        string sourcePath,
        string outputDirectory,
        string baseName,
        string extensionWithDot,
        ConflictResolution policy)
    {
        var dir = string.IsNullOrWhiteSpace(outputDirectory)
            ? Path.GetDirectoryName(sourcePath) ?? Environment.CurrentDirectory
            : outputDirectory;

        var fullSource = Path.GetFullPath(sourcePath);
        var candidate = Path.GetFullPath(Path.Combine(dir, baseName + extensionWithDot));
        bool sameAsSource = string.Equals(candidate, fullSource, StringComparison.OrdinalIgnoreCase);

        // Never overwrite original source image silently
        if (sameAsSource && policy != ConflictResolution.Overwrite)
        {
            candidate = Path.GetFullPath(Path.Combine(dir, $"{baseName}_watermarked{extensionWithDot}"));
            sameAsSource = false;
        }

        bool exists = File.Exists(candidate);
        if (!exists)
            return new ResolvedOutputPath(candidate, false, sameAsSource, false);

        switch (policy)
        {
            case ConflictResolution.Skip:
                return new ResolvedOutputPath(candidate, true, sameAsSource, true);

            case ConflictResolution.Overwrite:
                return new ResolvedOutputPath(candidate, true, sameAsSource, false);

            case ConflictResolution.Ask:
                return new ResolvedOutputPath(candidate, true, sameAsSource, false);

            case ConflictResolution.AutoRename:
            default:
                int counter = 1;
                string unique;
                do
                {
                    unique = Path.GetFullPath(Path.Combine(dir, $"{baseName} ({counter}){extensionWithDot}"));
                    counter++;
                } while (File.Exists(unique) && counter < 10000);
                return new ResolvedOutputPath(unique, false, false, false);
        }
    }

    public static string SanitizeFileName(string name)
    {
        var chars = name.Select(c => InvalidFileChars.Contains(c) ? '_' : c).ToArray();
        return new string(chars).Trim().TrimEnd('.');
    }

    [GeneratedRegex(@"\{seq(?::(0+))?\}", RegexOptions.IgnoreCase)]
    private static partial Regex SeqTokenRegex();
}
