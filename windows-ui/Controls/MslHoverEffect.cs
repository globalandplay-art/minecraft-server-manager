using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Msl.Desktop.Controls;

/// <summary>
/// Pointer-following radial gradient highlight & local border reveal behavior (PCL2 + Fluent Reveal).
/// Reuses a single RadialGradientBrush per element (zero allocations on MouseMove), renders via a
/// non-hit-testable clipped Adorner, and suppresses parent highlight while hovering an inner interactive control.
/// </summary>
public static class MslHoverEffect
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(MslHoverEffect),
        new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty RadiusProperty = DependencyProperty.RegisterAttached(
        "Radius", typeof(double), typeof(MslHoverEffect),
        new PropertyMetadata(90.0));

    public static readonly DependencyProperty HighlightBrushProperty = DependencyProperty.RegisterAttached(
        "HighlightBrush", typeof(Brush), typeof(MslHoverEffect),
        new PropertyMetadata(null));

    public static readonly DependencyProperty BorderHighlightBrushProperty = DependencyProperty.RegisterAttached(
        "BorderHighlightBrush", typeof(Brush), typeof(MslHoverEffect),
        new PropertyMetadata(null));

    public static readonly DependencyProperty HighlightOpacityProperty = DependencyProperty.RegisterAttached(
        "HighlightOpacity", typeof(double), typeof(MslHoverEffect),
        new PropertyMetadata(1.0));

    public static readonly DependencyProperty BorderHighlightEnabledProperty = DependencyProperty.RegisterAttached(
        "BorderHighlightEnabled", typeof(bool), typeof(MslHoverEffect),
        new PropertyMetadata(true));

    public static readonly DependencyProperty EnterDurationProperty = DependencyProperty.RegisterAttached(
        "EnterDuration", typeof(Duration), typeof(MslHoverEffect),
        new PropertyMetadata(new Duration(TimeSpan.FromMilliseconds(175))));

    public static readonly DependencyProperty LeaveDurationProperty = DependencyProperty.RegisterAttached(
        "LeaveDuration", typeof(Duration), typeof(MslHoverEffect),
        new PropertyMetadata(new Duration(TimeSpan.FromMilliseconds(300))));

    public static readonly DependencyProperty PressedOpacityProperty = DependencyProperty.RegisterAttached(
        "PressedOpacity", typeof(double), typeof(MslHoverEffect),
        new PropertyMetadata(1.38));

    public static readonly DependencyProperty FollowPointerProperty = DependencyProperty.RegisterAttached(
        "FollowPointer", typeof(bool), typeof(MslHoverEffect),
        new PropertyMetadata(true));

    public static readonly DependencyProperty FillEnabledProperty = DependencyProperty.RegisterAttached(
        "FillEnabled", typeof(bool), typeof(MslHoverEffect),
        new PropertyMetadata(true));

    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State", typeof(HoverState), typeof(MslHoverEffect), new PropertyMetadata(null));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    public static double GetRadius(DependencyObject obj) => (double)obj.GetValue(RadiusProperty);
    public static void SetRadius(DependencyObject obj, double value) => obj.SetValue(RadiusProperty, value);

    public static Brush? GetHighlightBrush(DependencyObject obj) => (Brush?)obj.GetValue(HighlightBrushProperty);
    public static void SetHighlightBrush(DependencyObject obj, Brush? value) => obj.SetValue(HighlightBrushProperty, value);

    public static Brush? GetBorderHighlightBrush(DependencyObject obj) => (Brush?)obj.GetValue(BorderHighlightBrushProperty);
    public static void SetBorderHighlightBrush(DependencyObject obj, Brush? value) => obj.SetValue(BorderHighlightBrushProperty, value);

    public static double GetHighlightOpacity(DependencyObject obj) => (double)obj.GetValue(HighlightOpacityProperty);
    public static void SetHighlightOpacity(DependencyObject obj, double value) => obj.SetValue(HighlightOpacityProperty, value);

    public static bool GetBorderHighlightEnabled(DependencyObject obj) => (bool)obj.GetValue(BorderHighlightEnabledProperty);
    public static void SetBorderHighlightEnabled(DependencyObject obj, bool value) => obj.SetValue(BorderHighlightEnabledProperty, value);

    public static Duration GetEnterDuration(DependencyObject obj) => (Duration)obj.GetValue(EnterDurationProperty);
    public static void SetEnterDuration(DependencyObject obj, Duration value) => obj.SetValue(EnterDurationProperty, value);

    public static Duration GetLeaveDuration(DependencyObject obj) => (Duration)obj.GetValue(LeaveDurationProperty);
    public static void SetLeaveDuration(DependencyObject obj, Duration value) => obj.SetValue(LeaveDurationProperty, value);

    public static double GetPressedOpacity(DependencyObject obj) => (double)obj.GetValue(PressedOpacityProperty);
    public static void SetPressedOpacity(DependencyObject obj, double value) => obj.SetValue(PressedOpacityProperty, value);

    public static bool GetFollowPointer(DependencyObject obj) => (bool)obj.GetValue(FollowPointerProperty);
    public static void SetFollowPointer(DependencyObject obj, bool value) => obj.SetValue(FollowPointerProperty, value);

    public static bool GetFillEnabled(DependencyObject obj) => (bool)obj.GetValue(FillEnabledProperty);
    public static void SetFillEnabled(DependencyObject obj, bool value) => obj.SetValue(FillEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement fe) return;
        if ((bool)e.NewValue)
        {
            if (fe.GetValue(StateProperty) is HoverState) return;
            var state = new HoverState(fe);
            fe.SetValue(StateProperty, state);
            state.Attach();
        }
        else if (fe.GetValue(StateProperty) is HoverState existing)
        {
            existing.Detach();
            fe.ClearValue(StateProperty);
        }
    }

    private sealed class HoverState
    {
        private readonly FrameworkElement _target;
        private HoverAdorner? _adorner;
        private AdornerLayer? _layer;
        private bool _hoverActive;

        public HoverState(FrameworkElement target) => _target = target;

        public void Attach()
        {
            _target.MouseEnter += OnMouseEnter;
            _target.MouseMove += OnMouseMove;
            _target.MouseLeave += OnMouseLeave;
            _target.PreviewMouseLeftButtonDown += OnMouseDown;
            _target.PreviewMouseLeftButtonUp += OnMouseUp;
            _target.IsEnabledChanged += OnTargetStateChanged;
            _target.IsVisibleChanged += OnTargetVisibleChanged;
            _target.Unloaded += OnUnloaded;
        }

        public void Detach()
        {
            _target.MouseEnter -= OnMouseEnter;
            _target.MouseMove -= OnMouseMove;
            _target.MouseLeave -= OnMouseLeave;
            _target.PreviewMouseLeftButtonDown -= OnMouseDown;
            _target.PreviewMouseLeftButtonUp -= OnMouseUp;
            _target.IsEnabledChanged -= OnTargetStateChanged;
            _target.IsVisibleChanged -= OnTargetVisibleChanged;
            _target.Unloaded -= OnUnloaded;
            RemoveAdorner();
        }

        private bool ShouldSuppress()
        {
            if (!_target.IsEnabled || !_target.IsVisible || SystemParameters.HighContrast) return true;
            if (_target is TextBox or PasswordBox && _target.IsKeyboardFocused) return true;
            return false;
        }

        private bool IsOverInnerHoverControl(DependencyObject? source)
        {
            DependencyObject? cur = source;
            while (cur != null && !ReferenceEquals(cur, _target))
            {
                if (cur is FrameworkElement fe && fe.IsEnabled && GetIsEnabled(fe))
                {
                    return true;
                }
                cur = VisualTreeHelper.GetParent(cur) ?? LogicalTreeHelper.GetParent(cur);
            }
            return false;
        }

        private HoverAdorner? EnsureAdorner()
        {
            if (_adorner != null && _layer != null) return _adorner;
            _layer = AdornerLayer.GetAdornerLayer(_target);
            if (_layer == null) return null;
            _adorner = new HoverAdorner(_target);
            _layer.Add(_adorner);
            return _adorner;
        }

        private void RemoveAdorner()
        {
            _hoverActive = false;
            if (_adorner != null && _layer != null)
            {
                try { _layer.Remove(_adorner); } catch { }
            }
            _adorner = null;
            _layer = null;
        }

        private void OnMouseEnter(object sender, MouseEventArgs e)
        {
            if (ShouldSuppress() || IsOverInnerHoverControl(e.OriginalSource as DependencyObject)) return;
            var adorner = EnsureAdorner();
            if (adorner == null) return;
            adorner.RefreshColors();
            adorner.UpdatePointer(e.GetPosition(_target));
            _hoverActive = true;
            adorner.AnimatePresence(1.0, GetEnterDuration(_target));
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (ShouldSuppress())
            {
                if (_hoverActive) FadeOut();
                return;
            }
            if (IsOverInnerHoverControl(e.OriginalSource as DependencyObject))
            {
                if (_hoverActive) FadeOut();
                return;
            }
            var adorner = EnsureAdorner();
            if (adorner == null) return;
            if (GetFollowPointer(_target))
            {
                adorner.UpdatePointer(e.GetPosition(_target));
            }
            if (!_hoverActive)
            {
                adorner.RefreshColors();
                _hoverActive = true;
                adorner.AnimatePresence(1.0, GetEnterDuration(_target));
            }
        }

        private void OnMouseLeave(object sender, MouseEventArgs e)
        {
            FadeOut();
            _adorner?.AnimatePress(1.0, TimeSpan.FromMilliseconds(120));
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (ShouldSuppress() || IsOverInnerHoverControl(e.OriginalSource as DependencyObject)) return;
            var adorner = EnsureAdorner();
            if (adorner == null) return;
            adorner.UpdatePointer(e.GetPosition(_target));
            adorner.AnimatePress(GetPressedOpacity(_target), TimeSpan.FromMilliseconds(70));
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            _adorner?.AnimatePress(1.0, TimeSpan.FromMilliseconds(120));
        }

        private void FadeOut()
        {
            _hoverActive = false;
            // Keep last pointer position while fading out naturally (Section 17.5)
            _adorner?.AnimatePresence(0.0, GetLeaveDuration(_target));
        }

        private void OnTargetStateChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!_target.IsEnabled) FadeOut();
        }

        private void OnTargetVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!_target.IsVisible) RemoveAdorner();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e) => RemoveAdorner();
    }

    private sealed class HoverAdorner : Adorner
    {
        public static readonly DependencyProperty PresenceProperty = DependencyProperty.Register(
            nameof(Presence), typeof(double), typeof(HoverAdorner),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty PressScaleProperty = DependencyProperty.Register(
            nameof(PressScale), typeof(double), typeof(HoverAdorner),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

        private readonly RadialGradientBrush _fillBrush;
        private readonly GradientStop _s0, _s1, _s2, _s3, _s4;
        private readonly RadialGradientBrush _borderBrush;
        private readonly GradientStop _b0, _b1, _b2;
        private readonly Pen _borderPen;
        private Point _pointer;
        private readonly SolidColorBrush _wash = new(Colors.Transparent);
        private Color _fillColor = Color.FromRgb(0x48, 0x90, 0xF5);
        private Color _borderColor = Color.FromRgb(0x13, 0x70, 0xF3);

        public double Presence
        {
            get => (double)GetValue(PresenceProperty);
            set => SetValue(PresenceProperty, value);
        }

        public double PressScale
        {
            get => (double)GetValue(PressScaleProperty);
            set => SetValue(PressScaleProperty, value);
        }

        public HoverAdorner(UIElement adornedElement) : base(adornedElement)
        {
            IsHitTestVisible = false;

            _s0 = new GradientStop(Colors.Transparent, 0.00);
            _s1 = new GradientStop(Colors.Transparent, 0.25);
            _s2 = new GradientStop(Colors.Transparent, 0.50);
            _s3 = new GradientStop(Colors.Transparent, 0.75);
            _s4 = new GradientStop(Colors.Transparent, 1.00);

            _fillBrush = new RadialGradientBrush(new GradientStopCollection { _s0, _s1, _s2, _s3, _s4 })
            {
                MappingMode = BrushMappingMode.Absolute
            };

            _b0 = new GradientStop(Colors.Transparent, 0.00);
            _b1 = new GradientStop(Colors.Transparent, 0.55);
            _b2 = new GradientStop(Colors.Transparent, 1.00);

            _borderBrush = new RadialGradientBrush(new GradientStopCollection { _b0, _b1, _b2 })
            {
                MappingMode = BrushMappingMode.Absolute
            };
            _borderPen = new Pen(_borderBrush, 1.0);
            RefreshColors();
        }

        public void RefreshColors()
        {
            _fillColor = ResolveColor(GetHighlightBrush(AdornedElement), "Msl.HoverHighlightBrush", Color.FromRgb(0x48, 0x90, 0xF5));
            _borderColor = ResolveColor(GetBorderHighlightBrush(AdornedElement), "Msl.HoverBorderHighlightBrush", Color.FromRgb(0x13, 0x70, 0xF3));
        }

        private Color ResolveColor(Brush? explicitBrush, string resourceKey, Color fallback)
        {
            if (explicitBrush is SolidColorBrush scb) return scb.Color;
            if (AdornedElement is FrameworkElement fe && fe.TryFindResource(resourceKey) is SolidColorBrush rscb)
                return rscb.Color;
            if (Application.Current?.Resources[resourceKey] is SolidColorBrush ascb)
                return ascb.Color;
            return fallback;
        }

        public void UpdatePointer(Point p)
        {
            _pointer = p;
            InvalidateVisual();
        }

        public void AnimatePresence(double target, Duration duration)
        {
            if (!SystemParameters.ClientAreaAnimation || !duration.HasTimeSpan || duration.TimeSpan <= TimeSpan.Zero)
            {
                BeginAnimation(PresenceProperty, null);
                Presence = target;
                return;
            }
            var anim = new DoubleAnimation(target, duration)
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            BeginAnimation(PresenceProperty, anim, HandoffBehavior.SnapshotAndReplace);
        }

        public void AnimatePress(double target, TimeSpan duration)
        {
            if (!SystemParameters.ClientAreaAnimation || duration <= TimeSpan.Zero)
            {
                BeginAnimation(PressScaleProperty, null);
                PressScale = target;
                return;
            }
            var anim = new DoubleAnimation(target, new Duration(duration))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            BeginAnimation(PressScaleProperty, anim, HandoffBehavior.SnapshotAndReplace);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double presence = Presence;
            if (presence <= 0.002) return;

            Size size = AdornedElement.RenderSize;
            if (size.Width <= 1 || size.Height <= 1) return;

            double radius = Math.Max(24.0, GetRadius(AdornedElement)) * (0.50 + 0.65 * presence);
            double opacityFactor = Math.Clamp(GetHighlightOpacity(AdornedElement) * presence * PressScale, 0.0, 2.0);
            double corner = ResolveCornerRadius(AdornedElement);

            var rect = new Rect(0, 0, size.Width, size.Height);
            var clip = new RectangleGeometry(rect, corner, corner);
            dc.PushClip(clip);

            if (GetFillEnabled(AdornedElement))
            {
                if (AdornedElement is ListBoxItem or ComboBoxItem or RadioButton)
                {
                    _wash.Color = WithAlpha(_fillColor, 0.075 * opacityFactor);
                    dc.DrawRectangle(_wash, null, rect);
                }
                _s0.Color = WithAlpha(_fillColor, 0.14 * opacityFactor);
                _s1.Color = WithAlpha(_fillColor, 0.11 * opacityFactor);
                _s2.Color = WithAlpha(_fillColor, 0.08 * opacityFactor);
                _s3.Color = WithAlpha(_fillColor, 0.03 * opacityFactor);
                _s4.Color = WithAlpha(_fillColor, 0.00);

                _fillBrush.Center = _pointer;
                _fillBrush.GradientOrigin = _pointer;
                _fillBrush.RadiusX = radius;
                _fillBrush.RadiusY = radius;

                dc.DrawRectangle(_fillBrush, null, rect);
            }

            if (GetBorderHighlightEnabled(AdornedElement))
            {
                double bRadius = radius * 0.92;
                _b0.Color = WithAlpha(_borderColor, Math.Min(0.85, 0.65 * opacityFactor));
                _b1.Color = WithAlpha(_borderColor, Math.Min(0.40, 0.25 * opacityFactor));
                _b2.Color = WithAlpha(_borderColor, 0.00);

                _borderBrush.Center = _pointer;
                _borderBrush.GradientOrigin = _pointer;
                _borderBrush.RadiusX = bRadius;
                _borderBrush.RadiusY = bRadius;

                var borderRect = new Rect(0.5, 0.5, Math.Max(0, size.Width - 1.0), Math.Max(0, size.Height - 1.0));
                dc.DrawRoundedRectangle(null, _borderPen, borderRect, corner, corner);
            }

            dc.Pop();
        }

        private static Color WithAlpha(Color c, double alpha)
        {
            byte a = (byte)Math.Clamp((int)Math.Round(alpha * (c.A / 255.0) * 255.0), 0, 255);
            return Color.FromArgb(a, c.R, c.G, c.B);
        }

        private static double ResolveCornerRadius(UIElement element)
        {
            if (element is Border b) return b.CornerRadius.TopLeft;
            if (element is FrameworkElement fe)
            {
                if (fe.Tag is CornerRadius tcr) return tcr.TopLeft;
                if (VisualTreeHelper.GetChildrenCount(fe) > 0 && VisualTreeHelper.GetChild(fe, 0) is Border childBorder)
                    return childBorder.CornerRadius.TopLeft;
                if (fe.TryFindResource("Msl.ControlCornerRadius") is CornerRadius cr) return cr.TopLeft;
            }
            return 3.0;
        }
    }
}
