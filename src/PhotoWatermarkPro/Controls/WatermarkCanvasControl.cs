using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.WatermarkEngine;
using SkiaSharp;

namespace PhotoWatermarkPro.Controls;

/// <summary>
/// Interactive WYSIWYG watermark canvas supporting:
/// - Live rendered image preview (identical pipeline to final export)
/// - Direct drag positioning of selected/hit-tested watermark layer
/// - Snap-to-center / rule-of-thirds / safe-margin guides
/// - Zoom in/out (Ctrl+Wheel), Fit to Screen, Actual Pixels (100%), and Pan (Middle-drag / Space+drag / Alt-drag)
/// - Checkerboard transparency backdrop for PNG/WEBP/TIFF alpha images
/// </summary>
public sealed class WatermarkCanvasControl : FrameworkElement
{
    public static readonly DependencyProperty ImageSourceProperty =
        DependencyProperty.Register(nameof(ImageSource), typeof(BitmapSource), typeof(WatermarkCanvasControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnImageChanged));

    public static readonly DependencyProperty LayerBoundsListProperty =
        DependencyProperty.Register(nameof(LayerBoundsList), typeof(IReadOnlyList<LayerBounds>), typeof(WatermarkCanvasControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SelectedLayerIdProperty =
        DependencyProperty.Register(nameof(SelectedLayerId), typeof(string), typeof(WatermarkCanvasControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ZoomLevelProperty =
        DependencyProperty.Register(nameof(ZoomLevel), typeof(double), typeof(WatermarkCanvasControl),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsFitModeProperty =
        DependencyProperty.Register(nameof(IsFitMode), typeof(bool), typeof(WatermarkCanvasControl),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowGuidesProperty =
        DependencyProperty.Register(nameof(ShowGuides), typeof(bool), typeof(WatermarkCanvasControl),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SnapEnabledProperty =
        DependencyProperty.Register(nameof(SnapEnabled), typeof(bool), typeof(WatermarkCanvasControl),
            new FrameworkPropertyMetadata(true));

    public static readonly DependencyProperty SnapThresholdPixelsProperty =
        DependencyProperty.Register(nameof(SnapThresholdPixels), typeof(double), typeof(WatermarkCanvasControl),
            new FrameworkPropertyMetadata(12.0));

    public static readonly DependencyProperty SafeMarginPercentProperty =
        DependencyProperty.Register(nameof(SafeMarginPercent), typeof(double), typeof(WatermarkCanvasControl),
            new FrameworkPropertyMetadata(4.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SafeDragEnabledProperty =
        DependencyProperty.Register(nameof(SafeDragEnabled), typeof(bool), typeof(WatermarkCanvasControl),
            new FrameworkPropertyMetadata(true));

    public BitmapSource? ImageSource { get => (BitmapSource?)GetValue(ImageSourceProperty); set => SetValue(ImageSourceProperty, value); }
    public IReadOnlyList<LayerBounds>? LayerBoundsList { get => (IReadOnlyList<LayerBounds>?)GetValue(LayerBoundsListProperty); set => SetValue(LayerBoundsListProperty, value); }
    public string? SelectedLayerId { get => (string?)GetValue(SelectedLayerIdProperty); set => SetValue(SelectedLayerIdProperty, value); }
    public double ZoomLevel { get => (double)GetValue(ZoomLevelProperty); set => SetValue(ZoomLevelProperty, value); }
    public bool IsFitMode { get => (bool)GetValue(IsFitModeProperty); set => SetValue(IsFitModeProperty, value); }
    public bool ShowGuides { get => (bool)GetValue(ShowGuidesProperty); set => SetValue(ShowGuidesProperty, value); }
    public bool SnapEnabled { get => (bool)GetValue(SnapEnabledProperty); set => SetValue(SnapEnabledProperty, value); }
    public double SnapThresholdPixels { get => (double)GetValue(SnapThresholdPixelsProperty); set => SetValue(SnapThresholdPixelsProperty, value); }
    public double SafeMarginPercent { get => (double)GetValue(SafeMarginPercentProperty); set => SetValue(SafeMarginPercentProperty, value); }
    public bool SafeDragEnabled { get => (bool)GetValue(SafeDragEnabledProperty); set => SetValue(SafeDragEnabledProperty, value); }

    public event EventHandler<string>? LayerSelected;
    public event EventHandler<(string LayerId, double NormalizedX, double NormalizedY)>? LayerDragged;
    public event EventHandler? LayerDragCompleted;

    private Vector _panOffset;
    private bool _isPanning;
    private bool _isDraggingLayer;
    private Point _lastPointer;
    private string? _activeDragLayerId;
    private double? _activeGuideX;
    private double? _activeGuideY;
    private Rect _renderedImageRect;

    private static readonly DrawingBrush CheckerBrush = CreateCheckerBrush();

    public WatermarkCanvasControl()
    {
        ClipToBounds = true;
        Focusable = true;
        Cursor = Cursors.Cross;
    }

    public void ResetView()
    {
        _panOffset = default;
        IsFitMode = true;
        ZoomLevel = 1.0;
        InvalidateVisual();
    }

    public void SetActualPixels()
    {
        _panOffset = default;
        IsFitMode = false;
        ZoomLevel = 1.0;
        InvalidateVisual();
    }

    public void AdjustZoom(double factor)
    {
        IsFitMode = false;
        ZoomLevel = Math.Clamp(ZoomLevel * factor, 0.1, 8.0);
        InvalidateVisual();
    }

    private static void OnImageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WatermarkCanvasControl ctrl)
            ctrl.InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(TryFindResource("BgCanvasBrush") as Brush ?? Brushes.Black, null, bounds);

        var img = ImageSource;
        if (img is null || img.PixelWidth <= 0 || img.PixelHeight <= 0)
            return;

        double pad = 20;
        double availW = Math.Max(10, ActualWidth - pad * 2);
        double availH = Math.Max(10, ActualHeight - pad * 2);

        double drawW;
        double drawH;
        if (IsFitMode)
        {
            double fitScale = Math.Min(availW / img.PixelWidth, availH / img.PixelHeight);
            drawW = img.PixelWidth * fitScale;
            drawH = img.PixelHeight * fitScale;
        }
        else
        {
            drawW = img.PixelWidth * ZoomLevel;
            drawH = img.PixelHeight * ZoomLevel;
        }

        double x = (ActualWidth - drawW) / 2.0 + _panOffset.X;
        double y = (ActualHeight - drawH) / 2.0 + _panOffset.Y;
        _renderedImageRect = new Rect(x, y, drawW, drawH);

        // Soft frame + checkerboard for transparency
        var borderPen = new Pen(new SolidColorBrush(Color.FromArgb(90, 120, 160, 220)), 1);
        dc.DrawRectangle(CheckerBrush, borderPen, _renderedImageRect);

        // Draw actual watermarked bitmap
        dc.DrawImage(img, _renderedImageRect);

        double scaleX = drawW / img.PixelWidth;
        double scaleY = drawH / img.PixelHeight;

        // Safe margin guide & subtle center cross when enabled
        if (ShowGuides && (_isDraggingLayer || SelectedLayerId is not null))
        {
            double marginPx = Math.Min(img.PixelWidth, img.PixelHeight) * SafeMarginPercent / 100.0;
            var safeRect = new Rect(
                x + marginPx * scaleX,
                y + marginPx * scaleY,
                Math.Max(0, drawW - marginPx * scaleX * 2),
                Math.Max(0, drawH - marginPx * scaleY * 2));
            var safePen = new Pen(new SolidColorBrush(Color.FromArgb(75, 255, 200, 21)), 1) { DashStyle = DashStyles.Dash };
            dc.DrawRectangle(null, safePen, safeRect);

            if (_isDraggingLayer)
            {
                var centerPen = new Pen(new SolidColorBrush(Color.FromArgb(95, 66, 144, 255)), 1) { DashStyle = DashStyles.Dot };
                dc.DrawLine(centerPen, new Point(x + drawW / 2, y), new Point(x + drawW / 2, y + drawH));
                dc.DrawLine(centerPen, new Point(x, y + drawH / 2), new Point(x + drawW, y + drawH / 2));
            }
        }

        // Active magnetic snap guides
        if (_isDraggingLayer)
        {
            var snapPen = new Pen(new SolidColorBrush(Color.FromArgb(230, 255, 200, 21)), 1.5);
            if (_activeGuideX.HasValue)
            {
                double gx = x + _activeGuideX.Value * drawW;
                dc.DrawLine(snapPen, new Point(gx, y), new Point(gx, y + drawH));
            }
            if (_activeGuideY.HasValue)
            {
                double gy = y + _activeGuideY.Value * drawH;
                dc.DrawLine(snapPen, new Point(x, gy), new Point(x + drawW, gy));
            }
        }

        // Draw selection outline around the selected non-repeating watermark layer
        if (LayerBoundsList is not null && !string.IsNullOrEmpty(SelectedLayerId))
        {
            var sel = LayerBoundsList.FirstOrDefault(b => b.LayerId == SelectedLayerId && !b.IsRepeating);
            if (sel is not null && !sel.Bounds.IsEmpty)
            {
                var selRect = new Rect(
                    x + sel.Bounds.Left * scaleX,
                    y + sel.Bounds.Top * scaleY,
                    sel.Bounds.Width * scaleX,
                    sel.Bounds.Height * scaleY);
                var selPen = new Pen(new SolidColorBrush(Color.FromArgb(215, 255, 200, 21)), 1.5) { DashStyle = new DashStyle([5, 3], 0) };
                dc.DrawRectangle(null, selPen, selRect);

                // Corner handles
                var handleBrush = new SolidColorBrush(Color.FromRgb(255, 200, 21));
                double hs = 6;
                foreach (var pt in new[] { selRect.TopLeft, selRect.TopRight, selRect.BottomLeft, selRect.BottomRight })
                {
                    dc.DrawEllipse(handleBrush, null, pt, hs / 2, hs / 2);
                }
            }
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        var pos = e.GetPosition(this);
        _lastPointer = pos;

        if (e.ChangedButton == MouseButton.Middle || (e.ChangedButton == MouseButton.Left && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)))
        {
            _isPanning = true;
            CaptureMouse();
            Cursor = Cursors.Hand;
            e.Handled = true;
            return;
        }

        if (e.ChangedButton == MouseButton.Left && SafeDragEnabled && ImageSource is not null && _renderedImageRect.Contains(pos))
        {
            double imgX = (pos.X - _renderedImageRect.X) / _renderedImageRect.Width * ImageSource.PixelWidth;
            double imgY = (pos.Y - _renderedImageRect.Y) / _renderedImageRect.Height * ImageSource.PixelHeight;

            // Hit-test topmost non-repeating layer first
            var hit = LayerBoundsList?
                .Where(b => !b.IsRepeating && !b.Bounds.IsEmpty)
                .Reverse()
                .FirstOrDefault(b => imgX >= b.Bounds.Left - 14 && imgX <= b.Bounds.Right + 14 &&
                                     imgY >= b.Bounds.Top - 14 && imgY <= b.Bounds.Bottom + 14);

            if (hit is not null)
            {
                _activeDragLayerId = hit.LayerId;
                SelectedLayerId = hit.LayerId;
                LayerSelected?.Invoke(this, hit.LayerId);
                _isDraggingLayer = true;
                CaptureMouse();
                Cursor = Cursors.SizeAll;
                e.Handled = true;
                return;
            }

            // Allow dragging selected layer directly to clicked spot
            if (!string.IsNullOrEmpty(SelectedLayerId))
            {
                _activeDragLayerId = SelectedLayerId;
                _isDraggingLayer = true;
                CaptureMouse();
                EmitLayerDrag(pos);
                Cursor = Cursors.SizeAll;
                e.Handled = true;
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var pos = e.GetPosition(this);

        if (_isPanning)
        {
            _panOffset += pos - _lastPointer;
            _lastPointer = pos;
            InvalidateVisual();
            return;
        }

        if (_isDraggingLayer && _activeDragLayerId is not null)
        {
            EmitLayerDrag(pos);
            _lastPointer = pos;
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (_isPanning)
        {
            _isPanning = false;
            ReleaseMouseCapture();
            Cursor = Cursors.Cross;
        }
        if (_isDraggingLayer)
        {
            _isDraggingLayer = false;
            _activeDragLayerId = null;
            _activeGuideX = null;
            _activeGuideY = null;
            ReleaseMouseCapture();
            Cursor = Cursors.Cross;
            InvalidateVisual();
            LayerDragCompleted?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || !IsFitMode)
        {
            AdjustZoom(e.Delta > 0 ? 1.15 : 1.0 / 1.15);
            e.Handled = true;
        }
    }

    private void EmitLayerDrag(Point pos)
    {
        if (ImageSource is null || _renderedImageRect.Width <= 1 || _renderedImageRect.Height <= 1 || _activeDragLayerId is null)
            return;

        double nx = Math.Clamp((pos.X - _renderedImageRect.X) / _renderedImageRect.Width, 0.0, 1.0);
        double ny = Math.Clamp((pos.Y - _renderedImageRect.Y) / _renderedImageRect.Height, 0.0, 1.0);

        if (SnapEnabled)
        {
            var snap = PositionCalculator.ApplySnapToGuides(nx, ny, ImageSource.PixelWidth, ImageSource.PixelHeight, SafeMarginPercent, SnapThresholdPixels);
            nx = snap.NormalizedX;
            ny = snap.NormalizedY;
            _activeGuideX = snap.VerticalGuideX;
            _activeGuideY = snap.HorizontalGuideY;
        }
        else
        {
            _activeGuideX = null;
            _activeGuideY = null;
        }

        LayerDragged?.Invoke(this, (_activeDragLayerId, nx, ny));
        InvalidateVisual();
    }

    private static DrawingBrush CreateCheckerBrush()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(26, 35, 51)), null, new RectangleGeometry(new Rect(0, 0, 16, 16))));
        var light = new SolidColorBrush(Color.FromRgb(38, 50, 72));
        group.Children.Add(new GeometryDrawing(light, null, new RectangleGeometry(new Rect(0, 0, 8, 8))));
        group.Children.Add(new GeometryDrawing(light, null, new RectangleGeometry(new Rect(8, 8, 8, 8))));
        return new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 16, 16),
            ViewportUnits = BrushMappingMode.Absolute
        };
    }
}
