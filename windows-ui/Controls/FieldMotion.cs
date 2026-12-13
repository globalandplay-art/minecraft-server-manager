using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Msl.Desktop.Services;

namespace Msl.Desktop.Controls;

public static class FieldMotion
{
    private static bool Enabled => UiMotion.AnimationsEnabled && !SystemParameters.HighContrast;
    public static readonly DependencyProperty ExpandedProperty = DependencyProperty.RegisterAttached(
        "Expanded", typeof(bool), typeof(FieldMotion), new PropertyMetadata(false, ChangePopup));
    public static void SetExpanded(DependencyObject d, bool value) => d.SetValue(ExpandedProperty,value);
    public static bool GetExpanded(DependencyObject d) => (bool)d.GetValue(ExpandedProperty);
    public static readonly DependencyProperty MarkedProperty = DependencyProperty.RegisterAttached(
        "Marked", typeof(bool?), typeof(FieldMotion), new PropertyMetadata(false, ChangeMark));
    public static void SetMarked(DependencyObject d, bool? value) => d.SetValue(MarkedProperty,value);
    public static bool? GetMarked(DependencyObject d) => (bool?)d.GetValue(MarkedProperty);

    public static readonly DependencyProperty IntensityProperty = DependencyProperty.RegisterAttached(
        "Intensity", typeof(double), typeof(FieldMotion), new PropertyMetadata(0d, ChangeIntensity));
    public static void SetIntensity(DependencyObject d, double value) => d.SetValue(IntensityProperty,value);
    public static double GetIntensity(DependencyObject d) => (double)d.GetValue(IntensityProperty);

    private static void ChangeIntensity(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var tint = (FrameworkElement)d;
        double from = tint.Opacity, to = (double)e.NewValue;
        if (SystemParameters.HighContrast) to = 0;
        tint.Opacity = to;
        tint.BeginAnimation(UIElement.OpacityProperty, Enabled && tint.IsLoaded
            ? Tween(from, to, to > from ? SurfaceMotion.Enter : SurfaceMotion.Leave) : null, HandoffBehavior.SnapshotAndReplace);
    }

    static DoubleAnimation Tween(double from, double to, int ms) =>
        new(from,to,new Duration(TimeSpan.FromMilliseconds(ms))) {
            FillBehavior = FillBehavior.Stop, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

    static void ChangeMark(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var tick = (System.Windows.Shapes.Path)d;
        double to = e.NewValue is true ? 0 : 10;
        double from = tick.StrokeDashOffset;
        tick.StrokeDashOffset = to;
        tick.BeginAnimation(Shape.StrokeDashOffsetProperty, Enabled && tick.IsLoaded ? Tween(from,to,to == 0 ? 170 : 110) : null);
    }

    static void ChangePopup(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var popup = (Popup)d;
        bool open = (bool)e.NewValue;
        if (popup.Child is not FrameworkElement body) { popup.IsOpen = open; return; }
        var shift = body.RenderTransform as TranslateTransform ?? new TranslateTransform();
        body.RenderTransform = shift;
        double opacity = popup.IsOpen ? body.Opacity : 0;
        double y = popup.IsOpen ? shift.Y : -8;
        body.IsHitTestVisible = open;
        if (open) popup.IsOpen = true;
        body.Opacity = open ? 1 : 0;
        shift.Y = open ? 0 : -8;
        if (!Enabled || !popup.IsOpen || (!open && !body.IsLoaded))
        {
            body.BeginAnimation(UIElement.OpacityProperty,null);
            shift.BeginAnimation(TranslateTransform.YProperty,null);
            popup.IsOpen = open;
            return;
        }
        int duration = open ? 155 : 110;
        var fade = Tween(opacity, open ? 1 : 0, duration);
        if (!open) fade.Completed += (_,_) => { if (!GetExpanded(popup)) popup.IsOpen = false; };
        shift.BeginAnimation(TranslateTransform.YProperty,Tween(y,open ? 0 : -8,duration));
        body.BeginAnimation(UIElement.OpacityProperty,fade);
    }
}
