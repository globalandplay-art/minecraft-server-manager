using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Msl.Desktop.Services;

namespace Msl.Desktop.Controls;

// Animate the existing Border only. Never animate a shared theme brush.
public static class SurfaceMotion
{
    public const int Enter = 200, Leave = 340, Press = 90, Release = 180, Select = 150, Deselect = 180;
    public static readonly DependencyProperty FillProperty = DependencyProperty.RegisterAttached(
        "Fill", typeof(Brush), typeof(SurfaceMotion), new PropertyMetadata(null, Paint));
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.RegisterAttached(
        "Stroke", typeof(Brush), typeof(SurfaceMotion), new PropertyMetadata(null, Paint));
    public static Brush? GetFill(DependencyObject d) => (Brush?)d.GetValue(FillProperty);
    public static void SetFill(DependencyObject d, Brush? value) => d.SetValue(FillProperty,value);
    public static Brush? GetStroke(DependencyObject d) => (Brush?)d.GetValue(StrokeProperty);
    public static void SetStroke(DependencyObject d, Brush? value) => d.SetValue(StrokeProperty,value);
    private static readonly DependencyProperty CardProperty = DependencyProperty.RegisterAttached(
        "Card", typeof(CardState), typeof(SurfaceMotion));
    private static void Paint(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        var b = (Border)target;
        var property = e.Property == FillProperty ? Border.BackgroundProperty : Border.BorderBrushProperty;
        var old = b.GetValue(property) as SolidColorBrush;
        if (!b.IsLoaded || !UiMotion.AnimationsEnabled || SystemParameters.HighContrast ||
            old == null || e.NewValue is not SolidColorBrush next)
        {
            b.SetValue(property,e.NewValue);
            return;
        }
        Color from = old.Color, to = next.Color;
        var button = b.TemplatedParent as ButtonBase;
        int ms = (b.GetValue(CardProperty) as CardState)?.Duration ??
            (button?.IsPressed == true ? Press : b.IsMouseOver ? Enter : Leave);
        if (from.A == 0) from = Color.FromArgb(0,to.R,to.G,to.B);
        if (to.A == 0) to = Color.FromArgb(0,from.R,from.G,from.B);
        // Keep the sampled frame visible until the WPF animation clock starts.
        var brush = new SolidColorBrush(from);
        b.SetValue(property,brush);
        if (from == to) return;
        var animation = new ColorAnimation(from, to, UiMotion.Span(ms))
        {
            EasingFunction = UiMotion.Curve(ms)
        };
        animation.Completed += (_, _) =>
        {
            brush.Color = to;
            brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
        };
        brush.BeginAnimation(SolidColorBrush.ColorProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    public static void Card(Border row, bool selected, bool plain = false, FrameworkElement? actions = null)
    {
        if (row.GetValue(CardProperty) is CardState existing) { existing.SelectRow(selected); return; }
        var state = new CardState(row, plain, actions);
        row.SetValue(CardProperty,state);
        state.SelectRow(selected);
    }

    private enum State { Normal, Hovered, Pressed, Selected, SelectedHovered, SelectedPressed }

    private sealed class CardState
    {
        private readonly Border _row;
        private readonly bool _plain;
        private Border? _layer, _outline;
        private readonly ScaleTransform _scale = new(.8, .8);
        private bool _selected, _pressed;
        private State? _state;
        public int Duration { get; private set; }
        public CardState(Border row, bool plain, FrameworkElement? actions)
        {
            _row = row;
            _plain = plain;
            row.MouseEnter += (_,_) => Update(Enter);
            row.MouseLeave += (_,_) => { _pressed = false; Update(Leave); };
            row.PreviewMouseLeftButtonDown += (_,_) =>
            {
                if (actions?.IsMouseOver == true) return;
                _pressed = true;
                Update(Press);
            };
            row.PreviewMouseLeftButtonUp += (_,_) => EndPress();
            row.LostMouseCapture += (_,_) => EndPress();
            row.Unloaded += (_,_) => { _pressed = false; _state = null; Update(0); };
        }
        private void EnsurePlainLayers()
        {
            if (_layer != null || !_plain || _row.Child is not Grid grid) return;
            var pad = _row.Padding;
            _layer = new Border
            {
                CornerRadius = new CornerRadius(0), IsHitTestVisible = false, Opacity = 0,
                Margin = new Thickness(-pad.Left,-pad.Top,-pad.Right,-pad.Bottom),
                RenderTransformOrigin = new Point(.5,.5), RenderTransform = _scale
            };
            _layer.SetResourceReference(Border.BackgroundProperty, "Msl.BrandMain");
            Grid.SetColumnSpan(_layer, Math.Max(1, grid.ColumnDefinitions.Count));
            grid.Children.Insert(0, _layer);
            _outline = new Border
            {
                Margin = _layer.Margin, IsHitTestVisible = false, Opacity = 0,
                CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1)
            };
            _outline.SetResourceReference(Border.BorderBrushProperty, "Msl.FocusBorder");
            Grid.SetColumnSpan(_outline, Grid.GetColumnSpan(_layer));
            Panel.SetZIndex(_outline, 1);
            grid.Children.Add(_outline);
        }
        public void SelectRow(bool selected)
        {
            _selected = selected;
            Update(selected ? Select : Deselect);
        }
        private void EndPress()
        {
            if (!_pressed) return;
            _pressed = false;
            Update(Release);
        }
        private void Update(int duration)
        {
            bool hover = duration != 0 && _row.IsMouseOver;
            var state = _selected
                ? _pressed ? State.SelectedPressed : hover ? State.SelectedHovered : State.Selected
                : _pressed ? State.Pressed : hover ? State.Hovered : State.Normal;
            if (_state == state) return;
            _state = state;
            Duration = duration;
            if (_plain && !SystemParameters.HighContrast)
            {
                if (state == State.Normal && _layer == null) return;
                EnsurePlainLayers();
            }
            if (_layer != null && !SystemParameters.HighContrast)
            {
                double opacity = state switch
                {
                    State.SelectedPressed => .23, State.SelectedHovered => .18, State.Selected => .14,
                    State.Pressed => .15, State.Hovered => .085, _ => 0
                };
                bool animate = duration != 0 && _row.IsLoaded && UiMotion.AnimationsEnabled;
                if (!_row.IsLoaded && duration != 0 && opacity == 0 && _layer.Opacity == 0) return;
                int fade = !animate ? 0 : hover ? 120 : 180;
                UiMotion.Tween(_outline!, UIElement.OpacityProperty, hover ? 1 : 0, !animate ? 0 : hover ? 80 : 45);
                UiMotion.Tween(_layer, UIElement.OpacityProperty, opacity, fade);
                // Keep the outline at full size. Reset the background only once it is invisible.
                int zoom = !animate ? 0 : _pressed ? 108 : duration == Release ? 144 : hover ? 192 : 180;
                double target = _pressed ? .98 : 1;
                foreach (var axis in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
                {
                    double from = (double)_scale.GetValue(axis);
                    _scale.SetValue(axis, opacity == 0 ? .75 : target);
                    _scale.BeginAnimation(axis, zoom == 0 ? null :
                        new DoubleAnimation(from, target, TimeSpan.FromMilliseconds(zoom))
                        {
                            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                            FillBehavior = FillBehavior.Stop
                        });
                }
                return;
            }
            var (fill,stroke) = state switch
            {
                State.SelectedPressed => ("Msl.SelectedPressedBg","Msl.BrandMain"),
                State.SelectedHovered => ("Msl.SelectedHoverBg","Msl.FocusBorder"),
                State.Selected => ("Msl.SelectedBg","Msl.TintBorder"),
                State.Pressed => ("Msl.CardPressedBg","Msl.FocusBorder"),
                State.Hovered => ("Msl.CardHoverBg","Msl.TintBorder"),
                _ => _plain ? ("Msl.ClearSurface","Msl.ClearSurface") : ("Msl.CardBg","Msl.BorderSubtle")
            };
            if (!_plain && !SystemParameters.HighContrast)
            {
                if (state == State.Normal) stroke = "Msl.ClearSurface";
                if (state == State.Hovered) fill = "Msl.ListHover";
                if (state == State.Selected) fill = "Msl.ListSelected";
            }
            _row.SetResourceReference(FillProperty,fill);
            _row.SetResourceReference(StrokeProperty,stroke);
        }
    }
}
