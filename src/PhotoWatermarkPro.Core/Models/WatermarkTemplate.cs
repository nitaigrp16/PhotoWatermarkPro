namespace PhotoWatermarkPro.Core.Models;

public sealed class WatermarkTemplate
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "Untitled Template";
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "Custom";
    public bool IsBuiltIn { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
    public List<WatermarkLayer> Layers { get; set; } = new();
    public ExportSettings? DefaultExportSettings { get; set; }

    public WatermarkTemplate Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        Id = Id,
        Name = Name,
        Description = Description,
        Category = Category,
        IsBuiltIn = false,
        CreatedUtc = DateTime.UtcNow,
        ModifiedUtc = DateTime.UtcNow,
        Layers = Layers.Select(l => l.Clone()).ToList(),
        DefaultExportSettings = DefaultExportSettings?.Clone()
    };
}
