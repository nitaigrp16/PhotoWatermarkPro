using System.Text.Json;
using PhotoWatermarkPro.Core.Models;

namespace PhotoWatermarkPro.Core.Projects;

public interface IProjectService
{
    void Save(WatermarkProject project, string filePath);
    WatermarkProject Load(string filePath);
}

public sealed class ProjectService : IProjectService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public void Save(WatermarkProject project, string filePath)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Project file path cannot be empty.", nameof(filePath));

        project.FormatVersion = WatermarkProject.CurrentFormatVersion;
        project.ModifiedUtc = DateTime.UtcNow;
        project.ProjectFilePath = filePath;

        var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);

        var temp = filePath + ".tmp";
        var json = JsonSerializer.Serialize(project, JsonOpts);
        File.WriteAllText(temp, json);
        File.Move(temp, filePath, overwrite: true);
    }

    public WatermarkProject Load(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException("Project file not found.", filePath);

        var json = File.ReadAllText(filePath);
        WatermarkProject? project;
        try
        {
            project = JsonSerializer.Deserialize<WatermarkProject>(json, JsonOpts);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Corrupted project file: {ex.Message}", ex);
        }

        if (project is null || project.FormatVersion <= 0 || project.FormatVersion > WatermarkProject.CurrentFormatVersion)
            throw new InvalidDataException("Unsupported or invalid Photo Watermark Pro project format.");

        project.ProjectFilePath = filePath;
        project.MissingFiles = new List<string>();

        foreach (var src in project.SourceImagePaths)
        {
            if (!File.Exists(src) && !project.MissingFiles.Contains(src))
                project.MissingFiles.Add(src);
        }
        if (!string.IsNullOrWhiteSpace(project.ActiveImagePath) &&
            !File.Exists(project.ActiveImagePath) &&
            !project.MissingFiles.Contains(project.ActiveImagePath))
        {
            project.MissingFiles.Add(project.ActiveImagePath);
        }

        foreach (var layer in project.Layers)
        {
            if (layer.Type != WatermarkLayerType.Text &&
                !string.IsNullOrWhiteSpace(layer.ImagePath) &&
                !File.Exists(layer.ImagePath) &&
                !project.MissingFiles.Contains(layer.ImagePath))
            {
                project.MissingFiles.Add(layer.ImagePath);
            }
        }

        return project;
    }
}
