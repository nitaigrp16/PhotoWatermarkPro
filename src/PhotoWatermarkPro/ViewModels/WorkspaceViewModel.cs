using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhotoWatermarkPro.Core.Export;
using PhotoWatermarkPro.Core.History;
using PhotoWatermarkPro.Core.ImageProcessing;
using PhotoWatermarkPro.Core.Metadata;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.Projects;
using PhotoWatermarkPro.Core.Services;
using PhotoWatermarkPro.Core.WatermarkEngine;
using PhotoWatermarkPro.Services;
using SkiaSharp;

namespace PhotoWatermarkPro.ViewModels;

public sealed class WorkspaceSnapshot
{
    public List<WatermarkLayer> Layers { get; set; } = new();
    public ImageAdjustments Adjustments { get; set; } = new();
    public string? SelectedLayerId { get; set; }
}

/// <summary>
/// Shared studio editor ViewModel used across Watermark Editor, Text, Logo, Image,
/// Repeating, and Image Preview screens. Uses the exact same WatermarkEngine pipeline
/// for live preview and final export.
/// </summary>
public partial class WorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly IImageCodecService _codecService;
    private readonly IMetadataService _metadataService;
    private readonly IWatermarkEngine _watermarkEngine;
    private readonly IExportService _exportService;
    private readonly IProjectService _projectService;
    private readonly ISettingsService _settingsService;
    private readonly IFontService _fontService;
    private readonly IDialogService _dialogService;
    private readonly UndoRedoManager<WorkspaceSnapshot> _undoRedo;

    private SKBitmap? _originalPreviewBitmap;
    private CancellationTokenSource? _renderCts;
    private bool _suppressUndoRecord;
    private bool _isSampleCanvas = true;

    public ObservableCollection<WatermarkLayer> Layers { get; } = new();
    public ObservableCollection<string> InstalledFonts { get; } = new();
    public ObservableCollection<ImageMetadataEntry> MetadataEntries { get; } = new();

    public Array PositionPresets => Enum.GetValues<PositionPreset>();
    public Array PatternModes => Enum.GetValues<RepeatingPatternMode>();
    public Array TextAlignModes => Enum.GetValues<TextAlignMode>();
    public Array ExportFormats => Enum.GetValues<ExportImageFormat>();
    public Array MetadataPolicies => Enum.GetValues<MetadataPolicy>();
    public Array ConflictResolutions => Enum.GetValues<ConflictResolution>();
    public Array ResizeModes => Enum.GetValues<PhotoWatermarkPro.Core.Models.ResizeMode>();

    [ObservableProperty] private string _activeImagePath = string.Empty;
    [ObservableProperty] private string _activeImageName = "Sample Preview Canvas";
    [ObservableProperty] private ImageInfo _activeImageInfo = new() { Width = 1280, Height = 800, Format = SupportedImageFormat.Png };
    [ObservableProperty] private BitmapSource? _originalImageSource;
    [ObservableProperty] private BitmapSource? _watermarkedImageSource;
    [ObservableProperty] private IReadOnlyList<LayerBounds>? _layerBoundsList;
    [ObservableProperty] private WatermarkLayer? _selectedLayer;
    [ObservableProperty] private string? _selectedLayerId;
    [ObservableProperty] private ImageAdjustments _adjustments = new();
    [ObservableProperty] private ExportSettings _exportSettings = new();
    [ObservableProperty] private PreviewComparisonMode _comparisonMode = PreviewComparisonMode.BeforeAfterSlider;
    [ObservableProperty] private double _splitFraction = 0.5;
    [ObservableProperty] private double _previewZoom = 1.0;
    [ObservableProperty] private bool _isFitMode = true;
    [ObservableProperty] private bool _showGuides = true;
    [ObservableProperty] private bool _snapToGuides = true;
    [ObservableProperty] private string _appliedTemplateName = "Default";
    [ObservableProperty] private string? _currentProjectPath;
    [ObservableProperty] private string _estimatedSizeDisplay = "—";
    [ObservableProperty] private string _lastExportSizeDisplay = "—";
    [ObservableProperty] private string _outputDimensionsDisplay = "1280 × 800 px";
    [ObservableProperty] private string _metadataWarningText = string.Empty;
    [ObservableProperty] private string _statusMessage = "Ready — Import an image or drag a watermark on the canvas.";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _canUndo;
    [ObservableProperty] private bool _canRedo;
    [ObservableProperty] private bool _hasSelectedLayer;
    [ObservableProperty] private bool _isUsingSampleCanvas = true;

    public event EventHandler<string>? ToastRequested;
    public event EventHandler? ExportCompleted;

    // Convenience proxy properties for smooth two-way XAML binding on SelectedLayer
    public string SelectedText
    {
        get => SelectedLayer?.Text ?? string.Empty;
        set { if (SelectedLayer is not null) { SelectedLayer.Text = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public string SelectedFontFamily
    {
        get => SelectedLayer?.FontFamily ?? "Segoe UI";
        set { if (SelectedLayer is not null) { SelectedLayer.FontFamily = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public double SelectedFontSize
    {
        get => SelectedLayer?.FontSize ?? 44;
        set { if (SelectedLayer is not null) { SelectedLayer.FontSize = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public bool SelectedIsBold
    {
        get => SelectedLayer?.IsBold ?? true;
        set { if (SelectedLayer is not null) { SelectedLayer.IsBold = value; SelectedLayer.FontWeight = value ? 700 : 400; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public bool SelectedIsItalic
    {
        get => SelectedLayer?.IsItalic ?? false;
        set { if (SelectedLayer is not null) { SelectedLayer.IsItalic = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public bool SelectedIsUnderline
    {
        get => SelectedLayer?.IsUnderline ?? false;
        set { if (SelectedLayer is not null) { SelectedLayer.IsUnderline = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public string SelectedTextColorHex
    {
        get => SelectedLayer?.TextColorHex ?? "#FFFFFFFF";
        set { if (SelectedLayer is not null) { SelectedLayer.TextColorHex = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedOpacity
    {
        get => SelectedLayer?.Opacity ?? 0.85;
        set { if (SelectedLayer is not null) { SelectedLayer.Opacity = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedRotation
    {
        get => SelectedLayer?.RotationDegrees ?? 0;
        set { if (SelectedLayer is not null) { SelectedLayer.RotationDegrees = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedLetterSpacing
    {
        get => SelectedLayer?.LetterSpacing ?? 0;
        set { if (SelectedLayer is not null) { SelectedLayer.LetterSpacing = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedLineSpacing
    {
        get => SelectedLayer?.LineSpacing ?? 1.25;
        set { if (SelectedLayer is not null) { SelectedLayer.LineSpacing = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public TextAlignMode SelectedTextAlign
    {
        get => SelectedLayer?.TextAlignment ?? TextAlignMode.Center;
        set { if (SelectedLayer is not null) { SelectedLayer.TextAlignment = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public bool SelectedUseGradient
    {
        get => SelectedLayer?.UseGradient ?? false;
        set { if (SelectedLayer is not null) { SelectedLayer.UseGradient = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public string SelectedGradientStartHex
    {
        get => SelectedLayer?.GradientStartHex ?? "#FFFFFFFF";
        set { if (SelectedLayer is not null) { SelectedLayer.GradientStartHex = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public string SelectedGradientEndHex
    {
        get => SelectedLayer?.GradientEndHex ?? "#FFFFC815";
        set { if (SelectedLayer is not null) { SelectedLayer.GradientEndHex = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public bool SelectedEnableShadow
    {
        get => SelectedLayer?.EnableShadow ?? false;
        set { if (SelectedLayer is not null) { SelectedLayer.EnableShadow = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public double SelectedShadowBlur
    {
        get => SelectedLayer?.ShadowBlur ?? 5;
        set { if (SelectedLayer is not null) { SelectedLayer.ShadowBlur = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public bool SelectedEnableStroke
    {
        get => SelectedLayer?.EnableStroke ?? false;
        set { if (SelectedLayer is not null) { SelectedLayer.EnableStroke = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public string SelectedStrokeColorHex
    {
        get => SelectedLayer?.StrokeColorHex ?? "#CC000000";
        set { if (SelectedLayer is not null) { SelectedLayer.StrokeColorHex = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedStrokeWidth
    {
        get => SelectedLayer?.StrokeWidth ?? 2.0;
        set { if (SelectedLayer is not null) { SelectedLayer.StrokeWidth = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public bool SelectedEnableBackground
    {
        get => SelectedLayer?.EnableBackground ?? false;
        set { if (SelectedLayer is not null) { SelectedLayer.EnableBackground = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public string SelectedBackgroundColorHex
    {
        get => SelectedLayer?.BackgroundColorHex ?? "#CC0B192E";
        set { if (SelectedLayer is not null) { SelectedLayer.BackgroundColorHex = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedBackgroundOpacity
    {
        get => SelectedLayer?.BackgroundOpacity ?? 0.7;
        set { if (SelectedLayer is not null) { SelectedLayer.BackgroundOpacity = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedBackgroundCornerRadius
    {
        get => SelectedLayer?.BackgroundCornerRadius ?? 10;
        set { if (SelectedLayer is not null) { SelectedLayer.BackgroundCornerRadius = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedBackgroundPaddingX
    {
        get => SelectedLayer?.BackgroundPaddingX ?? 18;
        set { if (SelectedLayer is not null) { SelectedLayer.BackgroundPaddingX = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public bool SelectedEnableBorder
    {
        get => SelectedLayer?.EnableBorder ?? false;
        set { if (SelectedLayer is not null) { SelectedLayer.EnableBorder = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public string SelectedBorderColorHex
    {
        get => SelectedLayer?.BorderColorHex ?? "#FFFFFFFF";
        set { if (SelectedLayer is not null) { SelectedLayer.BorderColorHex = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedBorderWidth
    {
        get => SelectedLayer?.BorderWidth ?? 2.0;
        set { if (SelectedLayer is not null) { SelectedLayer.BorderWidth = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public string SelectedImagePath
    {
        get => SelectedLayer?.ImagePath ?? string.Empty;
        set { if (SelectedLayer is not null) { SelectedLayer.ImagePath = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public double SelectedScalePercent
    {
        get => SelectedLayer?.ScalePercent ?? 22;
        set { if (SelectedLayer is not null) { SelectedLayer.ScalePercent = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public bool SelectedMaintainAspect
    {
        get => SelectedLayer?.MaintainAspectRatio ?? true;
        set { if (SelectedLayer is not null) { SelectedLayer.MaintainAspectRatio = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public bool SelectedEnableLogoOutline
    {
        get => SelectedLayer?.EnableLogoOutline ?? false;
        set { if (SelectedLayer is not null) { SelectedLayer.EnableLogoOutline = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public PositionPreset SelectedPositionPreset
    {
        get => SelectedLayer?.PositionPreset ?? PositionPreset.BottomRight;
        set { if (SelectedLayer is not null) { SelectedLayer.PositionPreset = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public double SelectedCustomX
    {
        get => SelectedLayer?.CustomX ?? 0.5;
        set { if (SelectedLayer is not null) { SelectedLayer.CustomX = value; SelectedLayer.PositionPreset = PositionPreset.Custom; OnPropertyChanged(); OnPropertyChanged(nameof(SelectedPositionPreset)); ScheduleRender(); } }
    }
    public double SelectedCustomY
    {
        get => SelectedLayer?.CustomY ?? 0.5;
        set { if (SelectedLayer is not null) { SelectedLayer.CustomY = value; SelectedLayer.PositionPreset = PositionPreset.Custom; OnPropertyChanged(); OnPropertyChanged(nameof(SelectedPositionPreset)); ScheduleRender(); } }
    }
    public double SelectedOffsetX
    {
        get => SelectedLayer?.OffsetX ?? 0;
        set { if (SelectedLayer is not null) { SelectedLayer.OffsetX = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedOffsetY
    {
        get => SelectedLayer?.OffsetY ?? 0;
        set { if (SelectedLayer is not null) { SelectedLayer.OffsetY = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedMarginPercent
    {
        get => SelectedLayer?.MarginPercent ?? 4.0;
        set { if (SelectedLayer is not null) { SelectedLayer.MarginPercent = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public RepeatingPatternMode SelectedPatternMode
    {
        get => SelectedLayer?.PatternMode ?? RepeatingPatternMode.None;
        set { if (SelectedLayer is not null) { SelectedLayer.PatternMode = value; OnPropertyChanged(); CommitChangeAndRender(); } }
    }
    public double SelectedPatternAngle
    {
        get => SelectedLayer?.PatternAngleDegrees ?? -30;
        set { if (SelectedLayer is not null) { SelectedLayer.PatternAngleDegrees = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedTileSpacingX
    {
        get => SelectedLayer?.TileSpacingX ?? 24;
        set { if (SelectedLayer is not null) { SelectedLayer.TileSpacingX = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedTileSpacingY
    {
        get => SelectedLayer?.TileSpacingY ?? 18;
        set { if (SelectedLayer is not null) { SelectedLayer.TileSpacingY = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedPatternDensity
    {
        get => SelectedLayer?.PatternDensity ?? 1.0;
        set { if (SelectedLayer is not null) { SelectedLayer.PatternDensity = value; OnPropertyChanged(); ScheduleRender(); } }
    }
    public double SelectedPatternOffsetX
    {
        get => SelectedLayer?.PatternOffsetX ?? 0.5;
        set { if (SelectedLayer is not null) { SelectedLayer.PatternOffsetX = value; OnPropertyChanged(); ScheduleRender(); } }
    }

    public WorkspaceViewModel(
        IImageCodecService codecService,
        IMetadataService metadataService,
        IWatermarkEngine watermarkEngine,
        IExportService exportService,
        IProjectService projectService,
        ISettingsService settingsService,
        IFontService fontService,
        IDialogService dialogService)
    {
        _codecService = codecService;
        _metadataService = metadataService;
        _watermarkEngine = watermarkEngine;
        _exportService = exportService;
        _projectService = projectService;
        _settingsService = settingsService;
        _fontService = fontService;
        _dialogService = dialogService;
        _undoRedo = new UndoRedoManager<WorkspaceSnapshot>(_settingsService.Current.UndoHistoryLimit);
        _undoRedo.StateChanged += (_, _) =>
        {
            CanUndo = _undoRedo.CanUndo;
            CanRedo = _undoRedo.CanRedo;
        };

        foreach (var font in _fontService.GetInstalledFontFamilies())
            InstalledFonts.Add(font);

        ExportSettings = new ExportSettings
        {
            OutputFormat = _settingsService.Current.DefaultOutputFormat,
            JpegQuality = _settingsService.Current.DefaultJpegQuality,
            OutputDirectory = _settingsService.Current.DefaultOutputDirectory,
            MetadataPolicy = _settingsService.Current.DefaultMetadataPolicy,
            PreserveColorProfile = _settingsService.Current.PreserveColorProfile
        };
        ShowGuides = _settingsService.Current.ShowAlignmentGuides;
        SnapToGuides = _settingsService.Current.SnapToGuides;
        UpdateMetadataWarning();

        // Start with a clean sample preview canvas + default text watermark layer
        _originalPreviewBitmap = SkiaToWpfConverter.CreateSampleCanvas();
        OriginalImageSource = SkiaToWpfConverter.ToBitmapSource(_originalPreviewBitmap);

        var defaultLayer = WatermarkLayer.CreateDefaultText("© NitaiStudio");
        defaultLayer.FontFamily = _fontService.IsFontInstalled(_settingsService.Current.DefaultFontFamily)
            ? _settingsService.Current.DefaultFontFamily
            : (InstalledFonts.FirstOrDefault() ?? "Segoe UI");
        defaultLayer.Opacity = _settingsService.Current.DefaultOpacity;
        defaultLayer.PositionPreset = _settingsService.Current.DefaultPosition;

        Layers.Add(defaultLayer);
        SelectLayerInternal(defaultLayer);
        _undoRedo.Initialize(CaptureSnapshot());
        _ = RenderPreviewAsync();
    }

    partial void OnSelectedLayerChanged(WatermarkLayer? value)
    {
        SelectedLayerId = value?.Id;
        HasSelectedLayer = value is not null;
        RaiseAllSelectedLayerProxies();
    }

    [RelayCommand]
    public void ImportImage()
    {
        var files = _dialogService.PickImageFiles(multiSelect: false);
        if (files.Length > 0) LoadImageFile(files[0]);
    }

    public void LoadImageFile(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                _dialogService.ShowError("Missing File", ErrorCatalog.Get(AppErrorCode.MissingSourceFile, filePath).Message);
                return;
            }

            var fmt = MetadataService.DetectFormat(filePath);
            if (fmt == SupportedImageFormat.Unknown)
            {
                var err = ErrorCatalog.Get(AppErrorCode.UnsupportedFormat, Path.GetExtension(filePath));
                _dialogService.ShowError(err.Title, $"{err.Message}\n\n{err.RecoverySuggestion}");
                return;
            }

            var info = _metadataService.InspectImage(filePath);
            double mp = info.Width * (double)info.Height / 1_000_000.0;
            if (mp > _settingsService.Current.MaxImageMegapixels)
            {
                var proceed = _dialogService.Confirm("Large Image Notice",
                    $"This image is {mp:0.1} MP ({info.DimensionsDisplay}). Preview will use a safe downscaled buffer; full resolution is preserved on export. Continue?");
                if (!proceed) return;
            }

            var loaded = _codecService.LoadImageNormalized(filePath, maxDimension: 1800);
            _originalPreviewBitmap?.Dispose();
            _originalPreviewBitmap = loaded;
            _isSampleCanvas = false;
            IsUsingSampleCanvas = false;
            ActiveImagePath = filePath;
            ActiveImageName = Path.GetFileName(filePath);
            ActiveImageInfo = info;

            MetadataEntries.Clear();
            foreach (var entry in info.Entries) MetadataEntries.Add(entry);

            OriginalImageSource = SkiaToWpfConverter.ToBitmapSource(_originalPreviewBitmap);
            Adjustments.Reset();
            OnPropertyChanged(nameof(Adjustments));
            _settingsService.AddRecentFile(filePath);
            StatusMessage = $"Loaded {ActiveImageName} ({info.DimensionsDisplay}, {info.FormatDisplay}, {info.FileSizeDisplay})";
            _ = RenderPreviewAsync();
        }
        catch (Exception ex)
        {
            var err = ErrorCatalog.ClassifyException(ex, Path.GetFileName(filePath));
            _dialogService.ShowError(err.Title, $"{err.Message}\n\n{err.RecoverySuggestion}");
        }
    }

    [RelayCommand]
    public void AddTextLayer()
    {
        var layer = WatermarkLayer.CreateDefaultText("© NitaiStudio");
        layer.ZIndex = Layers.Count;
        layer.FontFamily = InstalledFonts.Contains(_settingsService.Current.DefaultFontFamily)
            ? _settingsService.Current.DefaultFontFamily
            : (InstalledFonts.FirstOrDefault() ?? "Segoe UI");
        Layers.Add(layer);
        SelectLayerInternal(layer);
        CommitChangeAndRender();
        ToastRequested?.Invoke(this, "Added new Text Watermark layer.");
    }

    [RelayCommand]
    public void AddLogoLayer()
    {
        var path = _dialogService.PickLogoFile();
        if (string.IsNullOrEmpty(path)) return;
        AddOrReplaceLogo(path, addNew: true);
    }

    [RelayCommand]
    public void ReplaceSelectedLogo()
    {
        var path = _dialogService.PickLogoFile();
        if (string.IsNullOrEmpty(path)) return;
        AddOrReplaceLogo(path, addNew: false);
    }

    public void AddOrReplaceLogo(string logoPath, bool addNew)
    {
        try
        {
            using var test = _codecService.LoadLogoBitmap(logoPath, 512);
            if (addNew || SelectedLayer is null || SelectedLayer.Type == WatermarkLayerType.Text)
            {
                var layer = WatermarkLayer.CreateDefaultLogo(logoPath);
                layer.Name = Path.GetFileNameWithoutExtension(logoPath);
                layer.ZIndex = Layers.Count;
                Layers.Add(layer);
                SelectLayerInternal(layer);
            }
            else
            {
                SelectedLayer.ImagePath = logoPath;
                SelectedLayer.Name = Path.GetFileNameWithoutExtension(logoPath);
                OnPropertyChanged(nameof(SelectedImagePath));
            }
            CommitChangeAndRender();
            ToastRequested?.Invoke(this, $"Logo ready: {Path.GetFileName(logoPath)}");
        }
        catch (Exception ex)
        {
            var err = ErrorCatalog.Get(AppErrorCode.InvalidLogo, ex.Message);
            _dialogService.ShowError(err.Title, $"{err.Message}\n\n{err.RecoverySuggestion}");
        }
    }

    [RelayCommand]
    public void AddImageWatermarkLayer()
    {
        var path = _dialogService.PickLogoFile();
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            using var test = _codecService.LoadLogoBitmap(path, 512);
            var layer = WatermarkLayer.CreateDefaultLogo(path);
            layer.Type = WatermarkLayerType.Image;
            layer.Name = $"Image: {Path.GetFileNameWithoutExtension(path)}";
            layer.ScalePercent = 30;
            layer.Opacity = 0.75;
            layer.ZIndex = Layers.Count;
            Layers.Add(layer);
            SelectLayerInternal(layer);
            CommitChangeAndRender();
            ToastRequested?.Invoke(this, "Added Image Watermark layer.");
        }
        catch (Exception ex)
        {
            _dialogService.ShowError("Invalid Image", ex.Message);
        }
    }

    [RelayCommand]
    public void EnsureRepeatingLayer()
    {
        if (SelectedLayer is not null && SelectedLayer.IsRepeating) return;
        var existing = Layers.FirstOrDefault(l => l.IsRepeating);
        if (existing is not null)
        {
            SelectLayerInternal(existing);
            return;
        }
        var rep = WatermarkLayer.CreateDefaultRepeating("© NitaiStudio");
        rep.ZIndex = Layers.Count;
        Layers.Add(rep);
        SelectLayerInternal(rep);
        CommitChangeAndRender();
    }

    [RelayCommand]
    public void DuplicateSelectedLayer()
    {
        if (SelectedLayer is null) return;
        var copy = SelectedLayer.Clone();
        copy.Id = Guid.NewGuid().ToString("N")[..12];
        copy.Name += " (Copy)";
        copy.ZIndex = Layers.Count;
        copy.OffsetX += 20;
        copy.OffsetY += 20;
        Layers.Add(copy);
        SelectLayerInternal(copy);
        CommitChangeAndRender();
    }

    [RelayCommand]
    public void RemoveSelectedLayer()
    {
        if (SelectedLayer is null) return;
        var idx = Layers.IndexOf(SelectedLayer);
        Layers.Remove(SelectedLayer);
        for (int i = 0; i < Layers.Count; i++) Layers[i].ZIndex = i;
        SelectedLayer = Layers.Count > 0 ? Layers[Math.Clamp(idx, 0, Layers.Count - 1)] : null;
        CommitChangeAndRender();
    }

    [RelayCommand]
    public void SetPositionPreset(string presetName)
    {
        if (SelectedLayer is null || !Enum.TryParse<PositionPreset>(presetName, true, out var preset)) return;
        SelectedLayer.PositionPreset = preset;
        SelectedLayer.OffsetX = 0;
        SelectedLayer.OffsetY = 0;
        RaiseAllSelectedLayerProxies();
        CommitChangeAndRender();
    }

    [RelayCommand]
    public void ApplyTemplate(WatermarkTemplate template)
    {
        Layers.Clear();
        int z = 0;
        foreach (var l in template.Layers)
        {
            var copy = l.Clone();
            copy.Id = Guid.NewGuid().ToString("N")[..12];
            copy.ZIndex = z++;
            Layers.Add(copy);
        }
        AppliedTemplateName = template.Name;
        SelectLayerInternal(Layers.FirstOrDefault());
        CommitChangeAndRender();
        ToastRequested?.Invoke(this, $"Applied template: {template.Name}");
    }

    [RelayCommand]
    public void ApplyLayerSnapshotJson(string json)
    {
        try
        {
            var restored = JsonSerializer.Deserialize<List<WatermarkLayer>>(json);
            if (restored is null || restored.Count == 0) return;
            Layers.Clear();
            foreach (var l in restored) Layers.Add(l);
            SelectLayerInternal(Layers.FirstOrDefault());
            CommitChangeAndRender();
            ToastRequested?.Invoke(this, "Reused watermark settings from history.");
        }
        catch { }
    }

    public void SelectLayerById(string layerId)
    {
        var match = Layers.FirstOrDefault(l => l.Id == layerId);
        if (match is not null) SelectLayerInternal(match);
    }

    public void HandleCanvasLayerDrag(string layerId, double normalizedX, double normalizedY)
    {
        var target = Layers.FirstOrDefault(l => l.Id == layerId);
        if (target is null) return;
        target.PositionPreset = PositionPreset.Custom;
        target.CustomX = normalizedX;
        target.CustomY = normalizedY;
        target.OffsetX = 0;
        target.OffsetY = 0;
        if (SelectedLayer?.Id == layerId)
        {
            OnPropertyChanged(nameof(SelectedPositionPreset));
            OnPropertyChanged(nameof(SelectedCustomX));
            OnPropertyChanged(nameof(SelectedCustomY));
            OnPropertyChanged(nameof(SelectedOffsetX));
            OnPropertyChanged(nameof(SelectedOffsetY));
        }
        ScheduleRender();
    }

    public void CommitUndoPoint()
    {
        if (!_suppressUndoRecord)
            _undoRedo.Record(CaptureSnapshot());
    }

    [RelayCommand]
    public void Undo()
    {
        if (!_undoRedo.TryUndo(out var snap) || snap is null) return;
        RestoreSnapshot(snap);
    }

    [RelayCommand]
    public void Redo()
    {
        if (!_undoRedo.TryRedo(out var snap) || snap is null) return;
        RestoreSnapshot(snap);
    }

    // Image Editing utilities
    [RelayCommand] public void RotateRight90() { Adjustments.RotateDegrees = (Adjustments.RotateDegrees + 90) % 360; CommitChangeAndRender(); }
    [RelayCommand] public void Rotate180() { Adjustments.RotateDegrees = (Adjustments.RotateDegrees + 180) % 360; CommitChangeAndRender(); }
    [RelayCommand] public void FlipHorizontal() { Adjustments.FlipHorizontal = !Adjustments.FlipHorizontal; CommitChangeAndRender(); }
    [RelayCommand] public void FlipVertical() { Adjustments.FlipVertical = !Adjustments.FlipVertical; CommitChangeAndRender(); }
    [RelayCommand] public void ResetAdjustments() { Adjustments.Reset(); OnPropertyChanged(nameof(Adjustments)); CommitChangeAndRender(); }
    [RelayCommand] public void NotifyAdjustmentsChanged() { CommitChangeAndRender(); }

    [RelayCommand]
    public void ChooseExportFolder()
    {
        var folder = _dialogService.PickFolder("Choose Export Folder");
        if (!string.IsNullOrEmpty(folder))
        {
            ExportSettings.OutputDirectory = folder;
            OnPropertyChanged(nameof(ExportSettings));
        }
    }

    [RelayCommand]
    public async Task ExportCurrentImageAsync()
    {
        if (_isSampleCanvas || string.IsNullOrWhiteSpace(ActiveImagePath) || !File.Exists(ActiveImagePath))
        {
            ImportImage();
            if (_isSampleCanvas) return;
        }

        UpdateMetadataWarning();

        // Transparency warning before silently flattening to JPEG
        if (_originalPreviewBitmap is not null &&
            _exportService.WillFlattenTransparency(_originalPreviewBitmap, ExportSettings.OutputFormat, ActiveImageInfo.Format))
        {
            var confirm = _dialogService.Confirm("Transparency Warning",
                "This image contains transparency, but JPEG does not support an alpha channel.\n\nFlatten transparent areas onto a solid background color and continue? (Click No to switch to PNG/WEBP instead.)");
            if (!confirm) return;
            ExportSettings.AllowTransparencyFlatten = true;
        }

        IsBusy = true;
        StatusMessage = $"Exporting {ActiveImageName}…";
        try
        {
            var result = await _exportService.ExportSingleAsync(
                ActiveImagePath,
                Layers.ToList(),
                ExportSettings,
                Adjustments,
                AppliedTemplateName);

            if (result.Success && !result.Skipped)
            {
                LastExportSizeDisplay = ImageInfo.FormatBytes(result.OutputSizeBytes);
                StatusMessage = $"Exported {Path.GetFileName(result.OutputPath)} ({result.OutputWidth}×{result.OutputHeight}, {LastExportSizeDisplay})";
                ToastRequested?.Invoke(this, $"Saved: {Path.GetFileName(result.OutputPath)}");
                ExportCompleted?.Invoke(this, EventArgs.Empty);
                if (_dialogService.Confirm("Export Complete",
                    $"Watermarked image saved successfully!\n\n{result.OutputPath}\nDimensions: {result.OutputWidth} × {result.OutputHeight} px\nSize: {LastExportSizeDisplay}\n\nOpen containing folder?"))
                {
                    _dialogService.OpenPathInExplorer(result.OutputPath);
                }
            }
            else if (result.Skipped)
            {
                StatusMessage = $"Skipped existing file: {result.OutputPath}";
                ToastRequested?.Invoke(this, "Skipped existing output file.");
            }
            else
            {
                _dialogService.ShowError("Export Failed", result.ErrorMessage ?? "Unknown encoding error.");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public void SaveProject()
    {
        var path = _dialogService.PickSaveFile("Photo Watermark Pro Project|*.pwpproj", ".pwpproj", "UntitledProject.pwpproj");
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            var project = new WatermarkProject
            {
                Name = Path.GetFileNameWithoutExtension(path),
                ActiveImagePath = _isSampleCanvas ? string.Empty : ActiveImagePath,
                SourceImagePaths = _isSampleCanvas ? [] : [ActiveImagePath],
                Layers = Layers.Select(l => l.Clone()).ToList(),
                Adjustments = Adjustments.Clone(),
                ExportSettings = ExportSettings.Clone(),
                AppliedTemplateName = AppliedTemplateName
            };
            _projectService.Save(project, path);
            CurrentProjectPath = path;
            _settingsService.AddRecentProject(path);
            ToastRequested?.Invoke(this, $"Project saved: {Path.GetFileName(path)}");
        }
        catch (Exception ex)
        {
            _dialogService.ShowError("Save Project Failed", ex.Message);
        }
    }

    [RelayCommand]
    public void OpenProject()
    {
        var path = _dialogService.PickOpenFile("Photo Watermark Pro Project|*.pwpproj|All Files|*.*");
        if (string.IsNullOrEmpty(path)) return;
        LoadProjectFile(path);
    }

    public void LoadProjectFile(string path)
    {
        try
        {
            var proj = _projectService.Load(path);
            CurrentProjectPath = path;
            AppliedTemplateName = proj.AppliedTemplateName ?? proj.Name;
            Adjustments = proj.Adjustments ?? new ImageAdjustments();
            ExportSettings = proj.ExportSettings ?? new ExportSettings();
            Layers.Clear();
            foreach (var l in proj.Layers) Layers.Add(l);
            SelectLayerInternal(Layers.FirstOrDefault());

            if (!string.IsNullOrWhiteSpace(proj.ActiveImagePath) && File.Exists(proj.ActiveImagePath))
                LoadImageFile(proj.ActiveImagePath);

            if (proj.MissingFiles.Count > 0)
            {
                _dialogService.ShowInfo("Missing Files Detected",
                    $"The project opened safely, but {proj.MissingFiles.Count} referenced file(s) could not be found:\n\n" +
                    string.Join("\n", proj.MissingFiles.Take(6)));
            }

            _settingsService.AddRecentProject(path);
            CommitChangeAndRender();
            ToastRequested?.Invoke(this, $"Opened project: {proj.Name}");
        }
        catch (Exception ex)
        {
            var err = ErrorCatalog.Get(AppErrorCode.InvalidProject, ex.Message);
            _dialogService.ShowError(err.Title, err.Message);
        }
    }

    public void UpdateMetadataWarning()
    {
        MetadataWarningText = _metadataService.GetMetadataWarning(ExportSettings.OutputFormat, ExportSettings.MetadataPolicy);
    }

    public void CommitChangeAndRender()
    {
        CommitUndoPoint();
        ScheduleRender();
    }

    public void ScheduleRender() => _ = RenderPreviewAsync();

    public async Task RenderPreviewAsync()
    {
        if (_originalPreviewBitmap is null) return;
        _renderCts?.Cancel();
        _renderCts?.Dispose();
        var cts = new CancellationTokenSource();
        _renderCts = cts;

        var layerSnapshot = Layers.Select(l => l.Clone()).ToList();
        var adjSnapshot = Adjustments.Clone();
        var fmt = ExportSettings.OutputFormat;
        var srcFmt = ActiveImageInfo.Format;
        var expSnap = ExportSettings.Clone();
        var baseCopy = _originalPreviewBitmap.Copy();

        try
        {
            await Task.Delay(18, cts.Token); // gentle debounce for slider dragging
            var result = await Task.Run(() =>
            {
                using var rendered = _watermarkEngine.Render(baseCopy, layerSnapshot, adjSnapshot, cts.Token);
                var bmpSrc = SkiaToWpfConverter.ToBitmapSource(rendered.Bitmap);
                long estBytes = _exportService.EstimateEncodedSizeBytes(rendered.Bitmap, fmt, srcFmt, expSnap);
                return (bmpSrc, rendered.LayerBounds, rendered.Bitmap.Width, rendered.Bitmap.Height, estBytes, rendered.Warnings);
            }, cts.Token);

            if (!cts.IsCancellationRequested)
            {
                WatermarkedImageSource = result.bmpSrc;
                LayerBoundsList = result.LayerBounds;
                OutputDimensionsDisplay = $"{result.Width} × {result.Height} px";
                EstimatedSizeDisplay = result.estBytes > 0 ? ImageInfo.FormatBytes(result.estBytes) : "—";
                if (result.Warnings.Count > 0)
                    StatusMessage = result.Warnings[0];
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            StatusMessage = $"Preview error: {ex.Message}";
        }
        finally
        {
            baseCopy.Dispose();
        }
    }

    private void SelectLayerInternal(WatermarkLayer? layer)
    {
        SelectedLayer = layer;
    }

    private WorkspaceSnapshot CaptureSnapshot() => new()
    {
        Layers = Layers.Select(l => l.Clone()).ToList(),
        Adjustments = Adjustments.Clone(),
        SelectedLayerId = SelectedLayer?.Id
    };

    private void RestoreSnapshot(WorkspaceSnapshot snap)
    {
        _suppressUndoRecord = true;
        try
        {
            Layers.Clear();
            foreach (var l in snap.Layers) Layers.Add(l.Clone());
            Adjustments = snap.Adjustments.Clone();
            OnPropertyChanged(nameof(Adjustments));
            var sel = Layers.FirstOrDefault(l => l.Id == snap.SelectedLayerId) ?? Layers.FirstOrDefault();
            SelectLayerInternal(sel);
            RaiseAllSelectedLayerProxies();
            ScheduleRender();
        }
        finally
        {
            _suppressUndoRecord = false;
        }
    }

    private void RaiseAllSelectedLayerProxies()
    {
        string[] names =
        [
            nameof(SelectedText), nameof(SelectedFontFamily), nameof(SelectedFontSize),
            nameof(SelectedIsBold), nameof(SelectedIsItalic), nameof(SelectedIsUnderline),
            nameof(SelectedTextColorHex), nameof(SelectedOpacity), nameof(SelectedRotation),
            nameof(SelectedLetterSpacing), nameof(SelectedLineSpacing), nameof(SelectedTextAlign),
            nameof(SelectedUseGradient), nameof(SelectedGradientStartHex), nameof(SelectedGradientEndHex),
            nameof(SelectedEnableShadow), nameof(SelectedShadowBlur),
            nameof(SelectedEnableStroke), nameof(SelectedStrokeColorHex), nameof(SelectedStrokeWidth),
            nameof(SelectedEnableBackground), nameof(SelectedBackgroundColorHex), nameof(SelectedBackgroundOpacity),
            nameof(SelectedBackgroundCornerRadius), nameof(SelectedBackgroundPaddingX),
            nameof(SelectedEnableBorder), nameof(SelectedBorderColorHex), nameof(SelectedBorderWidth),
            nameof(SelectedImagePath), nameof(SelectedScalePercent), nameof(SelectedMaintainAspect),
            nameof(SelectedEnableLogoOutline), nameof(SelectedPositionPreset),
            nameof(SelectedCustomX), nameof(SelectedCustomY), nameof(SelectedOffsetX), nameof(SelectedOffsetY),
            nameof(SelectedMarginPercent), nameof(SelectedPatternMode), nameof(SelectedPatternAngle),
            nameof(SelectedTileSpacingX), nameof(SelectedTileSpacingY), nameof(SelectedPatternDensity),
            nameof(SelectedPatternOffsetX)
        ];
        foreach (var n in names) OnPropertyChanged(n);
    }

    public void Dispose()
    {
        _renderCts?.Cancel();
        _renderCts?.Dispose();
        _originalPreviewBitmap?.Dispose();
        _watermarkEngine.ClearLogoCache();
    }
}
