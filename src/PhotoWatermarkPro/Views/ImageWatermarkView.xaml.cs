using System.Windows.Controls;
using PhotoWatermarkPro.ViewModels;

namespace PhotoWatermarkPro.Views;

public partial class ImageWatermarkView : UserControl
{
    public ImageWatermarkView()
    {
        InitializeComponent();
        ImgCanvas.LayerSelected += (_, id) => (DataContext as MainViewModel)?.Workspace.SelectLayerById(id);
        ImgCanvas.LayerDragged += (_, args) => (DataContext as MainViewModel)?.Workspace.HandleCanvasLayerDrag(args.LayerId, args.NormalizedX, args.NormalizedY);
        ImgCanvas.LayerDragCompleted += (_, _) => (DataContext as MainViewModel)?.Workspace.CommitUndoPoint();
    }
}
