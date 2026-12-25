using System.Windows;
using System.Windows.Controls;
using PhotoWatermarkPro.ViewModels;

namespace PhotoWatermarkPro.Views;

public partial class WatermarkEditorView : UserControl
{
    public WatermarkEditorView()
    {
        InitializeComponent();
        EditorCanvas.LayerSelected += (_, id) => (DataContext as MainViewModel)?.Workspace.SelectLayerById(id);
        EditorCanvas.LayerDragged += (_, args) => (DataContext as MainViewModel)?.Workspace.HandleCanvasLayerDrag(args.LayerId, args.NormalizedX, args.NormalizedY);
        EditorCanvas.LayerDragCompleted += (_, _) => (DataContext as MainViewModel)?.Workspace.CommitUndoPoint();
    }

    private void OnLayerToggleClick(object sender, RoutedEventArgs e) =>
        (DataContext as MainViewModel)?.Workspace.CommitChangeAndRender();

    private void OnExportOptionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.Workspace.UpdateMetadataWarning();
            vm.Workspace.ScheduleRender();
        }
    }

    private void OnZoomIn(object sender, RoutedEventArgs e) => EditorCanvas.AdjustZoom(1.2);
    private void OnZoomOut(object sender, RoutedEventArgs e) => EditorCanvas.AdjustZoom(1.0 / 1.2);
    private void OnZoomFit(object sender, RoutedEventArgs e) => EditorCanvas.ResetView();
    private void OnZoom100(object sender, RoutedEventArgs e) => EditorCanvas.SetActualPixels();
}
