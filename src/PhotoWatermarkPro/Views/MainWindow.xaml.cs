using System.IO;
using System.Windows;
using System.Windows.Controls;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.ViewModels;

namespace PhotoWatermarkPro.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _vm = viewModel;
        DataContext = _vm;
        Loaded += (_, _) => SyncNavCheckedState();
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.CurrentPage))
                SyncNavCheckedState();
        };
    }

    private void OnNavClick(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.Tag is NavPage page)
            _vm.Navigate(page);
    }

    private void SyncNavCheckedState()
    {
        foreach (var rb in FindLogicalChildren<RadioButton>(this).Where(r => r.GroupName == "MainNav"))
        {
            rb.IsChecked = rb.Tag is NavPage page && page == _vm.CurrentPage;
        }
    }

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnWindowDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (dropped is null || dropped.Length == 0) return;

        var expanded = new List<string>();
        foreach (var path in dropped)
        {
            if (Directory.Exists(path))
            {
                string[] exts = [".jpg", ".jpeg", ".png", ".webp", ".bmp", ".tif", ".tiff", ".gif", ".ico"];
                expanded.AddRange(Directory.EnumerateFiles(path, "*.*", SearchOption.AllDirectories)
                    .Where(f => exts.Contains(Path.GetExtension(f).ToLowerInvariant())));
            }
            else if (File.Exists(path))
            {
                expanded.Add(path);
            }
        }

        if (expanded.Count == 0) return;

        if (_vm.CurrentPage == NavPage.LogoWatermark && expanded.Count == 1)
        {
            _vm.Workspace.AddOrReplaceLogo(expanded[0], addNew: true);
        }
        else if (expanded.Count == 1 && expanded[0].EndsWith(".pwpproj", StringComparison.OrdinalIgnoreCase))
        {
            _vm.Workspace.LoadProjectFile(expanded[0]);
            _vm.Navigate(NavPage.WatermarkEditor);
        }
        else if (expanded.Count == 1 && _vm.CurrentPage != NavPage.BatchWatermark)
        {
            _vm.Workspace.LoadImageFile(expanded[0]);
            if (_vm.CurrentPage == NavPage.Dashboard)
                _vm.Navigate(NavPage.WatermarkEditor);
        }
        else
        {
            _vm.Batch.AddPaths(expanded);
            _vm.Navigate(NavPage.BatchWatermark);
        }
    }

    private static IEnumerable<T> FindLogicalChildren<T>(DependencyObject root) where T : DependencyObject
    {
        var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T typed) yield return typed;
            foreach (var sub in FindLogicalChildren<T>(child)) yield return sub;
        }
    }
}
