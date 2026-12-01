using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using EmoTracker.Data.Locations;
using Location = EmoTracker.Data.Locations.Location;
using System.ComponentModel;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Location details for the map tab, replacing the desktop popup that
    /// opens next to a location. Shows the pack's usual location view
    /// (<see cref="UI.LocationControl"/>: sections, item capture, notes)
    /// enlarged for touch, with Pin and Clear buttons standing in for the
    /// desktop's double-click and right-click.
    ///
    /// A bottom sheet in portrait, a side panel in landscape, where height is
    /// scarce.
    /// </summary>
    public class MobileLocationSheet : Border
    {
        static readonly IBrush SheetBackground = new SolidColorBrush(Color.Parse("#FF202020"));

        // A new LocationControl per location: reusing one and swapping its
        // DataContext leaves its title showing the first location.
        readonly ContentControl mDetails = new ContentControl();
        readonly Button mPin = new Button();
        Location mLocation;

        public MobileLocationSheet()
        {
            Background = SheetBackground;
            ClipToBounds = true;
            BorderBrush = new SolidColorBrush(Color.Parse("#FF505050"));
            IsVisible = false;

            mPin.Click += (_, _) =>
            {
                if (mLocation != null)
                    mLocation.Pinned = !mLocation.Pinned;
            };

            var clear = ActionButton("Clear all");
            clear.Click += (_, _) =>
            {
                if (mLocation == null)
                    return;
                // Same as a desktop right-click on the map location.
                using (mLocation.OpenTransaction())
                {
                    mLocation.FullClearAllPossible();
                    mLocation.ModifiedByUser = true;
                }
            };

            var close = ActionButton("Close");
            close.Click += (_, _) => Show(null);

            StyleAction(mPin);
            var actions = new UniformGrid { Rows = 1, Margin = new Thickness(8) };
            actions.Children.Add(mPin);
            actions.Children.Add(clear);
            actions.Children.Add(close);

            var body = new ScaleToFit(mDetails)
            {
                Mode = ScaleToFit.FitMode.FitWidth,
                MinScale = 1,
                MaxScale = 1.75,
                Margin = new Thickness(8, 8, 8, 0),
            };

            var layout = new DockPanel();
            DockPanel.SetDock(actions, Dock.Bottom);
            layout.Children.Add(actions);
            layout.Children.Add(body);
            Child = layout;
        }

        public Location Location => mLocation;

        /// <summary>Shows <paramref name="location"/>, or hides the sheet when null.</summary>
        public void Show(Location location)
        {
            if (mLocation != null)
                mLocation.PropertyChanged -= OnLocationPropertyChanged;

            mLocation = location;
            mDetails.Content = location != null ? new UI.LocationControl { DataContext = location } : null;
            IsVisible = location != null;

            if (mLocation != null)
            {
                mLocation.PropertyChanged += OnLocationPropertyChanged;
                UpdatePinText();
            }
        }

        public void SetLandscape(bool landscape, Size area)
        {
            if (landscape)
            {
                HorizontalAlignment = HorizontalAlignment.Right;
                VerticalAlignment = VerticalAlignment.Stretch;
                Width = System.Math.Min(380, area.Width * 0.5);
                Height = double.NaN;
                MaxHeight = double.PositiveInfinity;
                BorderThickness = new Thickness(1, 0, 0, 0);
                CornerRadius = new CornerRadius(12, 0, 0, 12);
            }
            else
            {
                HorizontalAlignment = HorizontalAlignment.Stretch;
                VerticalAlignment = VerticalAlignment.Bottom;
                Width = double.NaN;
                MaxHeight = area.Height * 0.55;
                BorderThickness = new Thickness(0, 1, 0, 0);
                CornerRadius = new CornerRadius(12, 12, 0, 0);
            }
        }

        void OnLocationPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Location.Pinned))
                UpdatePinText();
        }

        void UpdatePinText()
        {
            mPin.Content = mLocation != null && mLocation.Pinned ? "Unpin" : "Pin";
        }

        static Button ActionButton(string text)
        {
            var b = new Button { Content = text };
            StyleAction(b);
            return b;
        }

        static void StyleAction(Button b)
        {
            b.MinHeight = 48;
            b.Margin = new Thickness(4, 0);
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalContentAlignment = HorizontalAlignment.Center;
            b.VerticalContentAlignment = VerticalAlignment.Center;
        }
    }
}
