using System.Windows;
using System.Windows.Controls;
using PhotoWatermarkPro.ViewModels;

namespace PhotoWatermarkPro.Views;

public partial class TextWatermarkView : UserControl
{
    public TextWatermarkView()
    {
        InitializeComponent();
        TextCanvas.LayerSelected += (_, id) => (DataContext as MainViewModel)?.Workspace.SelectLayerById(id);
        TextCanvas.LayerDragged += (_, args) => (DataContext as MainViewModel)?.Workspace.HandleCanvasLayerDrag(args.LayerId, args.NormalizedX, args.NormalizedY);
        TextCanvas.LayerDragCompleted += (_, _) => (DataContext as MainViewModel)?.Workspace.CommitUndoPoint();
    }

    private void OnQuickColor(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string hex && DataContext is MainViewModel vm)
            vm.Workspace.SelectedTextColorHex = hex;
    }
}
