using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Msl.Desktop.Services;

public static class UiMotion
{
    public static bool? ForceAnimationsForTest { get; set; }
    public static bool AnimationsEnabled => ForceAnimationsForTest ?? SystemParameters.ClientAreaAnimation;

    /// <summary>
    /// Represents an in-flight two-phase page transition that can be cancelled cleanly on rapid switching.
    /// </summary>
    public sealed class TransitionHandle
    {
        internal bool Cancelled;
        internal Action? RemoveStoryboard;
        internal void StopClock()
        {
            RemoveStoryboard?.Invoke();
            RemoveStoryboard = null;
        }
        internal readonly List<(FrameworkElement Element, TranslateTransform Transform)> Animated = [];
        internal Action? OnCancelRestore;
        internal Action? OnFinalReset;

        public void ResetAfterSwap()
        {
            StopClock();
            OnFinalReset?.Invoke();
            OnFinalReset = null;
            OnCancelRestore = null;
        }

        public void FreezeForContinuation()
        {
            if (Cancelled) return;
            Cancelled = true;
            var frozen = new List<(FrameworkElement El, TranslateTransform Tt, double Opacity, double X, double Y)>(Animated.Count);
            foreach (var (el, tt) in Animated)
            {
                frozen.Add((el, tt, el.Opacity, tt.X, tt.Y));
            }
            StopClock();
            foreach (var (el, tt, op, x, y) in frozen)
            {
                el.BeginAnimation(UIElement.OpacityProperty, null);
                tt.BeginAnimation(TranslateTransform.XProperty, null);
                tt.BeginAnimation(TranslateTransform.YProperty, null);
                el.Opacity = op;
                tt.X = x;
                tt.Y = y;
            }
            Animated.Clear();
            OnCancelRestore = null;
            OnFinalReset = null;
        }

        public void Cancel()
        {
            if (Cancelled) return;
            Cancelled = true;
            StopClock();
            foreach (var (el, tt) in Animated)
            {
                ClearElementClocks(el, tt);
            }
            Animated.Clear();
            OnCancelRestore?.Invoke();
            OnCancelRestore = null;
            OnFinalReset = null;
        }
    }

    /// <summary>
    /// Cancels any active transition handle and resets all animation clocks on the given modules.
    /// </summary>
    public static void ResetModules(IEnumerable<FrameworkElement?> modules)
    {
        foreach (var el in modules)
        {
            if (el == null) continue;
            ClearElementClocks(el, el.RenderTransform as TranslateTransform);
        }
    }

    /// <summary>
    /// Groups visible modules inside <paramref name="viewport"/> by their vertical screen position (row).
    /// Dual-column cards on the same horizontal row share one animation group.
    /// Off-viewport elements are skipped so long lists do not queue invisible work.
    /// </summary>
    public static List<List<FrameworkElement>> CollectVisibleRows(
        IEnumerable<FrameworkElement?> candidates,
        FrameworkElement? viewport)
    {
        var items = new List<(FrameworkElement El, double Top)>();
        double vpHeight = viewport?.ActualHeight ?? 0;
        bool checkViewport = viewport != null && vpHeight > 4;

        foreach (var el in candidates)
        {
            if (el == null || el.Visibility != Visibility.Visible) continue;
            if (el.ActualHeight <= 0 && el.DesiredSize.Height <= 0) continue;

            double top = 0;
            double height = el.ActualHeight > 0 ? el.ActualHeight : el.DesiredSize.Height;
            if (viewport != null && el.IsLoaded && viewport.IsLoaded)
            {
                try
                {
                    var pt = el.TransformToVisual(viewport).Transform(new System.Windows.Point(0, 0));
                    top = pt.Y;
                    if (checkViewport && (top + height < -4 || top > vpHeight + 4))
                    {
                        continue;
                    }
                }
                catch
                {
                    // Fallback to declaration order when visual tree is not yet connected
                    top = items.Count * 100.0;
                }
            }
            else
            {
                top = items.Count * 100.0;
            }

            items.Add((el, top));
        }

        items.Sort((a, b) => a.Top.CompareTo(b.Top));

        var rows = new List<List<FrameworkElement>>();
        foreach (var (el, top) in items)
        {
            if (rows.Count > 0 && Math.Abs(top - items.First(x => x.El == rows[^1][0]).Top) <= 6.0)
            {
                rows[^1].Add(el);
            }
            else
            {
                rows.Add([el]);
            }
        }
        return rows;
    }

    /// <summary>
    /// Runs PCL2-style bottom-to-top per-module exit on visible rows of the outgoing content.
    /// Keeps original layout slots intact, disables hit testing immediately, and invokes <paramref name="onCompleted"/>
    /// only after the final row finishes exiting.
    /// </summary>
    public static TransitionHandle PlayExitModules(
        FrameworkElement? outgoingRoot,
        IEnumerable<FrameworkElement?> candidates,
        FrameworkElement? viewport,
        Action onCompleted,
        bool restoreOnComplete = false)
    {
        var handle = new TransitionHandle();
        var list = candidates.Where(c => c != null).Cast<FrameworkElement>().ToList();

        void RestoreOutgoing()
        {
            if (outgoingRoot != null) outgoingRoot.IsHitTestVisible = true;
            ResetModules(list);
        }

        handle.OnFinalReset = RestoreOutgoing;

        if (!AnimationsEnabled || list.Count == 0)
        {
            if (restoreOnComplete) RestoreOutgoing();
            else
            {
                if (outgoingRoot != null) outgoingRoot.IsHitTestVisible = false;
                foreach (var el in list) el.Opacity = 0;
            }
            onCompleted();
            return handle;
        }

        if (outgoingRoot != null)
        {
            outgoingRoot.IsHitTestVisible = false;
        }
        handle.OnCancelRestore = RestoreOutgoing;

        var rows = CollectVisibleRows(list, viewport);
        if (rows.Count == 0)
        {
            if (restoreOnComplete) RestoreOutgoing();
            else
            {
                foreach (var el in list) el.Opacity = 0;
            }
            onCompleted();
            return handle;
        }

        // Bottom-to-top exit order
        rows.Reverse();

        const double exitDurationMs = 70.0;
        double stepMs = rows.Count <= 1 ? 0 : Math.Min(15.0, 120.0 / (rows.Count - 1));
        var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };

        DoubleAnimation? lastFade = null;
        var scheduled = new List<(FrameworkElement El, TranslateTransform Tt, DoubleAnimation Fade, DoubleAnimation Slide)>();

        for (int r = 0; r < rows.Count; r++)
        {
            var delay = TimeSpan.FromMilliseconds(r * stepMs);
            var duration = TimeSpan.FromMilliseconds(exitDurationMs);

            foreach (var el in rows[r])
            {
                var tt = EnsureTranslate(el);
                double curOpacity = el.Opacity;
                double curY = tt.Y;
                el.BeginAnimation(UIElement.OpacityProperty, null);
                tt.BeginAnimation(TranslateTransform.YProperty, null);
                el.Opacity = curOpacity;
                tt.Y = curY;

                if (curOpacity <= 0.01)
                {
                    el.Opacity = 0.0;
                    continue;
                }

                var fade = new DoubleAnimation(curOpacity, 0.0, duration)
                {
                    BeginTime = delay,
                    EasingFunction = easeIn,
                    FillBehavior = FillBehavior.HoldEnd
                };
                var slide = new DoubleAnimation(curY, curY - 6.0, duration)
                {
                    BeginTime = delay,
                    EasingFunction = easeIn,
                    FillBehavior = FillBehavior.HoldEnd
                };

                handle.Animated.Add((el, tt));
                scheduled.Add((el, tt, fade, slide));
                lastFade = fade;
            }
        }

        if (lastFade == null)
        {
            if (restoreOnComplete) RestoreOutgoing();
            onCompleted();
            return handle;
        }

        lastFade.Completed += (_, _) =>
        {
            if (handle.Cancelled) return;
            handle.OnCancelRestore = null;
            if (restoreOnComplete)
            {
                RestoreOutgoing();
            }
            else
            {
                foreach (var (el, tt, _, _) in scheduled)
                {
                    el.BeginAnimation(UIElement.OpacityProperty, null);
                    tt.BeginAnimation(TranslateTransform.YProperty, null);
                    el.Opacity = 0.0;
                    tt.Y = -6.0;
                }
                handle.Animated.Clear();
            }
            onCompleted();
        };

        foreach (var (el, tt, fade, slide) in scheduled)
        {
            el.BeginAnimation(UIElement.OpacityProperty, fade);
            tt.BeginAnimation(TranslateTransform.YProperty, slide);
        }

        return handle;
    }

    /// <summary>
    /// Smoothly resumes modules on the current page after cancelling an in-flight exit (e.g. A -> B -> A quick click-back).
    /// Animates from each module's current Opacity and TranslateTransform.Y back to (1.0, 0).
    /// </summary>
    public static TransitionHandle PlayResumeModules(
        FrameworkElement? root,
        IEnumerable<FrameworkElement?> candidates,
        Action? onCompleted = null)
    {
        var handle = new TransitionHandle();
        var list = candidates.Where(c => c != null).Cast<FrameworkElement>().ToList();
        if (root != null) root.IsHitTestVisible = true;
        if (!AnimationsEnabled || list.Count == 0)
        {
            ResetModules(list);
            onCompleted?.Invoke();
            return handle;
        }

        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        DoubleAnimation? lastSlide = null;
        var scheduled = new List<(FrameworkElement El, TranslateTransform Tt, DoubleAnimation Fade, DoubleAnimation Slide)>();

        foreach (var el in list)
        {
            var tt = EnsureTranslate(el);
            double curOpacity = el.Opacity;
            double curY = tt.Y;
            el.BeginAnimation(UIElement.OpacityProperty, null);
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            double startY = curOpacity <= 0.05 && Math.Abs(curY) < 0.5 ? -10.0 : curY;
            el.Opacity = curOpacity;
            tt.Y = startY;

            var fade = new DoubleAnimation(curOpacity, 1.0, TimeSpan.FromMilliseconds(120))
            {
                EasingFunction = easeOut,
                FillBehavior = FillBehavior.HoldEnd
            };
            var slide = new DoubleAnimation(startY, 0.0, TimeSpan.FromMilliseconds(170))
            {
                EasingFunction = easeOut,
                FillBehavior = FillBehavior.HoldEnd
            };

            handle.Animated.Add((el, tt));
            scheduled.Add((el, tt, fade, slide));
            lastSlide = slide;
        }

        if (lastSlide == null)
        {
            onCompleted?.Invoke();
            return handle;
        }

        lastSlide.Completed += (_, _) =>
        {
            if (handle.Cancelled) return;
            foreach (var (el, tt, _, _) in scheduled)
            {
                ClearElementClocks(el, tt);
            }
            handle.Animated.Clear();
            onCompleted?.Invoke();
        };

        foreach (var (el, tt, fade, slide) in scheduled)
        {
            el.BeginAnimation(UIElement.OpacityProperty, fade);
            tt.BeginAnimation(TranslateTransform.YProperty, slide);
        }

        return handle;
    }

    /// <summary>
    /// Runs PCL2-style top-to-bottom per-module springy drop-in on visible rows of the incoming page.
    /// Opacity fades in over ~100ms while a single keyframe curve moves Y from -16 DIP -> +1.5 DIP -> 0 DIP
    /// (never calling BeginAnimation twice on TranslateTransform.Y).
    /// </summary>
    public static TransitionHandle PlayEnterModules(
        IEnumerable<FrameworkElement?> candidates,
        FrameworkElement? viewport,
        double rowStaggerMs = 25.0)
    {
        var handle = new TransitionHandle();
        var list = candidates.Where(c => c != null).Cast<FrameworkElement>().ToList();
        if (list.Count == 0) return handle;

        if (!AnimationsEnabled)
        {
            ResetModules(list);
            return handle;
        }

        var rows = CollectVisibleRows(list, viewport);
        if (rows.Count == 0)
        {
            ResetModules(list);
            return handle;
        }

        double stepMs = rows.Count <= 1 ? 0 : Math.Min(rowStaggerMs, 175.0 / (rows.Count - 1));
        var fadeEase = new CubicEase { EasingMode = EasingMode.EaseOut };

        for (int r = 0; r < rows.Count; r++)
        {
            var delay = TimeSpan.FromMilliseconds(r * stepMs);

            foreach (var el in rows[r])
            {
                var tt = EnsureTranslate(el);
                el.BeginAnimation(UIElement.OpacityProperty, null);
                tt.BeginAnimation(TranslateTransform.YProperty, null);

                el.Opacity = 0;
                tt.Y = -16.0;

                var fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(105))
                {
                    BeginTime = delay,
                    EasingFunction = fadeEase,
                    FillBehavior = FillBehavior.HoldEnd
                };

                // Single keyframe curve: -16 DIP -> +1.5 DIP (gentle overshoot once) -> 0 DIP
                var slide = new DoubleAnimationUsingKeyFrames
                {
                    BeginTime = delay,
                    FillBehavior = FillBehavior.HoldEnd
                };
                slide.KeyFrames.Add(new DiscreteDoubleKeyFrame(-16.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                slide.KeyFrames.Add(new SplineDoubleKeyFrame(1.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(215)), new KeySpline(0.18, 0.85, 0.30, 1.0)));
                slide.KeyFrames.Add(new SplineDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(345)), new KeySpline(0.35, 0.0, 0.25, 1.0)));

                slide.Completed += (_, _) =>
                {
                    if (handle.Cancelled) return;
                    ClearElementClocks(el, tt);
                };

                handle.Animated.Add((el, tt));
                el.BeginAnimation(UIElement.OpacityProperty, fade);
                tt.BeginAnimation(TranslateTransform.YProperty, slide);
            }
        }

        return handle;
    }

    internal static double Speed { get; set; } = 1;
    internal static TimeSpan Span(int ms) => TimeSpan.FromMilliseconds(ms / Math.Clamp(Speed, .25, 1));
    internal static IEasingFunction Curve(int ms) => ms == 90
        ? new CubicEase { EasingMode = EasingMode.EaseOut }
        : new QuadraticEase { EasingMode = ms == 340 ? EasingMode.EaseInOut : EasingMode.EaseOut };

    internal static void Tween(DependencyObject target, DependencyProperty property, double to, int ms)
    {
        double from = (double)target.GetValue(property);
        var owner = (IAnimatable)target;
        target.SetValue(property, to);
        DoubleAnimation? animation = ms == 0 || from == to ? null :
            new DoubleAnimation(from, to, Span(ms)) { EasingFunction = Curve(ms), FillBehavior = FillBehavior.Stop };
        owner.BeginAnimation(property, animation, HandoffBehavior.SnapshotAndReplace);
    }

    // One active visual tree. A reversal keeps the currently visible group values.
    public static TransitionHandle PlayHorizontalSlideTransition(
        FrameworkElement outgoing, FrameworkElement incoming, bool forward, Action? swapped = null)
    {
        var handle = new TransitionHandle();
        static IEnumerable<FrameworkElement> Groups(FrameworkElement page) =>
            page is Panel p ? p.Children.OfType<FrameworkElement>() : new[] { page };
        var old = Groups(outgoing).ToArray();
        var next = Groups(incoming).ToArray();
        var all = old.Concat(next).ToArray();
        var direction = forward ? 1 : -1;

        void Stop(bool freeze)
        {
            foreach (var group in all)
            {
                var t = EnsureTranslate(group);
                double op = group.Opacity, x = t.X;
                group.BeginAnimation(UIElement.OpacityProperty, null);
                t.BeginAnimation(TranslateTransform.XProperty, null);
                group.Opacity = freeze ? op : 1;
                t.X = freeze ? x : 0;
            }
            outgoing.Unloaded -= Unload;
            incoming.Unloaded -= Unload;
            handle.OnFinalReset = null;
            handle.OnCancelRestore = null;
        }
        void Finish()
        {
            if (handle.Cancelled) return;
            if (outgoing.Visibility == Visibility.Visible) swapped?.Invoke();
            Stop(false);
            outgoing.Visibility = Visibility.Collapsed;
            incoming.Visibility = Visibility.Visible;
            outgoing.IsHitTestVisible = incoming.IsHitTestVisible = true;
        }
        void Unload(object sender, RoutedEventArgs e) => Finish();
        void Move(FrameworkElement group, double opacity, double x, int ms, int delay, Action? done)
        {
            var t = EnsureTranslate(group);
            DoubleAnimation Track(double start, double end) => new(start, end, Span(ms))
            {
                BeginTime = Span(delay),
                EasingFunction = new QuadraticEase { EasingMode = opacity == 0 ? EasingMode.EaseIn : EasingMode.EaseOut }
            };
            var fade = Track(group.Opacity, opacity);
            if (done != null) fade.Completed += (_, _) => { if (!handle.Cancelled) done(); };
            t.BeginAnimation(TranslateTransform.XProperty, Track(t.X, x));
            group.BeginAnimation(UIElement.OpacityProperty, fade);
        }
        void Enter(bool resume)
        {
            outgoing.Visibility = Visibility.Collapsed;
            swapped?.Invoke();
            incoming.Visibility = Visibility.Visible;
            incoming.IsHitTestVisible = true;
            incoming.Unloaded += Unload;
            for (int i = 0; i < next.Length; i++)
            {
                var g = next[i];
                if (!resume)
                {
                    g.Opacity = 0;
                    EnsureTranslate(g).X = 16 * direction;
                }
                Move(g, 1, 0, 180, resume ? 0 : 30 + Math.Min(i * 20, 60), i == next.Length - 1 ? Finish : null);
            }
        }

        if (!AnimationsEnabled || !outgoing.IsLoaded && !incoming.IsLoaded || old.Length == 0 || next.Length == 0)
        {
            Finish();
            return handle;
        }
        handle.OnFinalReset = Finish;
        outgoing.Unloaded += Unload;
        handle.OnCancelRestore = () => Stop(true);
        if (incoming.Visibility == Visibility.Visible) Enter(true);
        else
        {
            outgoing.IsHitTestVisible = false;
            for (int i = 0; i < old.Length; i++)
                Move(old[i], 0, -12 * direction, 130, 0, i == old.Length - 1 ? () => Enter(false) : null);
        }
        return handle;
    }

    /// <summary>
    /// Lightweight drop-in for dialogs, drawers, and sub-section panels.
    /// </summary>
    public static void PlayDropIn(params FrameworkElement?[] groups)
    {
        PlayEnterModules(groups, viewport: null, rowStaggerMs: 20.0);
    }

    public static TransitionHandle PlaySidebarNavExit(Panel? panel, Action? onCompleted = null,
        bool restoreOnComplete = false, FrameworkElement? viewport = null) =>
        PlaySidebar(panel, viewport, false, restoreOnComplete, onCompleted);

    public static TransitionHandle PlaySidebarNavEnter(Panel? panel, Action? onCompleted = null,
        FrameworkElement? viewport = null) => PlaySidebar(panel, viewport, true, true, onCompleted);

    private static TransitionHandle PlaySidebar(Panel? panel, FrameworkElement? viewport,
        bool entering, bool restore, Action? completed)
    {
        var handle = new TransitionHandle();
        if (panel == null) { completed?.Invoke(); return handle; }
        var all = panel.Children.OfType<FrameworkElement>().ToList();
        var rows = CollectVisibleRows(all, viewport).SelectMany(group => group).ToList();
        void Reset() => ResetModules(all);
        handle.OnCancelRestore = Reset;
        handle.OnFinalReset = Reset;
        if (!AnimationsEnabled || rows.Count == 0)
        {
            Reset();
            completed?.Invoke();
            return handle;
        }

        const double speed = .75;
        double offset = entering ? -25 : -6;
        double delay = 0;
        var board = new Storyboard();
        void Add(FrameworkElement target, DependencyProperty property, double from, double to, int index)
        {
            bool move = property == TranslateTransform.XProperty;
            double duration = entering ? (move ? 300 : 100) : 50;
            var timeline = new DoubleAnimationUsingKeyFrames
            {
                BeginTime = TimeSpan.FromMilliseconds((entering ? delay : 70d * index / rows.Count) / speed)
            };
            for (int k = 0; k <= 30; k++)
            {
                double t = k / 30d;
                double p = !entering ? t : !move ? 1 - Math.Pow(1 - t, 2) :
                    .2 * (1 - Math.Pow(Math.Max(0, 1 - 1.5 * t), 3)) +
                    .8 * (1 - Math.Pow(1 - t, 2) * Math.Cos(1.5 * Math.PI * t));
                timeline.KeyFrames.Add(new LinearDoubleKeyFrame(from + (to - from) * p,
                    TimeSpan.FromMilliseconds(duration * t / speed)));
            }
            Storyboard.SetTarget(timeline, target);
            Storyboard.SetTargetProperty(timeline, property == TranslateTransform.XProperty
                ? new PropertyPath("(0).(1)", UIElement.RenderTransformProperty, TranslateTransform.XProperty)
                : new PropertyPath(property));
            board.Children.Add(timeline);
        }

        // Only move the row root. Its icon, label and selection indicator share one transform.
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var move = EnsureTranslate(row);
            double opacity = entering ? 0 : row.Opacity;
            double x = entering ? offset : move.X;
            row.Opacity = opacity;
            move.X = x;
            handle.Animated.Add((row, move));
            Add(row, UIElement.OpacityProperty, opacity, entering ? 1 : 0, i);
            Add(row, TranslateTransform.XProperty, x, entering ? 0 : Math.Min(x, offset), i);
            delay += 2 * Math.Max(15 - i, 7);
        }
        handle.RemoveStoryboard = () => board.Remove(panel);
        board.Completed += (_, _) =>
        {
            if (handle.Cancelled) return;
            handle.StopClock();
            handle.Animated.Clear();
            if (restore) Reset();
            else foreach (var row in rows) row.Opacity = 0;
            completed?.Invoke();
        };
        board.Begin(panel, HandoffBehavior.SnapshotAndReplace, true);
        return handle;
    }

    // ---- PCL2 Bidirectional Expander Behavior (Req #1: top-down expand AND bottom-up collapse) ----
    public static readonly DependencyProperty EnablePclExpanderMotionProperty =
        DependencyProperty.RegisterAttached(
            "EnablePclExpanderMotion",
            typeof(bool),
            typeof(UiMotion),
            new PropertyMetadata(false, OnEnablePclExpanderMotionChanged));

    public static bool GetEnablePclExpanderMotion(DependencyObject obj) => (bool)obj.GetValue(EnablePclExpanderMotionProperty);
    public static void SetEnablePclExpanderMotion(DependencyObject obj, bool value) => obj.SetValue(EnablePclExpanderMotionProperty, value);

    private static readonly DependencyProperty ExpanderGenerationProperty =
        DependencyProperty.RegisterAttached("ExpanderGeneration", typeof(int), typeof(UiMotion), new PropertyMetadata(0));

    private static void OnEnablePclExpanderMotionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Expander exp || e.NewValue is not true) return;
        exp.Loaded -= OnExpanderLoaded;
        exp.Expanded -= OnExpanderExpanded;
        exp.Collapsed -= OnExpanderCollapsed;
        exp.Loaded += OnExpanderLoaded;
        exp.Expanded += OnExpanderExpanded;
        exp.Collapsed += OnExpanderCollapsed;
    }

    private static (Border? Host, Border? Slide, TranslateTransform? Trans, RotateTransform? Chevron) GetExpanderParts(Expander exp)
    {
        exp.ApplyTemplate();
        var host = exp.Template.FindName("ContentHost", exp) as Border;
        var slide = exp.Template.FindName("ContentSlide", exp) as Border;
        var trans = exp.Template.FindName("ExpTrans", exp) as TranslateTransform;
        RotateTransform? chevron = null;
        if (exp.Template.FindName("HeaderToggle", exp) is System.Windows.Controls.Primitives.ToggleButton toggle)
        {
            toggle.ApplyTemplate();
            chevron = toggle.Template.FindName("ChevronRotate", toggle) as RotateTransform;
        }
        return (host, slide, trans, chevron);
    }

    private static void OnExpanderLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Expander exp) return;
        var (host, slide, trans, chevron) = GetExpanderParts(exp);
        if (host == null) return;
        host.BeginAnimation(FrameworkElement.HeightProperty, null);
        slide?.BeginAnimation(UIElement.OpacityProperty, null);
        trans?.BeginAnimation(TranslateTransform.YProperty, null);
        chevron?.BeginAnimation(RotateTransform.AngleProperty, null);

        if (exp.IsExpanded)
        {
            host.Visibility = Visibility.Visible;
            host.Height = double.NaN;
            if (slide != null) slide.Opacity = 1;
            if (trans != null) trans.Y = 0;
            if (chevron != null) chevron.Angle = 180;
        }
        else
        {
            host.Visibility = Visibility.Collapsed;
            host.Height = 0;
            if (slide != null) slide.Opacity = 0;
            if (trans != null) trans.Y = -8;
            if (chevron != null) chevron.Angle = 0;
        }
    }

    private static void OnExpanderExpanded(object sender, RoutedEventArgs e)
    {
        if (sender is not Expander exp || !ReferenceEquals(e.OriginalSource, exp)) return;
        var (host, slide, trans, chevron) = GetExpanderParts(exp);
        if (host == null) return;

        int gen = (int)exp.GetValue(ExpanderGenerationProperty) + 1;
        exp.SetValue(ExpanderGenerationProperty, gen);

        double startH = host.Visibility == Visibility.Visible ? host.ActualHeight : 0;
        double startOpacity = slide?.Opacity ?? 0;
        double startY = trans?.Y ?? -8;

        host.BeginAnimation(FrameworkElement.HeightProperty, null);
        slide?.BeginAnimation(UIElement.OpacityProperty, null);
        trans?.BeginAnimation(TranslateTransform.YProperty, null);
        chevron?.BeginAnimation(RotateTransform.AngleProperty, null);

        host.Visibility = Visibility.Visible;
        if (!AnimationsEnabled)
        {
            host.Height = double.NaN;
            if (slide != null) slide.Opacity = 1;
            if (trans != null) trans.Y = 0;
            if (chevron != null) chevron.Angle = 180;
            return;
        }

        double availW = exp.ActualWidth > 4
            ? Math.Max(60, exp.ActualWidth - exp.BorderThickness.Left - exp.BorderThickness.Right)
            : double.PositiveInfinity;
        double targetH = 0;
        if (slide != null)
        {
            slide.Measure(new Size(availW, double.PositiveInfinity));
            targetH = slide.DesiredSize.Height;
        }

        if (targetH <= 1)
        {
            host.Height = double.NaN;
            if (slide != null) slide.Opacity = 1;
            if (trans != null) trans.Y = 0;
            if (chevron != null) chevron.Angle = 180;
            return;
        }

        double animTargetH = Math.Min(targetH, 420.0);
        if (startH >= animTargetH) startH = 0;
        host.Height = startH;

        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        var heightAnim = new DoubleAnimation(startH, animTargetH, TimeSpan.FromMilliseconds(185))
        {
            EasingFunction = easeOut,
            FillBehavior = FillBehavior.HoldEnd
        };
        heightAnim.Completed += (_, _) =>
        {
            if ((int)exp.GetValue(ExpanderGenerationProperty) != gen || !exp.IsExpanded) return;
            host.BeginAnimation(FrameworkElement.HeightProperty, null);
            host.Height = double.NaN;
            if (slide != null)
            {
                slide.BeginAnimation(UIElement.OpacityProperty, null);
                slide.Opacity = 1;
            }
            if (trans != null)
            {
                trans.BeginAnimation(TranslateTransform.YProperty, null);
                trans.Y = 0;
            }
        };

        slide?.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(startOpacity, 1.0, TimeSpan.FromMilliseconds(140)) { EasingFunction = easeOut });
        trans?.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(startY < -0.5 ? startY : -8.0, 0.0, TimeSpan.FromMilliseconds(185)) { EasingFunction = easeOut });
        chevron?.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(180.0, TimeSpan.FromMilliseconds(170)) { EasingFunction = easeOut });
        host.BeginAnimation(FrameworkElement.HeightProperty, heightAnim);
    }

    private static void OnExpanderCollapsed(object sender, RoutedEventArgs e)
    {
        if (sender is not Expander exp || !ReferenceEquals(e.OriginalSource, exp)) return;
        var (host, slide, trans, chevron) = GetExpanderParts(exp);
        if (host == null) return;

        int gen = (int)exp.GetValue(ExpanderGenerationProperty) + 1;
        exp.SetValue(ExpanderGenerationProperty, gen);

        double startH = host.ActualHeight;
        double startOpacity = slide?.Opacity ?? 1;
        double startY = trans?.Y ?? 0;

        host.BeginAnimation(FrameworkElement.HeightProperty, null);
        slide?.BeginAnimation(UIElement.OpacityProperty, null);
        trans?.BeginAnimation(TranslateTransform.YProperty, null);
        chevron?.BeginAnimation(RotateTransform.AngleProperty, null);

        if (!AnimationsEnabled || startH <= 1)
        {
            host.Visibility = Visibility.Collapsed;
            host.Height = 0;
            if (slide != null) slide.Opacity = 0;
            if (trans != null) trans.Y = -8;
            if (chevron != null) chevron.Angle = 0;
            return;
        }

        double animStartH = Math.Min(startH, 420.0);
        host.Visibility = Visibility.Visible;
        host.Height = animStartH;

        var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        chevron?.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(155)) { EasingFunction = easeIn });

        var fadeOut = new DoubleAnimation(startOpacity, 0.0, TimeSpan.FromMilliseconds(120)) { EasingFunction = easeIn };
        var shrinkH = new DoubleAnimation(animStartH, 0.0, TimeSpan.FromMilliseconds(160)) { EasingFunction = easeOut, FillBehavior = FillBehavior.HoldEnd };
        var slideUp = new DoubleAnimation(startY, -6.0, TimeSpan.FromMilliseconds(160)) { EasingFunction = easeIn };

        shrinkH.Completed += (_, _) =>
        {
            if ((int)exp.GetValue(ExpanderGenerationProperty) != gen || exp.IsExpanded) return;
            host.Visibility = Visibility.Collapsed;
            host.BeginAnimation(FrameworkElement.HeightProperty, null);
            host.Height = 0;
            slide?.BeginAnimation(UIElement.OpacityProperty, null);
            if (slide != null) slide.Opacity = 0;
            trans?.BeginAnimation(TranslateTransform.YProperty, null);
            if (trans != null) trans.Y = -8;
        };

        slide?.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        trans?.BeginAnimation(TranslateTransform.YProperty, slideUp);
        host.BeginAnimation(FrameworkElement.HeightProperty, shrinkH);
    }

    private static TranslateTransform EnsureTranslate(FrameworkElement el)
    {
        if (el.RenderTransform is TranslateTransform tt) return tt;
        var created = new TranslateTransform();
        el.RenderTransform = created;
        return created;
    }

    private static void ClearElementClocks(FrameworkElement el, TranslateTransform? tt)
    {
        el.BeginAnimation(UIElement.OpacityProperty, null);
        el.Opacity = 1.0;
        if (tt != null)
        {
            tt.BeginAnimation(TranslateTransform.XProperty, null);
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            tt.X = 0;
            tt.Y = 0;
        }
    }
}
