using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.ViewModels;

namespace PhotoWatermarkPro.Views;

public partial class ImagePreviewView : UserControl
{
    private double _zoom = 1.0;

    public ImagePreviewView() => InitializeComponent();

    private void OnModeSlider(object sender, RoutedEventArgs e) => SetMode(PreviewComparisonMode.BeforeAfterSlider);
    private void OnModeSide(object sender, RoutedEventArgs e) => SetMode(PreviewComparisonMode.SideBySide);
    private void OnModeOrig(object sender, RoutedEventArgs e) => SetMode(PreviewComparisonMode.Original);
    private void OnModeAfter(object sender, RoutedEventArgs e) => SetMode(PreviewComparisonMode.Watermarked);

    private void SetMode(PreviewComparisonMode mode)
    {
        if (DataContext is MainViewModel vm)
            vm.Workspace.ComparisonMode = mode;
    }

    private void OnZoomIn(object sender, RoutedEventArgs e) { _zoom = Math.Min(5.0, _zoom * 1.25); CompareCtrl.ZoomTransform = new ScaleTransform(_zoom, _zoom); }
    private void OnZoomOut(object sender, RoutedEventArgs e) { _zoom = Math.Max(0.25, _zoom / 1.25); CompareCtrl.ZoomTransform = new ScaleTransform(_zoom, _zoom); }
    private void OnZoomFit(object sender, RoutedEventArgs e) { _zoom = 1.0; CompareCtrl.ZoomTransform = Transform.Identity; }
}
