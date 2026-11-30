using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using EmoTracker.Data.Core.Transactions.Processors;
using EmoTracker.Data.Locations;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using EmoTracker.Droid;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Root view of the Android app (replaces the desktop MainWindow).
    ///
    /// Four tabs: Map | Items | Pins | Menu. The pack's tracker layout is split
    /// into those tabs by <see cref="MobileLayoutPlan"/>. Navigation is a rail
    /// on the left when the screen is wider than tall (both AYN Thor screens,
    /// phones in landscape) and a bottom bar in portrait, so short landscape
    /// screens don't lose height to the toolbar. Map and Pins are hidden for
    /// packs without maps (items-only variants).
    /// </summary>
    public class MobileShellView : UserControl
    {
        enum Tab { Map, Items, Pins, Menu }

        static readonly IBrush NavBackground = new SolidColorBrush(Color.Parse("#FF1A1A1A"));
        static readonly IBrush ChipBackground = new SolidColorBrush(Color.Parse("#FF1A1A1A"));
        static readonly IBrush SelectedBackground = new SolidColorBrush(Color.Parse("#FF2F4F7F"));
        static readonly IBrush SelectedForeground = new SolidColorBrush(Color.Parse("#FFB8D4FF"));
        static readonly IBrush NormalForeground = new SolidColorBrush(Color.Parse("#FFBDBDBD"));

        // Material Design Icons (Pictogrammers, Apache 2.0): map, view-grid,
        // pin, menu, content-save, undo.
        const string SaveIcon = "M15,9H5V5H15M12,19A3,3 0 0,1 9,16A3,3 0 0,1 12,13A3,3 0 0,1 15,16A3,3 0 0,1 12,19M17,3H5C3.89,3 3,3.9 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V7L17,3Z";
        const string UndoIcon = "M12.5,8C9.85,8 7.45,9 5.6,10.6L2,7V16H11L7.38,12.38C8.77,11.22 10.54,10.5 12.5,10.5C16.04,10.5 19.05,12.81 20.1,16L22.47,15.22C21.08,11.03 17.15,8 12.5,8Z";
        static readonly Dictionary<Tab, string> TabIcons = new Dictionary<Tab, string>
        {
            [Tab.Map] = "M15,19L9,16.89V5L15,7.11M20.5,3C20.44,3 20.39,3 20.34,3L15,5.1L9,3L3.36,4.9C3.15,4.97 3,5.15 3,5.38V20.5A0.5,0.5 0 0,0 3.5,21C3.55,21 3.61,21 3.66,20.97L9,18.9L15,21L20.64,19.1C20.85,19 21,18.85 21,18.62V3.5A0.5,0.5 0 0,0 20.5,3Z",
            [Tab.Items] = "M3,11H11V3H3M3,21H11V13H3M13,21H21V13H13M13,3V11H21V3",
            [Tab.Pins] = "M16,12V4H17V2H7V4H8V12L6,14V16H11.2V22H12.8V16H18V14L16,12Z",
            [Tab.Menu] = "M3,6H21V8H3V6M3,11H21V13H3V11M3,16H21V18H3V16Z",
        };

        readonly WindowContext mWindowContext;

        readonly DockPanel mRoot = new DockPanel();
        readonly Border mNav = new Border { Background = NavBackground };
        readonly Dictionary<Tab, Button> mTabButtons = new Dictionary<Tab, Button>();
        readonly List<Button> mActionButtons = new List<Button>();
        readonly Border mToast = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#E0303030")),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(16, 8),
            Margin = new Thickness(24),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
            IsVisible = false,
        };
        readonly DispatcherTimer mToastTimer = new DispatcherTimer { Interval = System.TimeSpan.FromSeconds(1.5) };
        readonly Dictionary<Tab, Control> mPages = new Dictionary<Tab, Control>();

        // Map tab
        readonly ChipStrip mMapChips = new ChipStrip();
        readonly MobileLayoutHost mMapHost = new MobileLayoutHost();
        readonly ZoomPanHost mMapZoom = new ZoomPanHost();
        readonly MobileLocationSheet mLocationSheet = new MobileLocationSheet();

        // Items tab
        readonly ChipStrip mItemChips = new ChipStrip();
        readonly ContentControl mItemsContent = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };

        // Pins tab
        readonly MobilePinsView mPinsView = new MobilePinsView();

        // Menu tab
        readonly StackPanel mMenuContent = new StackPanel { Spacing = 8, Margin = new Thickness(16) };

        MobileLayoutPlan mPlan = new MobileLayoutPlan();
        Tab mCurrentTab = Tab.Map;
        bool? mLandscape;
        bool mStarted;
        string mSelectedMap;
        string mSelectedItemsPage;

        public MobileShellView()
        {
            Background = Brushes.Black;

            Serilog.Log.Information("EmoTracker for Android {Version} starting; user directory {Path}",
                AndroidPlatform.DisplayVersion, Core.UserDirectory.Path);

            // Same order as MainWindow: the per-window context exists before
            // ApplicationModel initializes (which may auto-load the last pack).
            mWindowContext = new WindowContext("primary") { OwnerWindow = this };

            BuildChrome();

            Content = new Panel
            {
                Children = { mRoot, mToast, new MobileDialogHost() },
            };

            bool haveAutosave = MobileSession.InitializeModel();
            DataContext = ApplicationModel.Instance;

            ApplicationModel.Instance.RegisterWindow(mWindowContext);
            var primary = ApplicationModel.Instance.PrimaryState;
            if (primary != null)
                mWindowContext.AddState(primary);
            ApplicationModel.Instance.CurrentlyActiveWindowContext = mWindowContext;

            mWindowContext.PropertyChanged += OnWindowContextPropertyChanged;
            PackageLoader.OnPackageLoadComplete += OnAnyPackageLoadComplete;

            MobileSession.Resume(haveAutosave);
            mStarted = true;
            Rebuild();
        }

        #region Chrome

        void BuildChrome()
        {
            foreach (Tab tab in new[] { Tab.Map, Tab.Items, Tab.Pins, Tab.Menu })
            {
                var button = NavButton(TabIcons[tab], tab.ToString());
                var target = tab;
                button.Click += (_, _) => SelectTab(target);
                mTabButtons[tab] = button;
            }

            // Always available, whatever the tab: the app can still crash, so
            // saving is one tap away, and so is undoing a mistaken tap.
            var undo = NavButton(UndoIcon, "Undo");
            undo.Click += (_, _) => Undo();
            var save = NavButton(SaveIcon, "Save");
            save.Click += (_, _) => Save();
            mActionButtons.Add(undo);
            mActionButtons.Add(save);

            mToast.Child = new TextBlock { FontSize = 16 };
            mToastTimer.Tick += (_, _) =>
            {
                mToastTimer.Stop();
                mToast.IsVisible = false;
            };

            mMapZoom.Child = mMapHost;
            mMapZoom.MapTapped += OnMapTapped;
            mMapZoom.MapHeld += OnMapHeld;
            mPages[Tab.Map] = WithChips(mMapChips, new Panel { Children = { mMapZoom, mLocationSheet } });
            mPages[Tab.Items] = WithChips(mItemChips, mItemsContent);
            mPages[Tab.Pins] = mPinsView;
            mPages[Tab.Menu] = new ScrollViewer { Content = mMenuContent };

            mMapChips.Selected += title =>
            {
                mSelectedMap = title;
                mMapZoom.ResetZoom();
                mLocationSheet.Show(null);
                ShowMap();
            };
            mItemChips.Selected += title =>
            {
                mSelectedItemsPage = title;
                ShowItemsPage();
            };

            var pageArea = new Panel();
            foreach (var page in mPages.Values)
            {
                page.IsVisible = false;
                pageArea.Children.Add(page);
            }

            mRoot.Children.Add(mNav);
            mRoot.Children.Add(pageArea);
            ApplyNavPlacement(landscape: true);
        }

        static Control WithChips(ChipStrip chips, Control body)
        {
            var dock = new DockPanel();
            DockPanel.SetDock(chips, Dock.Top);
            dock.Children.Add(chips);
            dock.Children.Add(body);
            return dock;
        }

        static Button NavButton(string icon, string label)
        {
            return new Button
            {
                Background = Brushes.Transparent,
                Foreground = NormalForeground,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(2),
                Margin = new Thickness(3),
                Height = 56,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Content = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new PathIcon { Data = Geometry.Parse(icon), Width = 24, Height = 24 },
                        new TextBlock { Text = label, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center },
                    },
                },
            };
        }

        // Landscape: a rail on the left, tabs centred and Undo / Save at the
        // bottom. Portrait: one bottom row sharing the width (Map, Items,
        // Pins, Menu, Undo, Save) so six buttons fit a 360 dp phone.
        void ApplyNavPlacement(bool landscape)
        {
            DockPanel.SetDock(mNav, landscape ? Dock.Left : Dock.Bottom);

            var tabs = mTabButtons.Values.Where(b => b.IsVisible).ToList();
            foreach (var b in mTabButtons.Values.Concat(mActionButtons))
                (b.Parent as Panel)?.Children.Remove(b);

            if (landscape)
            {
                var tabStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                foreach (var b in tabs)
                {
                    b.Width = 64;
                    tabStack.Children.Add(b);
                }

                var actionStack = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
                actionStack.Children.Add(new Border { Height = 1, Margin = new Thickness(12, 4), Background = NormalForeground, Opacity = 0.3 });
                foreach (var b in mActionButtons)
                {
                    b.Width = 64;
                    actionStack.Children.Add(b);
                }

                var rail = new DockPanel();
                DockPanel.SetDock(actionStack, Dock.Bottom);
                rail.Children.Add(actionStack);
                rail.Children.Add(tabStack);
                mNav.Child = rail;
            }
            else
            {
                var row = new UniformGrid { Rows = 1 };
                foreach (var b in tabs.Concat(mActionButtons))
                {
                    b.Width = double.NaN;
                    row.Children.Add(b);
                }
                mNav.Child = row;
            }
        }

        void Save()
        {
            if (mWindowContext.ActiveState?.PackageInstance?.GamePackage == null)
            {
                ShowToast("No pack loaded");
                return;
            }
            ShowToast(MobileSession.Autosave() ? "Saved" : "Save failed");
        }

        void Undo()
        {
            // Same as Ctrl+Z in the desktop app.
            (ApplicationModel.Instance.PrimaryState?.Transactions as IUndoableTransactionProcessor)?.Undo();
            ShowToast("Undone");
        }

        void ShowToast(string text)
        {
            ((TextBlock)mToast.Child).Text = text;
            mToast.IsVisible = true;
            mToastTimer.Stop();
            mToastTimer.Start();
        }

        void SelectTab(Tab tab)
        {
            if (!mTabButtons[tab].IsVisible)
                tab = Tab.Items;

            mCurrentTab = tab;
            foreach (var kvp in mPages)
                kvp.Value.IsVisible = kvp.Key == tab;
            foreach (var kvp in mTabButtons)
            {
                bool selected = kvp.Key == tab;
                kvp.Value.Background = selected ? SelectedBackground : Brushes.Transparent;
                kvp.Value.Foreground = selected ? SelectedForeground : NormalForeground;
            }

            // Only the visible map keeps a control tree (each map builds a
            // control per location).
            mMapHost.Item = tab == Tab.Map ? CurrentMapPage()?.Content : null;
        }

        #endregion

        #region Events

        void OnWindowContextPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(WindowContext.ActiveState))
                Rebuild();
        }

        void OnAnyPackageLoadComplete(object sender, PackageLoader.PackageLoadEventArgs e)
        {
            if (e?.Target != null && ReferenceEquals(e.Target, mWindowContext.ActiveState))
            {
                Dispatcher.UIThread.Post(() =>
                {
                    // A different pack starts on its first map and item page.
                    mSelectedMap = null;
                    mSelectedItemsPage = null;
                    Rebuild();
                    // The process can die without OnPause (app update, adb
                    // install), so the autosave must already name this pack.
                    // Not during startup: the autosave is still to be read.
                    if (mStarted)
                        MobileSession.Autosave();
                });
            }
        }

        protected override void OnSizeChanged(SizeChangedEventArgs e)
        {
            base.OnSizeChanged(e);
            bool landscape = e.NewSize.Width >= e.NewSize.Height;
            if (mLandscape != landscape)
                Rebuild();
            mLocationSheet.SetLandscape(landscape, e.NewSize);
        }

        #endregion

        #region Pages

        void Rebuild()
        {
            bool landscape = Bounds.Width >= Bounds.Height;
            mLandscape = landscape;

            mPlan = MobileLayoutPlan.Build(mWindowContext.ActiveState?.Layouts, landscape);
            Serilog.Log.Debug("Mobile layout from {Key}: {Maps} maps, {Sections} item sections, {Extra} extra pages, {Pins} pin panels",
                mPlan.SourceLayoutKey, mPlan.Maps.Count, mPlan.ItemSections.Count, mPlan.ExtraPages.Count, mPlan.Pins.Count);

            mTabButtons[Tab.Map].IsVisible = mPlan.HasMaps;
            mTabButtons[Tab.Pins].IsVisible = mPlan.HasMaps || mPlan.Pins.Count > 0;
            ApplyNavPlacement(landscape);

            // Map tab
            mLocationSheet.SetLandscape(landscape, Bounds.Size);
            mLocationSheet.Show(null);
            mMapZoom.ResetZoom();
            if (mPlan.Maps.All(p => p.Title != mSelectedMap))
                mSelectedMap = mPlan.Maps.FirstOrDefault()?.Title;
            mMapChips.SetChoices(mPlan.Maps.Select(p => p.Title), mSelectedMap);

            // Items tab
            var itemPages = new List<string>();
            if (mPlan.ItemSections.Count > 0 || mPlan.ExtraPages.Count == 0)
                itemPages.Add("Items");
            itemPages.AddRange(mPlan.ExtraPages.Select(p => p.Title));
            if (!itemPages.Contains(mSelectedItemsPage))
                mSelectedItemsPage = itemPages[0];
            mItemChips.SetChoices(itemPages, mSelectedItemsPage);
            ShowItemsPage();

            // Pins tab
            mPinsView.Bind(mWindowContext.ActiveState);

            BuildMenu();

            // Stay on the current tab; packs without maps fall back to Items.
            var tab = mCurrentTab;
            if (!mTabButtons[tab].IsVisible)
                tab = Tab.Items;
            SelectTab(tab);
        }

        MobileLayoutPlan.Page CurrentMapPage()
        {
            return mPlan.Maps.FirstOrDefault(p => p.Title == mSelectedMap) ?? mPlan.Maps.FirstOrDefault();
        }

        void OnMapTapped(object source, Point at)
        {
            // A location opens its sheet; empty map closes it.
            mLocationSheet.Show(MapLocationOf(source)?.Location);
        }

        void OnMapHeld(object source)
        {
            // Same as a desktop right-click on a map location: clear it.
            var location = MapLocationOf(source)?.Location;
            if (location == null)
                return;
            using (location.OpenTransaction())
            {
                location.FullClearAllPossible();
                location.ModifiedByUser = true;
            }
        }

        static MapLocation MapLocationOf(object source)
        {
            return (source as StyledElement)?.DataContext as MapLocation;
        }

        /// <summary>Whether a tap on <paramref name="source"/> hits a map location.</summary>
        public static bool IsMapLocation(object source) => MapLocationOf(source) != null;

        void ShowMap()
        {
            if (mCurrentTab == Tab.Map)
                mMapHost.Item = CurrentMapPage()?.Content;
        }

        void ShowItemsPage()
        {
            var extra = mPlan.ExtraPages.FirstOrDefault(p => p.Title == mSelectedItemsPage);
            if (extra != null)
            {
                mItemsContent.Content = new ScaleToFit(new MobileLayoutHost(extra.Content))
                {
                    Mode = ScaleToFit.FitMode.FitWidth,
                    MinScale = 1,
                    MaxScale = 2,
                };
                return;
            }

            if (mPlan.ItemSections.Count == 0)
            {
                mItemsContent.Content = Message(mWindowContext.ActiveState?.PackageInstance == null
                    ? "No pack loaded. Open Menu to choose one."
                    : "This pack has no item layout.");
                return;
            }

            var stack = new StackPanel { Spacing = 4 };
            foreach (var section in mPlan.ItemSections)
                stack.Children.Add(new MobileLayoutHost(section.Content));

            mItemsContent.Content = new ScaleToFit(stack)
            {
                Mode = ScaleToFit.FitMode.FitBoth,
                AdaptiveOrientation = true,
                Margin = new Thickness(4),
            };
        }

        static Control Message(string text)
        {
            return new TextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(24),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.7,
            };
        }

        #endregion

        #region Menu

        // Interim menu: pack selection and version. Step 8 adds variants,
        // saves, undo/redo, notes and settings.
        void BuildMenu()
        {
            mMenuContent.Children.Clear();

            var pkg = mWindowContext.ActiveState?.PackageInstance?.GamePackage;
            mMenuContent.Children.Add(new TextBlock
            {
                Text = pkg?.DisplayName ?? "No pack loaded",
                FontSize = 20,
                TextWrapping = TextWrapping.Wrap,
            });

            mMenuContent.Children.Add(new TextBlock { Text = "Installed packs", FontSize = 16, Margin = new Thickness(0, 16, 0, 0), Opacity = 0.8 });

            var packs = PackageManager.Instance.InstalledPackages.OrderBy(p => p.DisplayName).ToList();
            if (packs.Count == 0)
            {
                mMenuContent.Children.Add(new TextBlock
                {
                    Text = "No packs installed. Copy pack .zip files to:\n" + PackageManager.PackInstallPath,
                    TextWrapping = TextWrapping.Wrap,
                });
            }

            foreach (var pack in packs)
            {
                var b = new Button
                {
                    Content = new TextBlock { Text = pack.DisplayName, TextWrapping = TextWrapping.Wrap },
                    MinHeight = 48,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    VerticalContentAlignment = VerticalAlignment.Center,
                };
                if (ReferenceEquals(pack, pkg))
                    b.Background = SelectedBackground;
                var target = pack;
                b.Click += (_, _) =>
                {
                    mCurrentTab = Tab.Map;
                    ApplicationModel.Instance.ActivatePackage(target);
                };
                mMenuContent.Children.Add(b);
            }

            mMenuContent.Children.Add(new TextBlock
            {
                Text = "EmoTracker for Android " + AndroidPlatform.DisplayVersion,
                Opacity = 0.6,
                Margin = new Thickness(0, 16, 0, 0),
            });
        }

        #endregion

        /// <summary>
        /// A horizontally scrolling row of choice chips (map names, item
        /// pages). Hidden when there is only one choice.
        /// </summary>
        sealed class ChipStrip : Border
        {
            readonly StackPanel mRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(6, 4) };
            readonly List<ToggleButton> mButtons = new List<ToggleButton>();

            public event System.Action<string> Selected;

            public ChipStrip()
            {
                Background = ChipBackground;

                // Fluent colours checked toggles with the system accent
                // (gold on some Samsung themes); keep the app's own colours.
                foreach (var key in new[] { "ToggleButtonBackgroundChecked", "ToggleButtonBackgroundCheckedPointerOver", "ToggleButtonBackgroundCheckedPressed" })
                    Resources[key] = SelectedBackground;
                foreach (var key in new[] { "ToggleButtonForegroundChecked", "ToggleButtonForegroundCheckedPointerOver", "ToggleButtonForegroundCheckedPressed" })
                    Resources[key] = SelectedForeground;

                Child = new ScrollViewer
                {
                    Content = mRow,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                };
            }

            public void SetChoices(IEnumerable<string> titles, string selected)
            {
                mRow.Children.Clear();
                mButtons.Clear();
                foreach (var title in titles)
                {
                    var chip = new ToggleButton
                    {
                        Content = title,
                        MinHeight = 40,
                        Padding = new Thickness(14, 4),
                        CornerRadius = new CornerRadius(20),
                        IsChecked = title == selected,
                        Tag = title,
                    };
                    chip.Click += (_, _) => Choose((string)chip.Tag);
                    mButtons.Add(chip);
                    mRow.Children.Add(chip);
                }
                IsVisible = mButtons.Count > 1;
            }

            void Choose(string title)
            {
                foreach (var b in mButtons)
                    b.IsChecked = (string)b.Tag == title;
                Selected?.Invoke(title);
            }
        }
    }
}
