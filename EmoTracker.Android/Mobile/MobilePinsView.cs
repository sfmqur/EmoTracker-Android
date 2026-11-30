using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using EmoTracker.Data.Sessions;
using System.Collections.Specialized;
using Location = EmoTracker.Data.Locations.Location;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// The Pins tab: every pinned location of the active tracker state as a
    /// card (the pack's location view, enlarged) with Unpin and Clear
    /// buttons. Reads the state's pinned-locations list directly, so it does
    /// not depend on the pack having a pins panel in its layout.
    /// </summary>
    public class MobilePinsView : UserControl
    {
        const double CardWidth = 340;
        static readonly IBrush CardBackground = new SolidColorBrush(Color.Parse("#FF1E1E1E"));

        readonly WrapPanel mCards = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        readonly TextBlock mEmpty = new TextBlock
        {
            Text = "No pinned locations.\nTap a location on the map and choose Pin.",
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.6,
            Margin = new Thickness(24),
        };

        INotifyCollectionChanged mSubscribed;
        TrackerState mState;

        public MobilePinsView()
        {
            var scroll = new ScrollViewer
            {
                Content = mCards,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                ClipToBounds = true,
            };
            Content = new Panel { Children = { scroll, mEmpty } };
        }

        public void Bind(TrackerState state)
        {
            if (mSubscribed != null)
                mSubscribed.CollectionChanged -= OnPinnedChanged;
            mSubscribed = null;
            mState = state;

            if (state?.Locations?.PinnedLocations is INotifyCollectionChanged ncc)
            {
                mSubscribed = ncc;
                ncc.CollectionChanged += OnPinnedChanged;
            }
            Refresh();
        }

        void OnPinnedChanged(object sender, NotifyCollectionChangedEventArgs e) => Refresh();

        void Refresh()
        {
            mCards.Children.Clear();
            var pinned = mState?.Locations?.PinnedLocations;
            if (pinned != null)
            {
                foreach (Location location in pinned)
                    mCards.Children.Add(BuildCard(location));
            }
            mEmpty.IsVisible = mCards.Children.Count == 0;
        }

        static Control BuildCard(Location location)
        {
            var details = new UI.LocationControl { DataContext = location };
            var scaled = new LayoutTransformControl
            {
                LayoutTransform = new ScaleTransform(1.4, 1.4),
                Child = details,
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            var unpin = CardButton("Unpin");
            unpin.Click += (_, _) => location.Pinned = false;

            var clear = CardButton("Clear all");
            clear.Click += (_, _) =>
            {
                // Same as a desktop right-click on the location.
                using (location.OpenTransaction())
                {
                    location.FullClearAllPossible();
                    location.ModifiedByUser = true;
                }
            };

            var actions = new UniformGrid { Rows = 1, Margin = new Thickness(0, 8, 0, 0) };
            actions.Children.Add(unpin);
            actions.Children.Add(clear);

            var layout = new DockPanel();
            DockPanel.SetDock(actions, Dock.Bottom);
            layout.Children.Add(actions);
            layout.Children.Add(scaled);

            return new Border
            {
                Width = CardWidth,
                Margin = new Thickness(6),
                Padding = new Thickness(8),
                CornerRadius = new CornerRadius(10),
                Background = CardBackground,
                ClipToBounds = true,
                Child = layout,
            };
        }

        static Button CardButton(string text)
        {
            return new Button
            {
                Content = text,
                MinHeight = 44,
                Margin = new Thickness(4, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
        }
    }
}
