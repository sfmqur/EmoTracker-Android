using Avalonia;
using Avalonia.Controls;
using EmoTracker.Data.Layout;
using EmoTracker.UI;
using EmoTracker.UI.Media;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Shows a single <see cref="LayoutItem"/> (a piece of a pack layout, see
    /// <see cref="MobileLayoutPlan"/>) with the same element templates the
    /// desktop tracker uses. It is a <see cref="LayoutControl"/> so the item
    /// templates declared in LayoutControl.axaml apply; the desktop path that
    /// installs a whole <see cref="Layout"/> from DataContext is never used
    /// because DataContext here is never a Layout.
    ///
    /// The control tree is built only while the host is on screen and dropped
    /// when it leaves, like <see cref="PreparedLayoutHost"/>.
    /// </summary>
    public class MobileLayoutHost : LayoutControl
    {
        readonly ContentControl mPresenter = new ContentControl
        {
            HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Stretch,
        };

        LayoutItem mItem;
        bool mAttached;

        public MobileLayoutHost()
        {
            var root = this.FindControl<ContentControl>("RootHost");
            if (root != null)
                root.Content = mPresenter;
        }

        public MobileLayoutHost(LayoutItem item) : this()
        {
            Item = item;
        }

        public LayoutItem Item
        {
            get => mItem;
            set
            {
                if (ReferenceEquals(mItem, value))
                    return;
                mItem = value;
                Apply();
            }
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            mAttached = true;
            Apply();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            mAttached = false;
            Apply();
            base.OnDetachedFromVisualTree(e);
        }

        void Apply()
        {
            var wanted = mAttached ? mItem : null;
            if (ReferenceEquals(mPresenter.Content, wanted))
                return;

            // Clear first so a different item always gets a fresh tree.
            mPresenter.Content = null;
            mPresenter.Content = wanted;

            if (wanted != null)
            {
                VisibleImageBoost.BoostContent(wanted, ImagePriority.Normal);
                var images = ImageReferenceService.Instance;
                images.BoostDisplayedIcons = true;
                images.DeferIdlePrefetch = false;
                LayoutWarmup.Schedule();
            }
        }
    }
}
