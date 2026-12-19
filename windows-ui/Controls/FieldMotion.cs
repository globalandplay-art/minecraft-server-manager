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
            ? Tween(from, to, to > from ? 100 : 180) : null, HandoffBehavior.SnapshotAndReplace);
    }

    static DoubleAnimation Tween(double from, double to, int ms) =>
        new(from,to,new Duration(TimeSpan.FromMilliseconds(ms))) {
            FillBehavior = FillBehavior.Stop, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

    // Scale only the indicator. The hit target and label stay fixed.
    public static readonly DependencyProperty PressedProperty = DependencyProperty.RegisterAttached(
        "Pressed", typeof(bool), typeof(FieldMotion), new PropertyMetadata(false, OnPressed));
    public static void SetPressed(DependencyObject d, bool value) => d.SetValue(PressedProperty, value);
    public static bool GetPressed(DependencyObject d) => (bool)d.GetValue(PressedProperty);

    private static ScaleTransform Scale(FrameworkElement element)
    {
        if (element.RenderTransform is ScaleTransform { IsFrozen: false } scale) return scale;
        var result = new ScaleTransform();
        element.RenderTransform = result;
        return result;
    }

    private static void OnPressed(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var indicator = (FrameworkElement)d;
        bool radio = indicator.TemplatedParent is System.Windows.Controls.RadioButton;
        bool down = (bool)e.NewValue;
        var scale = Scale(indicator);
        double target = down ? (radio ? .68 : .65) : 1;
        foreach (var axis in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
        {
            double from = (double)scale.GetValue(axis);
            scale.SetValue(axis, target);
            if (!Enabled || !indicator.IsLoaded || !indicator.IsEnabled)
                scale.BeginAnimation(axis, null);
            else if (down)
                scale.BeginAnimation(axis, Tween(from, target, radio ? 100 : 110));
            else
            {
                var release = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                release.KeyFrames.Add(new LinearDoubleKeyFrame(from, TimeSpan.Zero));
                release.KeyFrames.Add(new EasingDoubleKeyFrame(radio ? 1.06 : 1.07,
                    TimeSpan.FromMilliseconds(radio ? 120 : 130), new CubicEase { EasingMode = EasingMode.EaseOut }));
                release.KeyFrames.Add(new EasingDoubleKeyFrame(1, TimeSpan.FromMilliseconds(radio ? 220 : 240),
                    new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                scale.BeginAnimation(axis, release);
            }
        }
    }

    static void ChangeMark(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var mark = (FrameworkElement)d;
        bool show = e.NewValue is true;
        int ms = show ? 180 : mark is Ellipse ? 120 : 140;
        bool animate = Enabled && mark.IsLoaded && mark.IsEnabled;
        double from = mark.Opacity;
        mark.Opacity = show ? 1 : 0;
        mark.BeginAnimation(UIElement.OpacityProperty, animate ? Tween(from, show ? 1 : 0, ms) : null);
        var scale = Scale(mark);
        double start = from == 0 ? .22 : scale.ScaleX;
        double target = show ? 1 : .22;
        scale.ScaleX = scale.ScaleY = target;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animate ? Tween(start, target, ms) : null);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animate ? Tween(start, target, ms) : null);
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
        int duration = open ? 140 : 130;
        var fade = Tween(opacity, open ? 1 : 0, duration);
        if (!open) fade.Completed += (_,_) => { if (!GetExpanded(popup)) popup.IsOpen = false; };
        shift.BeginAnimation(TranslateTransform.YProperty,Tween(y,open ? 0 : -8,duration));
        body.BeginAnimation(UIElement.OpacityProperty,fade);
    }
}
