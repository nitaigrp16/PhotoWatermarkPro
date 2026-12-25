using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhotoWatermarkPro.Core.BatchProcessing;
using PhotoWatermarkPro.Core.BrandKit;
using PhotoWatermarkPro.Core.Identity;
using PhotoWatermarkPro.Core.Localization;
using PhotoWatermarkPro.Core.Metadata;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.Services;
using PhotoWatermarkPro.Core.TemplateEngine;
using PhotoWatermarkPro.Services;

namespace PhotoWatermarkPro.ViewModels;

public sealed class NavItem(NavPage page, string title, string iconGlyph, string locKey)
{
    public NavPage Page { get; } = page;
    public string Title { get; set; } = title;
    public string IconGlyph { get; } = iconGlyph;
    public string LocKey { get; } = locKey;
}

public partial class DashboardViewModel : ObservableObject
{
    private readonly IHistoryService _historyService;
    private readonly ITemplateService _templateService;
    private readonly ISettingsService _settingsService;

    public ObservableCollection<HistoryRecord> RecentExports { get; } = new();
    public ObservableCollection<WatermarkTemplate> SavedTemplates { get; } = new();
    public ObservableCollection<string> RecentProjects { get; } = new();
    public ObservableCollection<string> RecentFiles { get; } = new();

    [ObservableProperty] private DashboardStats _stats = new();

    public DashboardViewModel(IHistoryService historyService, ITemplateService templateService, ISettingsService settingsService)
    {
        _historyService = historyService;
        _templateService = templateService;
        _settingsService = settingsService;
        Refresh();
    }

    [RelayCommand]
    public void Refresh()
    {
        Stats = _historyService.GetDashboardStats();

        RecentExports.Clear();
        foreach (var rec in _historyService.Query(limit: 8))
            RecentExports.Add(rec);

        SavedTemplates.Clear();
        foreach (var tpl in _templateService.GetAll().Take(6))
            SavedTemplates.Add(tpl);

        RecentProjects.Clear();
        foreach (var p in _settingsService.Current.RecentProjects.Take(5))
            RecentProjects.Add(p);

        RecentFiles.Clear();
        foreach (var f in _settingsService.Current.RecentFiles.Take(6))
            RecentFiles.Add(f);
    }
}

public partial class BatchViewModel : ObservableObject
{
    private readonly IBatchProcessor _batchProcessor;
    private readonly IMetadataService _metadataService;
    private readonly ITemplateService _templateService;
    private readonly ISettingsService _settingsService;
    private readonly IDialogService _dialogService;
    private readonly WorkspaceViewModel _workspace;
    private CancellationTokenSource? _cts;

    public ObservableCollection<BatchItem> Queue { get; } = new();
    public ObservableCollection<WatermarkTemplate> AvailableTemplates { get; } = new();

    [ObservableProperty] private BatchItem? _selectedItem;
    [ObservableProperty] private WatermarkTemplate? _selectedGroupTemplate;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private int _completedCount;
    [ObservableProperty] private int _processingCount;
    [ObservableProperty] private int _failedCount;
    [ObservableProperty] private int _skippedCount;
    [ObservableProperty] private int _remainingCount;
    [ObservableProperty] private double _overallPercent;
    [ObservableProperty] private string _currentFileName = "—";
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private bool _isPaused;
    [ObservableProperty] private string _statusMessage = "Add images or folders to start batch watermarking.";

    public event EventHandler? BatchCompleted;
    public event EventHandler<string>? ToastRequested;

    public BatchViewModel(
        IBatchProcessor batchProcessor,
        IMetadataService metadataService,
        ITemplateService templateService,
        ISettingsService settingsService,
        IDialogService dialogService,
        WorkspaceViewModel workspace)
    {
        _batchProcessor = batchProcessor;
        _metadataService = metadataService;
        _templateService = templateService;
        _settingsService = settingsService;
        _dialogService = dialogService;
        _workspace = workspace;
        RefreshTemplates();
    }

    public void RefreshTemplates()
    {
        AvailableTemplates.Clear();
        foreach (var t in _templateService.GetAll()) AvailableTemplates.Add(t);
    }

    [RelayCommand]
    public void AddFiles()
    {
        var files = _dialogService.PickImageFiles(multiSelect: true);
        AddPaths(files);
    }

    [RelayCommand]
    public void AddFolder()
    {
        var folder = _dialogService.PickFolder("Import Folder of Images");
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
        string[] exts = [".jpg", ".jpeg", ".png", ".webp", ".bmp", ".tif", ".tiff", ".gif", ".ico"];
        var files = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
            .Where(f => exts.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .OrderBy(f => f)
            .ToArray();
        AddPaths(files);
    }

    public void AddPaths(IEnumerable<string> paths)
    {
        var existing = new HashSet<string>(Queue.Select(q => q.SourcePath), StringComparer.OrdinalIgnoreCase);
        int added = 0;
        foreach (var p in paths)
        {
            if (!File.Exists(p) || !existing.Add(p)) continue;
            var fi = new FileInfo(p);
            var item = new BatchItem
            {
                SourcePath = p,
                Index = Queue.Count + 1,
                SourceSizeBytes = fi.Length,
                Format = Path.GetExtension(p).TrimStart('.').ToUpperInvariant()
            };
            // Lightweight header probe without decoding full raster into memory
            try
            {
                if (fi.Length < 100_000_000)
                {
                    var info = _metadataService.InspectImage(p);
                    item.Dimensions = info.DimensionsDisplay;
                    item.Format = info.FormatDisplay;
                }
            }
            catch { }
            Queue.Add(item);
            added++;
        }
        UpdateCounts();
        if (added > 0)
            StatusMessage = $"Added {added} image(s) to batch queue ({Queue.Count} total).";
    }

    [RelayCommand]
    public void RemoveSelected()
    {
        if (SelectedItem is null) return;
        Queue.Remove(SelectedItem);
        Reindex();
        UpdateCounts();
    }

    [RelayCommand]
    public void MoveSelectedUp()
    {
        if (SelectedItem is null) return;
        int idx = Queue.IndexOf(SelectedItem);
        if (idx > 0) { Queue.Move(idx, idx - 1); Reindex(); }
    }

    [RelayCommand]
    public void MoveSelectedDown()
    {
        if (SelectedItem is null) return;
        int idx = Queue.IndexOf(SelectedItem);
        if (idx >= 0 && idx < Queue.Count - 1) { Queue.Move(idx, idx + 1); Reindex(); }
    }

    [RelayCommand]
    public void ClearQueue()
    {
        if (IsRunning) return;
        Queue.Clear();
        UpdateCounts();
        StatusMessage = "Queue cleared.";
    }

    [RelayCommand]
    public void PreviewSelected()
    {
        if (SelectedItem is not null && File.Exists(SelectedItem.SourcePath))
            _workspace.LoadImageFile(SelectedItem.SourcePath);
    }

    [RelayCommand]
    public void AssignTemplateToSelected()
    {
        if (SelectedItem is null || SelectedGroupTemplate is null) return;
        SelectedItem.AssignedTemplateId = SelectedGroupTemplate.Id;
        SelectedItem.AssignedTemplateName = SelectedGroupTemplate.Name;
        ToastRequested?.Invoke(this, $"Assigned '{SelectedGroupTemplate.Name}' to {SelectedItem.FileName}.");
    }

    [RelayCommand]
    public async Task StartBatchAsync()
    {
        if (IsRunning || Queue.Count == 0)
        {
            if (Queue.Count == 0) ToastRequested?.Invoke(this, "Add at least one image to the batch queue first.");
            return;
        }

        if (_workspace.ExportSettings.ConflictResolution == ConflictResolution.Overwrite)
        {
            if (!_dialogService.Confirm("Confirm Overwrite",
                "Conflict resolution is set to Overwrite existing output files. Original source images will still be protected. Continue?"))
                return;
        }

        if (string.IsNullOrWhiteSpace(_workspace.ExportSettings.OutputDirectory))
            _workspace.ExportSettings.OutputDirectory = _settingsService.Current.DefaultOutputDirectory;

        _cts = new CancellationTokenSource();
        IsRunning = true;
        IsPaused = false;

        var tplDict = AvailableTemplates.ToDictionary(t => t.Id, t => t);
        var progress = new Progress<BatchProgressReport>(ApplyProgress);

        try
        {
            var report = await _batchProcessor.ProcessAsync(
                Queue,
                _workspace.Layers.Select(l => l.Clone()).ToList(),
                _workspace.ExportSettings.Clone(),
                _workspace.Adjustments.Clone(),
                tplDict,
                _workspace.AppliedTemplateName,
                _settingsService.Current.MaxBatchConcurrency,
                progress,
                _cts.Token);

            ApplyProgress(report);
            StatusMessage = $"Batch finished: {report.Completed} completed, {report.Skipped} skipped, {report.Failed} failed, {report.Cancelled} cancelled.";
            ToastRequested?.Invoke(this, StatusMessage);
            BatchCompleted?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            IsRunning = false;
            IsPaused = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    public void TogglePause()
    {
        if (!IsRunning) return;
        if (IsPaused)
        {
            _batchProcessor.Resume();
            IsPaused = false;
            StatusMessage = "Batch resumed.";
        }
        else
        {
            _batchProcessor.Pause();
            IsPaused = true;
            StatusMessage = "Batch paused after current image(s).";
        }
    }

    [RelayCommand]
    public void CancelBatch()
    {
        _cts?.Cancel();
        StatusMessage = "Cancelling batch…";
    }

    [RelayCommand]
    public async Task RetryFailedAsync()
    {
        foreach (var item in Queue.Where(i => i.Status is BatchItemStatus.Failed or BatchItemStatus.Cancelled))
        {
            item.Status = BatchItemStatus.Pending;
            item.StatusMessage = "Queued for retry";
            item.ErrorMessage = string.Empty;
        }
        await StartBatchAsync();
    }

    [RelayCommand]
    public void OpenOutputFolder()
    {
        var dir = string.IsNullOrWhiteSpace(_workspace.ExportSettings.OutputDirectory)
            ? _settingsService.Current.DefaultOutputDirectory
            : _workspace.ExportSettings.OutputDirectory;
        Directory.CreateDirectory(dir);
        _dialogService.OpenPathInExplorer(dir);
    }

    private void ApplyProgress(BatchProgressReport r)
    {
        TotalCount = r.Total;
        CompletedCount = r.Completed;
        ProcessingCount = r.Processing;
        FailedCount = r.Failed;
        SkippedCount = r.Skipped;
        RemainingCount = r.Remaining;
        OverallPercent = r.OverallPercent;
        CurrentFileName = string.IsNullOrEmpty(r.CurrentFileName) ? "—" : r.CurrentFileName;
        IsPaused = r.IsPaused;
    }

    private void Reindex()
    {
        for (int i = 0; i < Queue.Count; i++) Queue[i].Index = i + 1;
    }

    private void UpdateCounts()
    {
        TotalCount = Queue.Count;
        CompletedCount = Queue.Count(i => i.Status == BatchItemStatus.Completed);
        FailedCount = Queue.Count(i => i.Status == BatchItemStatus.Failed);
        SkippedCount = Queue.Count(i => i.Status == BatchItemStatus.Skipped);
        RemainingCount = Queue.Count(i => i.Status == BatchItemStatus.Pending);
        OverallPercent = TotalCount == 0 ? 0 : (double)(CompletedCount + FailedCount + SkippedCount) / TotalCount * 100.0;
    }
}

public partial class TemplatesViewModel : ObservableObject
{
    private readonly ITemplateService _templateService;
    private readonly IDialogService _dialogService;
    private readonly WorkspaceViewModel _workspace;

    public ObservableCollection<WatermarkTemplate> Templates { get; } = new();

    [ObservableProperty] private WatermarkTemplate? _selectedTemplate;
    [ObservableProperty] private string _newTemplateName = "My Custom Template";
    [ObservableProperty] private string _newTemplateCategory = "Custom";
    [ObservableProperty] private string _newTemplateDescription = string.Empty;

    public event EventHandler<string>? ToastRequested;
    public event EventHandler? TemplatesChanged;

    public TemplatesViewModel(ITemplateService templateService, IDialogService dialogService, WorkspaceViewModel workspace)
    {
        _templateService = templateService;
        _dialogService = dialogService;
        _workspace = workspace;
        Refresh();
    }

    [RelayCommand]
    public void Refresh()
    {
        Templates.Clear();
        foreach (var t in _templateService.GetAll()) Templates.Add(t);
        SelectedTemplate ??= Templates.FirstOrDefault();
    }

    [RelayCommand]
    public void SaveCurrentAsTemplate()
    {
        if (string.IsNullOrWhiteSpace(NewTemplateName)) return;
        var tpl = new WatermarkTemplate
        {
            Name = NewTemplateName.Trim(),
            Category = string.IsNullOrWhiteSpace(NewTemplateCategory) ? "Custom" : NewTemplateCategory.Trim(),
            Description = NewTemplateDescription.Trim(),
            Layers = _workspace.Layers.Select(l => l.Clone()).ToList(),
            DefaultExportSettings = _workspace.ExportSettings.Clone()
        };
        _templateService.Save(tpl);
        Refresh();
        SelectedTemplate = Templates.FirstOrDefault(t => t.Id == tpl.Id);
        TemplatesChanged?.Invoke(this, EventArgs.Empty);
        ToastRequested?.Invoke(this, $"Saved template '{tpl.Name}'.");
    }

    [RelayCommand]
    public void ApplySelected()
    {
        if (SelectedTemplate is null) return;
        _workspace.ApplyTemplate(SelectedTemplate);
    }

    [RelayCommand]
    public void DuplicateSelected()
    {
        if (SelectedTemplate is null) return;
        var copy = _templateService.Duplicate(SelectedTemplate.Id);
        Refresh();
        SelectedTemplate = Templates.FirstOrDefault(t => t.Id == copy.Id);
        TemplatesChanged?.Invoke(this, EventArgs.Empty);
        ToastRequested?.Invoke(this, $"Duplicated template: {copy.Name}");
    }

    [RelayCommand]
    public void RenameSelected()
    {
        if (SelectedTemplate is null || string.IsNullOrWhiteSpace(NewTemplateName)) return;
        SelectedTemplate.Name = NewTemplateName.Trim();
        SelectedTemplate.Description = NewTemplateDescription.Trim();
        _templateService.Save(SelectedTemplate);
        Refresh();
        TemplatesChanged?.Invoke(this, EventArgs.Empty);
        ToastRequested?.Invoke(this, "Template updated.");
    }

    [RelayCommand]
    public void DeleteSelected()
    {
        if (SelectedTemplate is null) return;
        if (!_dialogService.Confirm("Delete Template", $"Delete template '{SelectedTemplate.Name}'?")) return;
        _templateService.Delete(SelectedTemplate.Id);
        SelectedTemplate = null;
        Refresh();
        TemplatesChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void ExportSelectedJson()
    {
        if (SelectedTemplate is null) return;
        var safeName = $"{SelectedTemplate.Name.Replace(' ', '_')}{AppIdentity.TemplateExtension}";
        var path = _dialogService.PickSaveFile("Template JSON|*.json", ".json", safeName);
        if (string.IsNullOrEmpty(path)) return;
        _templateService.ExportToJsonFile(SelectedTemplate, path);
        ToastRequested?.Invoke(this, $"Exported template JSON: {Path.GetFileName(path)}");
    }

    [RelayCommand]
    public void ImportJson()
    {
        var path = _dialogService.PickOpenFile("Template JSON|*.json|All Files|*.*");
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            var imported = _templateService.ImportFromJsonFile(path);
            Refresh();
            SelectedTemplate = Templates.FirstOrDefault(t => t.Id == imported.Id);
            TemplatesChanged?.Invoke(this, EventArgs.Empty);
            ToastRequested?.Invoke(this, $"Imported template: {imported.Name}");
        }
        catch (Exception ex)
        {
            var err = ErrorCatalog.Get(AppErrorCode.InvalidTemplate, ex.Message);
            _dialogService.ShowError(err.Title, $"{err.Message}\n\n{err.RecoverySuggestion}");
        }
    }
}

public partial class BrandKitViewModel : ObservableObject
{
    private readonly IBrandKitService _brandKitService;
    private readonly IDialogService _dialogService;
    private readonly WorkspaceViewModel _workspace;

    public ObservableCollection<BrandAsset> Assets { get; } = new();
    public Array AssetTypes => Enum.GetValues<BrandAssetType>();

    [ObservableProperty] private BrandAsset? _selectedAsset;
    [ObservableProperty] private string _newAssetName = "New Brand Asset";
    [ObservableProperty] private BrandAssetType _newAssetType = BrandAssetType.TextSignature;
    [ObservableProperty] private string _newAssetValue = "© My Brand";
    [ObservableProperty] private string _newAssetColor = "#FF0D6EFD";

    public event EventHandler<string>? ToastRequested;

    public BrandKitViewModel(IBrandKitService brandKitService, IDialogService dialogService, WorkspaceViewModel workspace)
    {
        _brandKitService = brandKitService;
        _dialogService = dialogService;
        _workspace = workspace;
        Refresh();
    }

    [RelayCommand]
    public void Refresh()
    {
        Assets.Clear();
        foreach (var a in _brandKitService.GetAll()) Assets.Add(a);
        SelectedAsset ??= Assets.FirstOrDefault();
    }

    [RelayCommand]
    public void AddLogoAsset()
    {
        var path = _dialogService.PickLogoFile();
        if (string.IsNullOrEmpty(path)) return;
        var asset = new BrandAsset
        {
            Name = Path.GetFileNameWithoutExtension(path),
            AssetType = BrandAssetType.Logo,
            Category = "Logos",
            FilePath = path,
            DefaultOpacity = 0.90,
            DefaultPosition = PositionPreset.BottomRight
        };
        _brandKitService.Save(asset);
        Refresh();
        ToastRequested?.Invoke(this, $"Saved logo '{asset.Name}' to Brand Kit (referenced locally, not duplicated).");
    }

    [RelayCommand]
    public void AddCustomAsset()
    {
        if (string.IsNullOrWhiteSpace(NewAssetName)) return;
        var asset = new BrandAsset
        {
            Name = NewAssetName.Trim(),
            AssetType = NewAssetType,
            TextValue = NewAssetValue.Trim(),
            FontFamily = NewAssetType == BrandAssetType.BrandFont ? NewAssetValue.Trim() : "Segoe UI",
            ColorHex = NewAssetColor.Trim(),
            ConfigJson = NewAssetType == BrandAssetType.WatermarkConfig && _workspace.SelectedLayer is not null
                ? JsonSerializer.Serialize(_workspace.SelectedLayer)
                : string.Empty
        };
        _brandKitService.Save(asset);
        Refresh();
        ToastRequested?.Invoke(this, $"Added '{asset.Name}' to Brand Kit.");
    }

    [RelayCommand]
    public void SaveActiveLogoToBrandKit()
    {
        var logo = _workspace.SelectedLayer;
        if (logo is null || logo.Type == WatermarkLayerType.Text || string.IsNullOrWhiteSpace(logo.ImagePath))
        {
            AddLogoAsset();
            return;
        }
        var asset = new BrandAsset
        {
            Name = logo.Name,
            AssetType = BrandAssetType.Logo,
            Category = "Logos",
            FilePath = logo.ImagePath,
            DefaultOpacity = logo.Opacity,
            DefaultPosition = logo.PositionPreset
        };
        _brandKitService.Save(asset);
        Refresh();
        ToastRequested?.Invoke(this, $"Saved active logo '{asset.Name}' to Brand Kit.");
    }

    [RelayCommand]
    public void ApplySelected()
    {
        if (SelectedAsset is null) return;
        switch (SelectedAsset.AssetType)
        {
            case BrandAssetType.Logo when !string.IsNullOrWhiteSpace(SelectedAsset.FilePath):
                _workspace.AddOrReplaceLogo(SelectedAsset.FilePath, addNew: true);
                break;
            case BrandAssetType.TextSignature:
                _workspace.AddTextLayer();
                _workspace.SelectedText = SelectedAsset.TextValue;
                _workspace.SelectedTextColorHex = SelectedAsset.ColorHex;
                _workspace.SelectedOpacity = SelectedAsset.DefaultOpacity;
                break;
            case BrandAssetType.BrandColor:
                if (_workspace.SelectedLayer is not null)
                    _workspace.SelectedTextColorHex = SelectedAsset.ColorHex;
                ToastRequested?.Invoke(this, $"Applied brand color {SelectedAsset.ColorHex}.");
                break;
            case BrandAssetType.BrandFont:
                if (_workspace.SelectedLayer is not null)
                    _workspace.SelectedFontFamily = SelectedAsset.FontFamily;
                ToastRequested?.Invoke(this, $"Applied brand font {SelectedAsset.FontFamily}.");
                break;
            case BrandAssetType.WatermarkConfig when !string.IsNullOrWhiteSpace(SelectedAsset.ConfigJson):
                var cfg = JsonSerializer.Deserialize<WatermarkLayer>(SelectedAsset.ConfigJson);
                if (cfg is not null)
                {
                    cfg.Id = Guid.NewGuid().ToString("N")[..12];
                    _workspace.Layers.Add(cfg);
                    _workspace.SelectLayerById(cfg.Id);
                    _workspace.CommitChangeAndRender();
                }
                break;
        }
    }

    [RelayCommand]
    public void DeleteSelected()
    {
        if (SelectedAsset is null) return;
        if (!_dialogService.Confirm("Delete Brand Asset", $"Remove '{SelectedAsset.Name}' from Brand Kit?")) return;
        _brandKitService.Delete(SelectedAsset.Id);
        SelectedAsset = null;
        Refresh();
    }
}

public partial class HistoryViewModel : ObservableObject
{
    private readonly IHistoryService _historyService;
    private readonly IDialogService _dialogService;
    private readonly WorkspaceViewModel _workspace;

    public ObservableCollection<HistoryRecord> Records { get; } = new();
    public string[] StatusFilters { get; } = ["All", "Completed", "Failed"];

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _statusFilter = "All";
    [ObservableProperty] private DateTime? _fromDate;
    [ObservableProperty] private DateTime? _toDate;
    [ObservableProperty] private HistoryRecord? _selectedRecord;

    public event EventHandler<string>? ToastRequested;

    public HistoryViewModel(IHistoryService historyService, IDialogService dialogService, WorkspaceViewModel workspace)
    {
        _historyService = historyService;
        _dialogService = dialogService;
        _workspace = workspace;
        Refresh();
    }

    [RelayCommand]
    public void Refresh()
    {
        Records.Clear();
        var items = _historyService.Query(
            SearchQuery,
            FromDate?.ToUniversalTime(),
            ToDate?.Date.AddDays(1).AddSeconds(-1).ToUniversalTime(),
            StatusFilter);
        foreach (var rec in items) Records.Add(rec);
    }

    [RelayCommand]
    public void OpenOutput()
    {
        if (SelectedRecord is not null && File.Exists(SelectedRecord.OutputPath))
            _dialogService.OpenFileDefault(SelectedRecord.OutputPath);
        else
            ToastRequested?.Invoke(this, "Exported file is no longer at that location.");
    }

    [RelayCommand]
    public void OpenFolder()
    {
        if (SelectedRecord is not null && !string.IsNullOrWhiteSpace(SelectedRecord.OutputPath))
            _dialogService.OpenPathInExplorer(SelectedRecord.OutputPath);
    }

    [RelayCommand]
    public void ReuseSettings()
    {
        if (SelectedRecord is null || string.IsNullOrWhiteSpace(SelectedRecord.ConfigSnapshotJson)) return;
        _workspace.ApplyLayerSnapshotJson(SelectedRecord.ConfigSnapshotJson);
    }

    [RelayCommand]
    public void DeleteSelected()
    {
        if (SelectedRecord is null) return;
        _historyService.DeleteRecords([SelectedRecord.Id]);
        Refresh();
    }

    [RelayCommand]
    public void ClearAllHistory()
    {
        if (!_dialogService.Confirm("Clear Processing History", "Delete all local processing history records? Exported image files on disk will NOT be deleted."))
            return;
        _historyService.ClearAll();
        Refresh();
        ToastRequested?.Invoke(this, "Processing history cleared.");
    }
}

public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsService _settingsService;
    private readonly IThemeService _themeService;
    private readonly ILocalizationService _localizationService;
    private readonly IDialogService _dialogService;
    private readonly AppPaths _appPaths;

    public Array ThemeModes => Enum.GetValues<ThemeMode>();
    public Array WatermarkTypes => Enum.GetValues<WatermarkLayerType>();
    public Array Positions => Enum.GetValues<PositionPreset>();
    public Array ExportFormats => Enum.GetValues<ExportImageFormat>();
    public Array MetadataPolicies => Enum.GetValues<MetadataPolicy>();
    public IReadOnlyList<LanguageOption> Languages => _localizationService.SupportedLanguages;

    [ObservableProperty] private AppSettings _settings;
    [ObservableProperty] private string _storedDataSummary;

    public event EventHandler<string>? ToastRequested;

    public SettingsViewModel(
        ISettingsService settingsService,
        IThemeService themeService,
        ILocalizationService localizationService,
        IDialogService dialogService,
        AppPaths appPaths)
    {
        _settingsService = settingsService;
        _themeService = themeService;
        _localizationService = localizationService;
        _dialogService = dialogService;
        _appPaths = appPaths;
        _settings = _settingsService.Current;
        _storedDataSummary = _appPaths.DescribeStoredData();
    }

    [RelayCommand]
    public void BrowseDefaultOutputFolder()
    {
        var folder = _dialogService.PickFolder("Default Export Folder");
        if (!string.IsNullOrEmpty(folder))
        {
            Settings.DefaultOutputDirectory = folder;
            OnPropertyChanged(nameof(Settings));
            Save();
        }
    }

    [RelayCommand]
    public void BrowseDefaultLogo()
    {
        var path = _dialogService.PickLogoFile();
        if (!string.IsNullOrEmpty(path))
        {
            Settings.DefaultLogoPath = path;
            OnPropertyChanged(nameof(Settings));
            Save();
        }
    }

    [RelayCommand]
    public void Save()
    {
        _settingsService.Save();
        _themeService.ApplyTheme(Settings.Theme);
        _localizationService.SetLanguage(Settings.Language);
        ToastRequested?.Invoke(this, "Settings saved locally.");
    }

    [RelayCommand]
    public void ResetDefaults()
    {
        if (!_dialogService.Confirm("Reset Settings", "Restore all settings to factory defaults?")) return;
        _settingsService.ResetToDefaults();
        Settings = _settingsService.Current;
        _themeService.ApplyTheme(Settings.Theme);
        _localizationService.SetLanguage(Settings.Language);
        ToastRequested?.Invoke(this, "Settings reset to defaults.");
    }

    [RelayCommand]
    public void OpenLogsFolder() => _dialogService.OpenPathInExplorer(_appPaths.LogsDirectory);

    [RelayCommand]
    public void OpenDataFolder() => _dialogService.OpenPathInExplorer(_appPaths.DataDirectory);
}

public sealed record HelpTopic(string Title, string Content);

public partial class HelpViewModel : ObservableObject
{
    public IReadOnlyList<HelpTopic> Topics { get; } =
    [
        new("Getting Started",
            "1. Click 'Import Image' (or drag & drop photos directly into the window).\n" +
            "2. Choose Text, Logo, Image, or Repeating Watermark from the left sidebar.\n" +
            "3. Drag watermarks directly on the live preview canvas with magnetic snap guides.\n" +
            "4. Check Before / After comparison in Image Preview.\n" +
            "5. Click Export Image (or switch to Batch Watermark to protect hundreds of photos at once).\n\n" +
            "Your original source images are NEVER overwritten by default."),
        new("How to Add Text Watermarks",
            "Open Text Watermark to edit single or multi-line copyright text, choose any installed font, adjust bold/italic/underline, opacity, character spacing, line spacing, wrapping, rotation, drop shadow, outline/stroke, gradient text, or a rounded label background."),
        new("How to Add Logo Watermarks",
            "Open Logo Watermark and import a transparent PNG, WEBP, JPG, or safe vector SVG logo. Original alpha channels are preserved automatically. Adjust scale, aspect lock, opacity, rotation, silhouette outline, shadow, background card, or border. Save frequently used logos to Brand Kit."),
        new("How to Create Repeating Watermarks",
            "Open Repeating Watermark to apply diagonal, horizontal, vertical, or custom-angle tiled patterns using text or logo layers. Spacing scales consistently relative to each image's dimensions so batch jobs look uniform across mixed resolutions."),
        new("How to Process Multiple Images (Batch)",
            "Open Batch Watermark, add individual files or entire folders (hundreds of images supported safely via memory-aware bounded concurrency), optionally assign different templates per item, set filename templates ({prefix}{name}{suffix}_{seq:000}), choose Skip/AutoRename/Overwrite, and click Start Batch. You can Pause, Resume, Cancel, or Retry Failed items anytime."),
        new("How to Save Templates & Brand Kit",
            "Save your current watermark layer stack as a reusable template in Template Library, duplicate or rename templates, and export/import validated JSON templates. Store company logos (referenced without duplicating files), signatures, colors, and fonts inside Brand Kit."),
        new("How to Export Images & Metadata",
            "Export with genuine encoders for JPG, JPEG, PNG, WEBP, BMP, and TIFF. Choose whether to Preserve All metadata, Remove GPS Only (recommended for privacy), or Remove All metadata. JPEG does not support transparency, so Photo Watermark Pro asks for confirmation before flattening transparent images."),
        new("Troubleshooting & FAQ",
            "• Why does a logo look blurry? Use a higher-resolution transparent PNG or vector SVG.\n" +
            "• Why did JPEG ask about transparency? JPEG lacks an alpha channel; export as PNG, WEBP, or TIFF to retain transparency.\n" +
            "• Where are my files saved? By default in Pictures\\Photo Watermark Pro.\n" +
            "• Does this app upload photos? NO. Processing is 100% local and offline.\n" +
            "• Need help? Email support@nitaistudio.org or visit https://www.nitaistudio.org.")
    ];

    [ObservableProperty] private HelpTopic _selectedTopic;

    public string AppName => AppIdentity.ApplicationName;
    public string Tagline => AppIdentity.Tagline;
    public string Developer => AppIdentity.Developer;
    public string Website => AppIdentity.Website;
    public string SupportEmail => AppIdentity.SupportEmail;
    public string Version => AppIdentity.Version;
    public string PackageIdentityName => AppIdentity.PackageIdentityName;
    public string PackagePublisher => AppIdentity.PackagePublisher;
    public string PublisherDisplayName => AppIdentity.PublisherDisplayName;
    public string PackageFamilyName => AppIdentity.PackageFamilyName;
    public string PackageSid => AppIdentity.PackageSid;

    public HelpViewModel()
    {
        _selectedTopic = Topics[0];
    }
}
