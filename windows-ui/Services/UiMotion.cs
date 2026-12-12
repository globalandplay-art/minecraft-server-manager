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
        internal readonly List<(FrameworkElement Element, TranslateTransform Transform)> Animated = [];
        internal Action? OnCancelRestore;
        internal Action? OnFinalReset;

        public void ResetAfterSwap()
        {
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

    /// <summary>
    /// Smoothly animates a sidebar Border width between 0 and <paramref name="targetWidth"/> (~180ms),
    /// setting Visibility to Collapsed only after collapsing to 0 completes.
    /// </summary>
    private static readonly DependencyProperty SidebarWidthGenerationProperty =
        DependencyProperty.RegisterAttached("SidebarWidthGeneration", typeof(int), typeof(UiMotion), new PropertyMetadata(0));

    public static void AnimateSidebarWidth(
        Border sidebar,
        double targetWidth,
        bool collapseWhenZero,
        FrameworkElement? syncedContentHost = null)
    {
        int gen = (int)sidebar.GetValue(SidebarWidthGenerationProperty) + 1;
        sidebar.SetValue(SidebarWidthGenerationProperty, gen);

        double from = sidebar.Visibility == Visibility.Visible ? sidebar.ActualWidth : 0;

        sidebar.BeginAnimation(FrameworkElement.WidthProperty, null);
        var hostTt = syncedContentHost != null ? EnsureTranslate(syncedContentHost) : null;
        hostTt?.BeginAnimation(TranslateTransform.XProperty, null);
        if (hostTt != null) hostTt.X = 0;

        if (!AnimationsEnabled)
        {
            sidebar.Width = targetWidth;
            sidebar.Visibility = collapseWhenZero && targetWidth <= 0 ? Visibility.Collapsed : Visibility.Visible;
            return;
        }

        if (Math.Abs(from - targetWidth) < 0.5)
        {
            sidebar.Width = targetWidth;
            sidebar.Visibility = collapseWhenZero && targetWidth <= 0 ? Visibility.Collapsed : Visibility.Visible;
            return;
        }

        if (targetWidth > 0)
        {
            sidebar.Visibility = Visibility.Visible;
        }

        var dur = TimeSpan.FromMilliseconds(180);
        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };

        var anim = new DoubleAnimation(from, targetWidth, dur)
        {
            EasingFunction = easeOut,
            FillBehavior = FillBehavior.HoldEnd
        };
        anim.Completed += (_, _) =>
        {
            if ((int)sidebar.GetValue(SidebarWidthGenerationProperty) != gen) return;
            sidebar.BeginAnimation(FrameworkElement.WidthProperty, null);
            sidebar.Width = targetWidth;
            if (collapseWhenZero && targetWidth <= 0)
            {
                sidebar.Visibility = Visibility.Collapsed;
            }
        };

        if (hostTt != null)
        {
            double deltaX = from - targetWidth;
            hostTt.X = deltaX;
            var hostSlide = new DoubleAnimation(deltaX, 0.0, dur)
            {
                EasingFunction = easeOut,
                FillBehavior = FillBehavior.HoldEnd
            };
            hostSlide.Completed += (_, _) =>
            {
                if ((int)sidebar.GetValue(SidebarWidthGenerationProperty) != gen) return;
                hostTt.BeginAnimation(TranslateTransform.XProperty, null);
                hostTt.X = 0;
            };
            hostTt.BeginAnimation(TranslateTransform.XProperty, hostSlide);
        }

        sidebar.BeginAnimation(FrameworkElement.WidthProperty, anim);
    }

    /// <summary>
    /// PCL2-style horizontal inertial slide between two stacked views inside a clipped host:
    /// forward=true slides outgoing left (0 -> -48) and incoming in from right (+64 -> 0);
    /// forward=false reverses the inertia (outgoing 0 -> +48, incoming -48 -> 0).
    /// </summary>
    public static TransitionHandle PlayHorizontalSlideTransition(
        FrameworkElement outgoing,
        FrameworkElement incoming,
        bool forward)
    {
        var handle = new TransitionHandle();
        var outTt = EnsureTranslate(outgoing);
        var inTt = EnsureTranslate(incoming);

        void FinishClean()
        {
            outgoing.IsHitTestVisible = true;
            outgoing.Visibility = Visibility.Collapsed;
            ClearElementClocks(outgoing, outTt);

            incoming.IsHitTestVisible = true;
            incoming.Visibility = Visibility.Visible;
            ClearElementClocks(incoming, inTt);
        }

        if (!AnimationsEnabled)
        {
            FinishClean();
            return handle;
        }

        handle.OnCancelRestore = FinishClean;

        double outToX = forward ? -48.0 : 48.0;
        double inFromX = forward ? 64.0 : -48.0;

        outgoing.IsHitTestVisible = false;
        outgoing.Visibility = Visibility.Visible;
        outgoing.BeginAnimation(UIElement.OpacityProperty, null);
        outTt.BeginAnimation(TranslateTransform.XProperty, null);
        outgoing.Opacity = 1.0;
        outTt.X = 0;

        incoming.IsHitTestVisible = true;
        incoming.Visibility = Visibility.Visible;
        incoming.BeginAnimation(UIElement.OpacityProperty, null);
        inTt.BeginAnimation(TranslateTransform.XProperty, null);
        incoming.Opacity = 0;
        inTt.X = inFromX;

        var outDuration = TimeSpan.FromMilliseconds(155);
        var inDuration = TimeSpan.FromMilliseconds(245);
        var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };

        var outFade = new DoubleAnimation(1.0, 0.0, outDuration) { EasingFunction = easeIn, FillBehavior = FillBehavior.HoldEnd };
        var outSlide = new DoubleAnimation(0.0, outToX, outDuration) { EasingFunction = easeIn, FillBehavior = FillBehavior.HoldEnd };
        outFade.Completed += (_, _) =>
        {
            if (handle.Cancelled) return;
            outgoing.Visibility = Visibility.Collapsed;
            outgoing.IsHitTestVisible = true;
            ClearElementClocks(outgoing, outTt);
        };

        var inFade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(140))
        {
            BeginTime = TimeSpan.FromMilliseconds(35),
            EasingFunction = easeOut,
            FillBehavior = FillBehavior.HoldEnd
        };
        var inSlide = new DoubleAnimation(inFromX, 0.0, inDuration)
        {
            BeginTime = TimeSpan.FromMilliseconds(25),
            EasingFunction = easeOut,
            FillBehavior = FillBehavior.HoldEnd
        };
        inSlide.Completed += (_, _) =>
        {
            if (handle.Cancelled) return;
            handle.OnCancelRestore = null;
            ClearElementClocks(incoming, inTt);
        };

        handle.Animated.Add((outgoing, outTt));
        handle.Animated.Add((incoming, inTt));
        outgoing.BeginAnimation(UIElement.OpacityProperty, outFade);
        outTt.BeginAnimation(TranslateTransform.XProperty, outSlide);
        incoming.BeginAnimation(UIElement.OpacityProperty, inFade);
        inTt.BeginAnimation(TranslateTransform.XProperty, inSlide);

        return handle;
    }

    /// <summary>
    /// Lightweight drop-in for dialogs, drawers, and sub-section panels.
    /// </summary>
    public static void PlayDropIn(params FrameworkElement?[] groups)
    {
        PlayEnterModules(groups, viewport: null, rowStaggerMs: 20.0);
    }

    /// <summary>
    /// Req #4 / #7: Exits sidebar nav items bottom-to-top moving leftward (~16ms stagger).
    /// </summary>
    public static TransitionHandle PlaySidebarNavExit(Panel? panel, Action? onCompleted = null, bool restoreOnComplete = false)
    {
        var handle = new TransitionHandle();
        if (panel == null)
        {
            onCompleted?.Invoke();
            return handle;
        }

        var items = panel.Children.OfType<FrameworkElement>().Where(el => el.Visibility == Visibility.Visible).ToList();
        void Restore()
        {
            panel.IsHitTestVisible = true;
            ResetModules(items);
        }

        handle.OnFinalReset = Restore;

        if (!AnimationsEnabled || items.Count == 0)
        {
            if (restoreOnComplete) Restore();
            else
            {
                panel.IsHitTestVisible = false;
                foreach (var el in items) el.Opacity = 0.0;
            }
            onCompleted?.Invoke();
            return handle;
        }

        panel.IsHitTestVisible = false;
        handle.OnCancelRestore = Restore;

        // Bottom-to-top retract order
        items.Reverse();
        double stepMs = items.Count <= 1 ? 0 : Math.Min(16.0, 96.0 / (items.Count - 1));
        var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
        DoubleAnimation? last = null;
        var scheduled = new List<(FrameworkElement El, TranslateTransform Tt, DoubleAnimation Fade, DoubleAnimation SlideX, DoubleAnimation SlideY)>();

        for (int i = 0; i < items.Count; i++)
        {
            var el = items[i];
            var tt = EnsureTranslate(el);
            double curOpacity = el.Opacity;
            double curX = tt.X;
            double curY = tt.Y;
            el.BeginAnimation(UIElement.OpacityProperty, null);
            tt.BeginAnimation(TranslateTransform.XProperty, null);
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            el.Opacity = curOpacity;
            tt.X = curX;
            tt.Y = curY;

            if (curOpacity <= 0.01)
            {
                el.Opacity = 0.0;
                continue;
            }

            var delay = TimeSpan.FromMilliseconds(i * stepMs);
            var dur = TimeSpan.FromMilliseconds(95);
            var fade = new DoubleAnimation(curOpacity, 0.0, dur) { BeginTime = delay, EasingFunction = easeIn, FillBehavior = FillBehavior.HoldEnd };
            var slideX = new DoubleAnimation(curX, curX - 18.0, dur) { BeginTime = delay, EasingFunction = easeIn, FillBehavior = FillBehavior.HoldEnd };
            var slideY = new DoubleAnimation(curY, curY - 4.0, dur) { BeginTime = delay, EasingFunction = easeIn, FillBehavior = FillBehavior.HoldEnd };

            handle.Animated.Add((el, tt));
            scheduled.Add((el, tt, fade, slideX, slideY));
            last = fade;
        }

        if (last == null)
        {
            if (restoreOnComplete) Restore();
            onCompleted?.Invoke();
            return handle;
        }

        last.Completed += (_, _) =>
        {
            if (handle.Cancelled) return;
            handle.OnCancelRestore = null;
            if (restoreOnComplete)
            {
                Restore();
            }
            else
            {
                foreach (var (el, tt, _, _, _) in scheduled)
                {
                    el.BeginAnimation(UIElement.OpacityProperty, null);
                    tt.BeginAnimation(TranslateTransform.XProperty, null);
                    tt.BeginAnimation(TranslateTransform.YProperty, null);
                    el.Opacity = 0.0;
                    tt.X = -18.0;
                    tt.Y = -4.0;
                }
                handle.Animated.Clear();
            }
            onCompleted?.Invoke();
        };

        foreach (var (el, tt, fade, slideX, slideY) in scheduled)
        {
            el.BeginAnimation(UIElement.OpacityProperty, fade);
            tt.BeginAnimation(TranslateTransform.XProperty, slideX);
            tt.BeginAnimation(TranslateTransform.YProperty, slideY);
        }

        return handle;
    }

    /// <summary>
    /// Req #4: Enters sidebar nav items top-to-bottom sliding rightward from the left edge.
    /// </summary>
    public static TransitionHandle PlaySidebarNavEnter(Panel? panel, Action? onCompleted = null)
    {
        var handle = new TransitionHandle();
        if (panel == null)
        {
            onCompleted?.Invoke();
            return handle;
        }

        panel.IsHitTestVisible = true;
        var items = panel.Children.OfType<FrameworkElement>().Where(el => el.Visibility == Visibility.Visible).ToList();
        if (!AnimationsEnabled || items.Count == 0)
        {
            ResetModules(items);
            onCompleted?.Invoke();
            return handle;
        }

        double stepMs = items.Count <= 1 ? 0 : Math.Min(20.0, 120.0 / (items.Count - 1));
        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };

        for (int i = 0; i < items.Count; i++)
        {
            var el = items[i];
            bool isLast = i == items.Count - 1;
            var tt = EnsureTranslate(el);
            el.BeginAnimation(UIElement.OpacityProperty, null);
            tt.BeginAnimation(TranslateTransform.XProperty, null);
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            el.Opacity = 0.0;
            tt.X = -18.0;
            tt.Y = -8.0;

            var delay = TimeSpan.FromMilliseconds(i * stepMs);
            var fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(110)) { BeginTime = delay, EasingFunction = easeOut, FillBehavior = FillBehavior.HoldEnd };
            var slideX = new DoubleAnimation(-18.0, 0.0, TimeSpan.FromMilliseconds(190)) { BeginTime = delay, EasingFunction = easeOut, FillBehavior = FillBehavior.HoldEnd };
            var slideY = new DoubleAnimation(-8.0, 0.0, TimeSpan.FromMilliseconds(190)) { BeginTime = delay, EasingFunction = easeOut, FillBehavior = FillBehavior.HoldEnd };

            slideX.Completed += (_, _) =>
            {
                if (handle.Cancelled) return;
                ClearElementClocks(el, tt);
                if (isLast) onCompleted?.Invoke();
            };

            handle.Animated.Add((el, tt));
            el.BeginAnimation(UIElement.OpacityProperty, fade);
            tt.BeginAnimation(TranslateTransform.XProperty, slideX);
            tt.BeginAnimation(TranslateTransform.YProperty, slideY);
        }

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

        if (startH >= targetH) startH = 0;
        host.Height = startH;

        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        var heightAnim = new DoubleAnimation(startH, targetH, TimeSpan.FromMilliseconds(185))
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

        host.Visibility = Visibility.Visible;
        host.Height = startH;

        var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        chevron?.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(155)) { EasingFunction = easeIn });

        var fadeOut = new DoubleAnimation(startOpacity, 0.0, TimeSpan.FromMilliseconds(120)) { EasingFunction = easeIn };
        var shrinkH = new DoubleAnimation(startH, 0.0, TimeSpan.FromMilliseconds(160)) { EasingFunction = easeOut, FillBehavior = FillBehavior.HoldEnd };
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
