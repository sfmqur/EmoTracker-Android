using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Scales its content (pack layouts are designed in desktop pixels) to use
    /// the space it is given:
    ///   FitBoth  - as large as fits entirely, for the item tracker page.
    ///   FitWidth - as wide as fits, scrolling vertically, for long pages
    ///              such as pack settings.
    /// The scale is clamped to [MinScale, MaxScale]; content that is still too
    /// large at MinScale scrolls.
    /// </summary>
    public class ScaleToFit : Control
    {
        public enum FitMode { FitBoth, FitWidth }

        readonly ScrollViewer mScroll;
        readonly LayoutTransformControl mTransform;
        readonly ScaleTransform mScale = new ScaleTransform(1, 1);
        readonly Control mContent;

        public FitMode Mode { get; set; } = FitMode.FitBoth;
        public double MinScale { get; set; } = 0.5;
        public double MaxScale { get; set; } = 2.5;

        public ScaleToFit(Control content)
        {
            mContent = content;
            mTransform = new LayoutTransformControl
            {
                LayoutTransform = mScale,
                Child = content,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            mScroll = new ScrollViewer
            {
                Content = mTransform,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            };
            // App.axaml turns clipping off app-wide (for desktop pack
            // layouts); a scrolling page must clip.
            ClipToBounds = true;
            mScroll.ClipToBounds = true;
            LogicalChildren.Add(mScroll);
            VisualChildren.Add(mScroll);

            // Pack layouts grow after their first measure (layout hosts build
            // their trees on attach, item images arrive later). The scroll
            // viewer absorbs such changes, so re-fit whenever the content's
            // natural size changes.
            content.SizeChanged += (_, _) => InvalidateMeasure();
        }

        /// <summary>
        /// When the content is a <see cref="StackPanel"/> with several
        /// children, lay them out side by side or stacked, whichever allows
        /// the larger scale (side by side on a wide screen, stacked on a tall
        /// one, decided by the actual content sizes).
        /// </summary>
        public bool AdaptiveOrientation { get; set; }

        protected override Size MeasureOverride(Size availableSize)
        {
            // Measure once first: the content only joins the visual tree
            // (and builds its layout) when the scroll viewer's template is
            // applied.
            mScroll.Measure(availableSize);

            if (AdaptiveOrientation && mContent is StackPanel stack && stack.Children.Count > 1)
            {
                double horizontal = ScaleFor(availableSize, Orientation.Horizontal, stack);
                double vertical = ScaleFor(availableSize, Orientation.Vertical, stack);
                var best = horizontal > vertical ? Orientation.Horizontal : Orientation.Vertical;
                if (stack.Orientation != best)
                    stack.Orientation = best;
            }
            double scale = ScaleFor(availableSize, null, null);

            if (Math.Abs(mScale.ScaleX - scale) > 0.001)
            {
                mScale.ScaleX = scale;
                mScale.ScaleY = scale;
            }

            mTransform.VerticalAlignment = Mode == FitMode.FitBoth ? VerticalAlignment.Center : VerticalAlignment.Top;
            mScroll.Measure(availableSize);
            return mScroll.DesiredSize;
        }

        double ScaleFor(Size availableSize, Orientation? orientation, StackPanel stack)
        {
            if (orientation.HasValue && stack.Orientation != orientation.Value)
                stack.Orientation = orientation.Value;

            mContent.Measure(Size.Infinity);
            var natural = mContent.DesiredSize;
            if (natural.Width <= 0 || natural.Height <= 0 || double.IsInfinity(availableSize.Width))
                return 1;

            double sx = availableSize.Width / natural.Width;
            double sy = double.IsInfinity(availableSize.Height) ? sx : availableSize.Height / natural.Height;
            double scale = Mode == FitMode.FitBoth ? Math.Min(sx, sy) : sx;
            scale = Math.Clamp(scale, MinScale, MaxScale);
            // Avoid relayout churn from tiny changes.
            return Math.Floor(scale * 20) / 20;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            mScroll.Arrange(new Rect(finalSize));
            return finalSize;
        }
    }
}
