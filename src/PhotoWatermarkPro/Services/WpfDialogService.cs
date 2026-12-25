using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace PhotoWatermarkPro.Services;

public interface IDialogService
{
    string[] PickImageFiles(bool multiSelect = true);
    string? PickLogoFile();
    string? PickFolder(string title = "Select Folder");
    string? PickSaveFile(string filter, string defaultExt, string defaultFileName);
    string? PickOpenFile(string filter);
    bool Confirm(string title, string message);
    void ShowInfo(string title, string message);
    void ShowError(string title, string message);
    void OpenPathInExplorer(string path);
    void OpenFileDefault(string path);
    void OpenUrl(string url);
}

public sealed class WpfDialogService : IDialogService
{
    private const string ImageFilter = "Supported Images|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.tif;*.tiff;*.gif;*.ico|JPEG|*.jpg;*.jpeg|PNG|*.png|WEBP|*.webp|TIFF|*.tif;*.tiff|BMP|*.bmp|GIF|*.gif|ICO|*.ico|All Files|*.*";
    private const string LogoFilter = "Logo Images|*.png;*.webp;*.jpg;*.jpeg;*.svg;*.bmp;*.ico|Transparent PNG|*.png|Vector SVG|*.svg|All Files|*.*";

    public string[] PickImageFiles(bool multiSelect = true)
    {
        var dlg = new OpenFileDialog
        {
            Title = multiSelect ? "Import Images" : "Import Image",
            Filter = ImageFilter,
            Multiselect = multiSelect
        };
        return dlg.ShowDialog() == true ? dlg.FileNames : [];
    }

    public string? PickLogoFile()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Import Logo or Image Watermark",
            Filter = LogoFilter,
            Multiselect = false
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public string? PickFolder(string title = "Select Folder")
    {
        var dlg = new OpenFolderDialog { Title = title, Multiselect = false };
        return dlg.ShowDialog() == true ? dlg.FolderName : null;
    }

    public string? PickSaveFile(string filter, string defaultExt, string defaultFileName)
    {
        var dlg = new SaveFileDialog
        {
            Filter = filter,
            DefaultExt = defaultExt,
            FileName = defaultFileName,
            OverwritePrompt = true
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public string? PickOpenFile(string filter)
    {
        var dlg = new OpenFileDialog { Filter = filter, Multiselect = false };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public bool Confirm(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void ShowInfo(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowError(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);

    public void OpenPathInExplorer(string path)
    {
        try
        {
            if (File.Exists(path))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            else if (Directory.Exists(path))
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch { }
    }

    public void OpenFileDefault(string path)
    {
        try
        {
            if (File.Exists(path))
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch { }
    }

    public void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }
}
