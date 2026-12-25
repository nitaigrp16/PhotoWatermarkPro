using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhotoWatermarkPro.Core.Identity;
using PhotoWatermarkPro.Core.Localization;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Services;

namespace PhotoWatermarkPro.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IThemeService _themeService;
    private readonly ILocalizationService _localizationService;
    private readonly IDialogService _dialogService;

    public WorkspaceViewModel Workspace { get; }
    public DashboardViewModel Dashboard { get; }
    public BatchViewModel Batch { get; }
    public TemplatesViewModel Templates { get; }
    public BrandKitViewModel BrandKit { get; }
    public HistoryViewModel History { get; }
    public SettingsViewModel Settings { get; }
    public HelpViewModel Help { get; }

    public ObservableCollection<NavItem> NavigationItems { get; }

    [ObservableProperty] private NavPage _currentPage = NavPage.Dashboard;
    [ObservableProperty] private string _toastMessage = string.Empty;
    [ObservableProperty] private bool _isToastVisible;
    [ObservableProperty] private bool _isFullScreenPreview;

    public string WindowTitle => $"{AppIdentity.ApplicationName} — {AppIdentity.Tagline} ({AppIdentity.Developer})";

    public MainViewModel(
        WorkspaceViewModel workspace,
        DashboardViewModel dashboard,
        BatchViewModel batch,
        TemplatesViewModel templates,
        BrandKitViewModel brandKit,
        HistoryViewModel history,
        SettingsViewModel settings,
        HelpViewModel help,
        IThemeService themeService,
        ILocalizationService localizationService,
        IDialogService dialogService)
    {
        Workspace = workspace;
        Dashboard = dashboard;
        Batch = batch;
        Templates = templates;
        BrandKit = brandKit;
        History = history;
        Settings = settings;
        Help = help;
        _themeService = themeService;
        _localizationService = localizationService;
        _dialogService = dialogService;

        NavigationItems =
        [
            new(NavPage.Dashboard, "Dashboard", "⌂", "Nav.Dashboard"),
            new(NavPage.WatermarkEditor, "Watermark Editor", "✎", "Nav.WatermarkEditor"),
            new(NavPage.TextWatermark, "Text Watermark", "T", "Nav.TextWatermark"),
            new(NavPage.LogoWatermark, "Logo Watermark", "◈", "Nav.LogoWatermark"),
            new(NavPage.ImageWatermark, "Image Watermark", "▣", "Nav.ImageWatermark"),
            new(NavPage.BatchWatermark, "Batch Watermark", "▤", "Nav.BatchWatermark"),
            new(NavPage.RepeatingWatermark, "Repeating Watermark", "▦", "Nav.RepeatingWatermark"),
            new(NavPage.TemplateLibrary, "Template Library", "◫", "Nav.TemplateLibrary"),
            new(NavPage.BrandKit, "Brand Kit", "★", "Nav.BrandKit"),
            new(NavPage.ImagePreview, "Image Preview", "◐", "Nav.ImagePreview"),
            new(NavPage.ProcessingHistory, "Processing History", "◷", "Nav.ProcessingHistory"),
            new(NavPage.Settings, "Settings", "⚙", "Nav.Settings"),
            new(NavPage.HelpSupport, "Help & Support", "?", "Nav.HelpSupport"),
            new(NavPage.About, "About Photo Watermark Pro", "ℹ", "Nav.About")
        ];

        // Wire cross-VM toast notifications and live refreshes
        Workspace.ToastRequested += (_, msg) => ShowToast(msg);
        Batch.ToastRequested += (_, msg) => ShowToast(msg);
        Templates.ToastRequested += (_, msg) => ShowToast(msg);
        BrandKit.ToastRequested += (_, msg) => ShowToast(msg);
        History.ToastRequested += (_, msg) => ShowToast(msg);
        Settings.ToastRequested += (_, msg) => ShowToast(msg);

        Workspace.ExportCompleted += (_, _) => { Dashboard.Refresh(); History.Refresh(); };
        Batch.BatchCompleted += (_, _) => { Dashboard.Refresh(); History.Refresh(); };
        Templates.TemplatesChanged += (_, _) => { Batch.RefreshTemplates(); Dashboard.Refresh(); };
        _localizationService.LanguageChanged += (_, _) => RefreshLocalizedNav();

        _themeService.ApplyTheme(Settings.Settings.Theme);
        _localizationService.SetLanguage(Settings.Settings.Language);
    }

    [RelayCommand]
    public void Navigate(NavPage page)
    {
        CurrentPage = page;
        if (page == NavPage.Dashboard) Dashboard.Refresh();
        else if (page == NavPage.ProcessingHistory) History.Refresh();
        else if (page == NavPage.TemplateLibrary) Templates.Refresh();
        else if (page == NavPage.BrandKit) BrandKit.Refresh();
        else if (page == NavPage.RepeatingWatermark) Workspace.EnsureRepeatingLayer();
        else if (page == NavPage.BatchWatermark) Batch.RefreshTemplates();
    }

    [RelayCommand]
    public void QuickTextWatermark()
    {
        Workspace.AddTextLayer();
        Navigate(NavPage.TextWatermark);
    }

    [RelayCommand]
    public void QuickLogoWatermark()
    {
        Navigate(NavPage.LogoWatermark);
        Workspace.AddLogoLayer();
    }

    [RelayCommand]
    public void QuickBatchWatermark() => Navigate(NavPage.BatchWatermark);

    [RelayCommand]
    public void QuickRepeatingWatermark()
    {
        Workspace.EnsureRepeatingLayer();
        Navigate(NavPage.RepeatingWatermark);
    }

    [RelayCommand]
    public void CycleTheme()
    {
        var next = Settings.Settings.Theme switch
        {
            ThemeMode.Dark => ThemeMode.Light,
            ThemeMode.Light => ThemeMode.System,
            _ => ThemeMode.Dark
        };
        Settings.Settings.Theme = next;
        Settings.Save();
        ShowToast($"Theme switched to {next}");
    }

    [RelayCommand]
    public void OpenWebsite() => _dialogService.OpenUrl(AppIdentity.Website);

    [RelayCommand]
    public void ContactSupport() => _dialogService.OpenUrl($"mailto:{AppIdentity.SupportEmail}?subject=Photo%20Watermark%20Pro%20Support");

    [RelayCommand]
    public void ToggleFullScreenPreview() => IsFullScreenPreview = !IsFullScreenPreview;

    public async void ShowToast(string message)
    {
        ToastMessage = message;
        IsToastVisible = true;
        await Task.Delay(3200);
        if (ToastMessage == message)
            IsToastVisible = false;
    }

    private void RefreshLocalizedNav()
    {
        foreach (var item in NavigationItems)
            item.Title = _localizationService.GetString(item.LocKey, item.Title);
    }
}
