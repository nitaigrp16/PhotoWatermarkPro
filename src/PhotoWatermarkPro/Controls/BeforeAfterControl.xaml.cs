using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PhotoWatermarkPro.Core.Models;

namespace PhotoWatermarkPro.Controls;

public partial class BeforeAfterControl : UserControl
{
    public static readonly DependencyProperty BeforeImageProperty =
        DependencyProperty.Register(nameof(BeforeImage), typeof(BitmapSource), typeof(BeforeAfterControl), new PropertyMetadata(null));

    public static readonly DependencyProperty AfterImageProperty =
        DependencyProperty.Register(nameof(AfterImage), typeof(BitmapSource), typeof(BeforeAfterControl), new PropertyMetadata(null));

    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.Register(nameof(Mode), typeof(PreviewComparisonMode), typeof(BeforeAfterControl),
            new PropertyMetadata(PreviewComparisonMode.BeforeAfterSlider, (d, _) => ((BeforeAfterControl)d).UpdateSplitVisuals()));

    public static readonly DependencyProperty SplitFractionProperty =
        DependencyProperty.Register(nameof(SplitFraction), typeof(double), typeof(BeforeAfterControl),
            new PropertyMetadata(0.5, (d, _) => ((BeforeAfterControl)d).UpdateSplitVisuals()));

    public static readonly DependencyProperty ZoomTransformProperty =
        DependencyProperty.Register(nameof(ZoomTransform), typeof(Transform), typeof(BeforeAfterControl),
            new PropertyMetadata(Transform.Identity));

    public BitmapSource? BeforeImage { get => (BitmapSource?)GetValue(BeforeImageProperty); set => SetValue(BeforeImageProperty, value); }
    public BitmapSource? AfterImage { get => (BitmapSource?)GetValue(AfterImageProperty); set => SetValue(AfterImageProperty, value); }
    public PreviewComparisonMode Mode { get => (PreviewComparisonMode)GetValue(ModeProperty); set => SetValue(ModeProperty, value); }
    public double SplitFraction { get => (double)GetValue(SplitFractionProperty); set => SetValue(SplitFractionProperty, value); }
    public Transform ZoomTransform { get => (Transform)GetValue(ZoomTransformProperty); set => SetValue(ZoomTransformProperty, value); }

    private bool _dragging;

    public BeforeAfterControl()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateSplitVisuals();
    }

    private void OnSliderHostSizeChanged(object sender, SizeChangedEventArgs e) => UpdateSplitVisuals();

    private void OnSliderPointerDown(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        SliderHost.CaptureMouse();
        SetSplitFromPointer(e.GetPosition(SliderHost));
    }

    private void OnSliderPointerMove(object sender, MouseEventArgs e)
    {
        if (_dragging)
            SetSplitFromPointer(e.GetPosition(SliderHost));
    }

    private void OnSliderPointerUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragging)
        {
            _dragging = false;
            SliderHost.ReleaseMouseCapture();
        }
    }

    private void SetSplitFromPointer(Point p)
    {
        if (SliderHost.ActualWidth <= 1) return;
        SplitFraction = Math.Clamp(p.X / SliderHost.ActualWidth, 0.02, 0.98);
    }

    private void UpdateSplitVisuals()
    {
        double w = SliderHost.ActualWidth;
        double h = SliderHost.ActualHeight;
        if (w <= 1 || h <= 1) return;

        double splitX = w * Math.Clamp(SplitFraction, 0.0, 1.0);
        BeforeClipRect.Rect = new Rect(0, 0, Math.Max(0, splitX - 16), Math.Max(0, h - 32));
        DividerLine.Height = h;
        Canvas.SetLeft(DividerLine, splitX - 1.25);
        Canvas.SetTop(DividerLine, 0);
        Canvas.SetLeft(DividerHandle, splitX - 17);
        Canvas.SetTop(DividerHandle, h / 2 - 17);
    }
}
