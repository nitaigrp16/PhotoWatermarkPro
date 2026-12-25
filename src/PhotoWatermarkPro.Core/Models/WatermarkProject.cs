namespace PhotoWatermarkPro.Core.Models;

public sealed class WatermarkProject
{
    public const int CurrentFormatVersion = 1;

    public int FormatVersion { get; set; } = CurrentFormatVersion;
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "Untitled Project";
    public string ProjectFilePath { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;

    public List<string> SourceImagePaths { get; set; } = new();
    public string ActiveImagePath { get; set; } = string.Empty;
    public List<WatermarkLayer> Layers { get; set; } = new();
    public ImageAdjustments Adjustments { get; set; } = new();
    public ExportSettings ExportSettings { get; set; } = new();
    public string? AppliedTemplateId { get; set; }
    public string? AppliedTemplateName { get; set; }
    public List<string> MissingFiles { get; set; } = new();
}
