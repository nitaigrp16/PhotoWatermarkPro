using System.IO;
using System.Windows;
using System.Windows.Controls;
using PhotoWatermarkPro.ViewModels;

namespace PhotoWatermarkPro.Views;

public partial class LogoWatermarkView : UserControl
{
    public LogoWatermarkView()
    {
        InitializeComponent();
        LogoCanvas.LayerSelected += (_, id) => (DataContext as MainViewModel)?.Workspace.SelectLayerById(id);
        LogoCanvas.LayerDragged += (_, args) => (DataContext as MainViewModel)?.Workspace.HandleCanvasLayerDrag(args.LayerId, args.NormalizedX, args.NormalizedY);
        LogoCanvas.LayerDragCompleted += (_, _) => (DataContext as MainViewModel)?.Workspace.CommitUndoPoint();
    }

    private void OnLogoDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0 && File.Exists(files[0]))
        {
            (DataContext as MainViewModel)?.Workspace.AddOrReplaceLogo(files[0], addNew: true);
            e.Handled = true;
        }
    }
}
