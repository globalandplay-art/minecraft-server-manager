using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Msl.Desktop.Pages;
using Msl.Desktop.Services;

namespace Msl.Desktop.Controls;

internal sealed class CatalogRefreshButton : Button
{
    private readonly RotateTransform _spin = new();
    private readonly ScaleTransform _scale = new();
    private readonly SolidColorBrush _ink = new();
    private bool _busy;

    public CatalogRefreshButton()
    {
        Name = "RefreshCatalogButton";
        Width = Height = 28;
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Center;
        Margin = new Thickness(0,0,6,0);
        ToolTip = "刷新版本列表";
        System.Windows.Automation.AutomationProperties.SetName(this, (string)ToolTip);
        SetResourceReference(StyleProperty, "CatalogRefreshStyle");

        var transforms = new TransformGroup();
        transforms.Children.Add(_scale);
        transforms.Children.Add(_spin);
        Content = new System.Windows.Shapes.Path
        {
            Width = 16, Height = 16, StrokeThickness = 1.6,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round, Stroke = _ink,
            Data = Geometry.Parse("M 2,7 A 6.1,6.1 0 0 1 13.4,5.2 M 13.6,1.9 L 13.6,5.6 9.9,5.6 M 14,9 A 6.1,6.1 0 0 1 2.6,10.8 M 2.4,14.1 L 2.4,10.4 6.1,10.4"),
            RenderTransformOrigin = new Point(.5,.5), RenderTransform = transforms
        };
        Loaded += (_,_) => Tint();
        Unloaded += (_,_) => _spin.BeginAnimation(RotateTransform.AngleProperty, null);
        Loaded += (_,_) => { if (_busy) Spin(); };
    }

    private void Tint()
    {
        if (Foreground is not SolidColorBrush brush) return;
        var from = _ink.Color;
        _ink.Color = brush.Color;
        _ink.BeginAnimation(SolidColorBrush.ColorProperty, UiMotion.AnimationsEnabled && from.A > 0
            ? new ColorAnimation(from,brush.Color,TimeSpan.FromMilliseconds(100)) { FillBehavior = FillBehavior.Stop } : null);
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == ForegroundProperty && IsLoaded) Tint();
        if (e.Property != IsPressedProperty || _scale == null) return;
        foreach (var dp in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
        {
            double from = (double)_scale.GetValue(dp), to = IsPressed ? .9 : 1;
            _scale.SetValue(dp,to);
            _scale.BeginAnimation(dp,UiMotion.AnimationsEnabled
                ? new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(IsPressed ? 90 : 144))
                  { FillBehavior = FillBehavior.Stop, EasingFunction = new CubicEase() } : null);
        }
    }

    private void Spin()
    {
        if (!UiMotion.AnimationsEnabled) return;
        double start = _spin.Angle % 360;
        _spin.BeginAnimation(RotateTransform.AngleProperty,
            new DoubleAnimation(start,start+360,TimeSpan.FromMilliseconds(800)) { RepeatBehavior = RepeatBehavior.Forever });
    }

    public void ShowState(WizardPage.RefreshState state)
    {
        bool busy = state == WizardPage.RefreshState.Refreshing;
        if (busy == _busy) return;
        _busy = busy;
        IsEnabled = !busy;
        if (!IsLoaded) return;
        if (busy) { Spin(); return; }
        double angle = _spin.Angle % 360;
        _spin.BeginAnimation(RotateTransform.AngleProperty, UiMotion.AnimationsEnabled && angle > 0
            ? new DoubleAnimation(angle,360,TimeSpan.FromMilliseconds(Math.Min(180,(360-angle)*800/360)))
              { FillBehavior = FillBehavior.Stop, EasingFunction = new QuadraticEase() } : null);
    }
}
