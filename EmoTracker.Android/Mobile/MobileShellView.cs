using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using EmoTracker.Droid;
using System.ComponentModel;
using System.Linq;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Root view of the Android app (replaces the desktop MainWindow).
    ///
    /// Interim shell for plan step 4: proves packs load and render on device by
    /// hosting the pack's existing tracker layout unchanged. It will be replaced
    /// by the bottom-toolbar shell (Map | Items | Pins | Menu) in step 5.
    /// </summary>
    public class MobileShellView : UserControl
    {
        readonly WindowContext mWindowContext;
        readonly UI.LayoutControl mLayoutControl;
        readonly TextBlock mTitle;
        readonly Panel mPackPicker;

        public MobileShellView()
        {
            Background = Brushes.Black;

            Serilog.Log.Information("EmoTracker for Android {Version} starting; user directory {Path}",
                AndroidPlatform.DisplayVersion, Core.UserDirectory.Path);

            // Same order as MainWindow: the per-window context exists before
            // ApplicationModel initializes (which may auto-load the last pack).
            mWindowContext = new WindowContext("primary") { OwnerWindow = this };

            mTitle = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var packsButton = new Button { Content = "Packs", MinHeight = 40 };
            packsButton.Click += (_, _) => ShowPackPicker();

            var topBar = new DockPanel { Margin = new Thickness(8, 4) };
            DockPanel.SetDock(packsButton, Dock.Right);
            topBar.Children.Add(packsButton);
            topBar.Children.Add(mTitle);

            mLayoutControl = new UI.LayoutControl();
            mPackPicker = new Panel { IsVisible = false, Background = new SolidColorBrush(Color.FromArgb(0xE0, 0, 0, 0)) };

            var content = new DockPanel();
            DockPanel.SetDock(topBar, Dock.Top);
            content.Children.Add(topBar);
            content.Children.Add(mLayoutControl);

            Content = new Panel
            {
                Children = { content, mPackPicker, new MobileDialogHost() },
            };

            ApplicationModel.Instance.Initialize();
            DataContext = ApplicationModel.Instance;

            ApplicationModel.Instance.RegisterWindow(mWindowContext);
            var primary = ApplicationModel.Instance.PrimaryState;
            if (primary != null)
                mWindowContext.AddState(primary);
            ApplicationModel.Instance.CurrentlyActiveWindowContext = mWindowContext;

            mWindowContext.PropertyChanged += OnWindowContextPropertyChanged;
            PackageLoader.OnPackageLoadComplete += OnAnyPackageLoadComplete;

            MobileSession.TryResume();
            RefreshTrackerLayout();
        }

        void OnWindowContextPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(WindowContext.ActiveState))
                RefreshTrackerLayout();
        }

        void OnAnyPackageLoadComplete(object sender, PackageLoader.PackageLoadEventArgs e)
        {
            if (e?.Target != null && ReferenceEquals(e.Target, mWindowContext.ActiveState))
                Dispatcher.UIThread.Post(RefreshTrackerLayout);
        }

        protected override void OnSizeChanged(SizeChangedEventArgs e)
        {
            base.OnSizeChanged(e);
            if ((e.PreviousSize.Height > e.PreviousSize.Width) != (e.NewSize.Height > e.NewSize.Width))
                RefreshTrackerLayout();
        }

        // Mirrors MainWindow.RefreshTrackerLayout: portrait prefers the pack's
        // vertical layout, landscape its horizontal one, both falling back to
        // tracker_default.
        void RefreshTrackerLayout()
        {
            bool vertical = Bounds.Height > Bounds.Width;

            Data.Layout.Layout layout = null;
            var layouts = mWindowContext.ActiveState?.Layouts;
            if (layouts != null)
            {
                layout = vertical
                    ? layouts.FindLayout("tracker_vertical") ?? layouts.FindLayout("tracker_default")
                    : layouts.FindLayout("tracker_horizontal") ?? layouts.FindLayout("tracker_default");
            }
            layout ??= vertical
                ? ApplicationModel.Instance.TrackerVerticalLayout
                : ApplicationModel.Instance.TrackerHorizontalLayout;

            if (!ReferenceEquals(mLayoutControl.DataContext, layout))
            {
                // Clear first to force a full visual rebuild (see MainWindow).
                mLayoutControl.DataContext = null;
                mLayoutControl.DataContext = layout;
            }

            var pkg = mWindowContext.ActiveState?.PackageInstance?.GamePackage;
            mTitle.Text = pkg != null
                ? pkg.DisplayName
                : "EmoTracker " + AndroidPlatform.DisplayVersion + " - no pack loaded";
        }

        void ShowPackPicker()
        {
            var list = new StackPanel { Spacing = 8, Margin = new Thickness(16) };
            list.Children.Add(new TextBlock { Text = "Installed packs", FontSize = 20, Margin = new Thickness(0, 0, 0, 8) });

            var packs = PackageManager.Instance.InstalledPackages.OrderBy(p => p.DisplayName).ToList();
            if (packs.Count == 0)
            {
                list.Children.Add(new TextBlock
                {
                    Text = "No packs installed. Copy pack .zip files to:\n" + PackageManager.PackInstallPath,
                    TextWrapping = TextWrapping.Wrap,
                });
            }

            foreach (var pack in packs)
            {
                var b = new Button { Content = pack.DisplayName, MinHeight = 48, HorizontalAlignment = HorizontalAlignment.Stretch };
                b.Click += (_, _) =>
                {
                    mPackPicker.IsVisible = false;
                    ApplicationModel.Instance.ActivatePackage(pack);
                };
                list.Children.Add(b);
            }

            var close = new Button { Content = "Close", MinHeight = 48, HorizontalAlignment = HorizontalAlignment.Right };
            close.Click += (_, _) => mPackPicker.IsVisible = false;
            list.Children.Add(close);

            list.Children.Add(new TextBlock { Text = "EmoTracker for Android " + AndroidPlatform.DisplayVersion, Opacity = 0.6, Margin = new Thickness(0, 16, 0, 0) });

            mPackPicker.Children.Clear();
            mPackPicker.Children.Add(new ScrollViewer { Content = list, MaxWidth = 600 });
            mPackPicker.IsVisible = true;
        }
    }
}
