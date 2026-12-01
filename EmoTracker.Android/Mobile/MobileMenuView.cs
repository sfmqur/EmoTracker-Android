using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using EmoTracker.Data;
using EmoTracker.Data.Packages;
using EmoTracker.Data.Sessions;
using EmoTracker.Droid;
using EmoTracker.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// The Menu tab: the desktop settings menu (gear in the status bar) as a
    /// stack of full-screen pages. The first page holds what is used most
    /// during a run (installed packs, variants, notes, package manager,
    /// reset); the desktop's Application / Tracking / Assistance / Advanced
    /// submenus follow, minus entries that have no meaning on Android (see
    /// removed_features.txt).
    /// </summary>
    public class MobileMenuView : DockPanel
    {
        public static readonly FontFamily IconFont = new FontFamily("avares://EmoTracker/Resources/Fonts#Font Awesome 5 Free Solid");
        static readonly IBrush HeaderBackground = new SolidColorBrush(Color.Parse("#FF1A1A1A"));
        static readonly IBrush RowBackground = new SolidColorBrush(Color.Parse("#FF262626"));
        static readonly IBrush ActiveBrush = new SolidColorBrush(Color.Parse("#FF35E0B5"));

        // Font Awesome 5 Free Solid glyphs.
        const string IconBoxes = "";
        const string IconExchange = "";
        const string IconNote = "";
        const string IconDownload = "";
        const string IconReset = "";
        const string IconFile = "";
        const string IconTracking = "";
        const string IconHelp = "";
        const string IconWrench = "";
        const string IconBack = "";
        const string IconChevron = "";

        sealed class Page
        {
            public string Title;
            public Func<Control> Build;
            // Where the page was scrolled to when a subpage opened over it.
            public Vector Offset;
        }

        readonly Func<TrackerState> mState;
        readonly Action<string> mToast;
        readonly Stack<Page> mPages = new Stack<Page>();
        readonly Button mBack;
        readonly Border mHeader;
        readonly TextBlock mTitle = new TextBlock { FontSize = 18, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly ContentControl mBody = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };

        /// <summary>
        /// Raised before the menu opens a pack, variant or save, so the shell
        /// can show the tracker once it has loaded.
        /// </summary>
        public event Action OpeningTracker;

        public MobileMenuView(Func<TrackerState> state, Action<string> toast)
        {
            mState = state;
            mToast = toast;

            mBack = new Button
            {
                Content = Glyph(IconBack, 18),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Width = 48,
                Height = 48,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            mBack.Click += (_, _) => Back();

            mHeader = new Border
            {
                Background = HeaderBackground,
                Padding = new Thickness(4, 2, 16, 2),
                MinHeight = 52,
                Child = new DockPanel { Children = { mBack, mTitle } },
            };
            DockPanel.SetDock(mBack, Dock.Left);
            DockPanel.SetDock(mHeader, Dock.Top);
            Children.Add(mHeader);
            Children.Add(mBody);

            mPages.Push(new Page { Title = "Menu", Build = BuildRoot });
        }

        /// <summary>Goes up one page. Returns false on the first page.</summary>
        public bool Back()
        {
            if (mPages.Count <= 1)
                return false;
            mPages.Pop();
            Refresh();
            // Pages are rebuilt on the way back (counts and states may have
            // changed); put the list back where it was.
            var offset = mPages.Peek().Offset;
            if (mBody.Content is ScrollViewer scroll && offset != default)
                Avalonia.Threading.Dispatcher.UIThread.Post(() => scroll.Offset = offset, Avalonia.Threading.DispatcherPriority.Loaded);
            return true;
        }

        /// <summary>Returns to the first page.</summary>
        public void Reset()
        {
            while (mPages.Count > 1)
                mPages.Pop();
            Refresh();
        }

        /// <summary>Rebuilds the current page (after a pack change).</summary>
        public void Refresh()
        {
            var page = mPages.Peek();
            // The first page shows the pack name instead of a title bar.
            // Show the bar before setting its text: text set while it was
            // hidden sometimes did not render.
            mHeader.IsVisible = mPages.Count > 1;
            mTitle.Text = page.Title;
            mTitle.InvalidateMeasure();
            mBody.Content = page.Build();
        }

        void Push(string title, Func<Control> build)
        {
            mPages.Peek().Offset = (mBody.Content as ScrollViewer)?.Offset ?? default;
            mPages.Push(new Page { Title = title, Build = build });
            Refresh();
        }

        void Open(Action load)
        {
            OpeningTracker?.Invoke();
            Reset();
            load();
        }

        #region Pages

        Control BuildRoot()
        {
            var state = mState();
            var pi = state?.PackageInstance;
            var pkg = pi?.GamePackage;
            var variants = pkg?.AvailableVariants?.ToList() ?? new List<IGamePackageVariant>();

            var current = new StackPanel
            {
                Margin = new Thickness(4, 0, 4, 8),
                Children =
                {
                    new TextBlock { Text = pkg?.DisplayName ?? "No pack loaded", FontSize = 22, TextWrapping = TextWrapping.Wrap },
                },
            };
            if (pi?.ActiveVariant != null && variants.Count > 1)
                current.Children.Add(new TextBlock { Text = pi.ActiveVariant.DisplayName, Opacity = 0.7, TextWrapping = TextWrapping.Wrap });

            var manager = PackageManager.Instance;
            return List(
                current,
                Row(IconBoxes, "Installed Packages", $"{manager.InstalledPackages.Count()} installed", () => Push("Installed Packages", BuildInstalled)),
                Row(IconExchange, "Variants",
                    variants.Count > 1 ? pi?.ActiveVariant?.DisplayName : "This pack has no variants",
                    () => Push("Variants", BuildVariants), enabled: variants.Count > 1),
                Row(IconNote, "Notes", NotesSummary(state), () => Push("Notes", () => new MobileNotesView(state)), enabled: pkg != null),
                Row(IconDownload, "Package Manager",
                    manager.UpdatesAvailable ? "Updates available" : "Install, update and remove packs",
                    () => Push("Package Manager", () => new MobilePackageManagerView())),
                Row(IconReset, "Reset Tracker", "Return this pack to its default state", ConfirmReset, enabled: pkg != null, chevron: false),
                Divider(),
                Row(IconFile, "File", "Save copies and open saves", () => Push("File", BuildFile)),
                Row(IconTracking, "Tracking", "Logic and location options", () => Push("Tracking", BuildTracking), enabled: state != null),
                Row(IconHelp, "Assistance", "Pack documentation", () => Push("Assistance", BuildAssistance)),
                Row(IconWrench, "Advanced", "Overrides and Lua", () => Push("Advanced", BuildAdvanced)),
                new TextBlock
                {
                    Text = "EmoTracker for Android " + AndroidPlatform.DisplayVersion,
                    Opacity = 0.5,
                    Margin = new Thickness(4, 16, 4, 0),
                });
        }

        static string NotesSummary(TrackerState state)
        {
            int count = NotesSite(state)?.Notes.Count() ?? 0;
            return count switch
            {
                0 => "No notes",
                1 => "1 note",
                _ => $"{count} notes",
            };
        }

        internal static Data.Notes.NoteTakingSite NotesSite(TrackerState state)
        {
            MobileSession.EnsureTrackerExtensions(state);
            return state == null ? null
                : Extensions.ExtensionManager.Instance.GetTrackerExtension<Extensions.NoteTaking.NoteTakingExtension>(state)?.Site;
        }

        // Same grouping and order as the desktop "Installed Packages" menu.
        Control BuildInstalled()
        {
            var active = mState()?.PackageInstance?.GamePackage;
            var rows = new List<Control>();
            foreach (var group in ApplicationModel.Instance.InstalledPackagesGroupedView)
            {
                rows.Add(SectionHeader(group.Name));
                foreach (var package in group.Items)
                {
                    var target = package;
                    int variantCount = package.AvailableVariants?.Count() ?? 0;
                    // A pack with variants opens its variant list (the
                    // desktop submenu); otherwise the tap opens the pack.
                    rows.Add(Row(null, package.DisplayName, package.Author,
                        variantCount > 1
                            ? () => Push(package.DisplayName, () => BuildVariantList(target))
                            : () => Open(() => ApplicationModel.Instance.ActivatePackage(target)),
                        chevron: variantCount > 1,
                        active: ReferenceEquals(package, active)));
                }
            }

            if (rows.Count == 0)
                rows.Add(Message("No packs installed. Use the Package Manager to install one, or copy pack .zip files to:\n" + PackageManager.PackInstallPath));
            return List(rows.ToArray());
        }

        Control BuildVariants()
        {
            var pkg = mState()?.PackageInstance?.GamePackage;
            return pkg != null ? BuildVariantList(pkg) : List(Message("No pack loaded."));
        }

        Control BuildVariantList(IGamePackage package)
        {
            var pi = mState()?.PackageInstance;
            bool isCurrentPack = ReferenceEquals(pi?.GamePackage, package);
            var rows = new List<Control>();
            foreach (var variant in package.AvailableVariants ?? Enumerable.Empty<IGamePackageVariant>())
            {
                var target = variant;
                rows.Add(Row(null, variant.DisplayName, null,
                    () => Open(() => ApplicationModel.Instance.ActivatePackage(target.Package, target)),
                    chevron: false,
                    active: isCurrentPack && ReferenceEquals(pi.ActiveVariant, variant)));
            }
            if (isCurrentPack)
                rows.Insert(0, Message("Switching variant starts a new tracker for that variant. Save first if you want to keep your progress.", small: true));
            return List(rows.ToArray());
        }

        async void ConfirmReset()
        {
            // Always ask: a mistaken tap would otherwise wipe the run (and
            // the autosave right after it).
            bool reset = await DialogService.Instance.ShowYesNoAsync("Reset Tracker",
                "Reset the tracker to its default state? All progress in this tracker will be lost.", defaultYes: false);
            if (!reset)
                return;
            OpeningTracker?.Invoke();
            Reset();
            ApplicationModel.Instance.Reload();
        }

        Control BuildFile()
        {
            var rows = new List<Control>
            {
                Row(null, "Save a copy", "Keep the current progress as a separate save", SaveCopy, chevron: false,
                    enabled: mState()?.PackageInstance != null),
                Row(null, "Open from device…", "Load a save file, e.g. one copied from the desktop app",
                    () => { OpeningTracker?.Invoke(); ApplicationModel.Instance.OpenCommand.Execute(null); }, chevron: false),
                SectionHeader("Saved copies"),
            };

            var saves = SavedCopies();
            if (saves.Count == 0)
                rows.Add(Message("No saved copies yet.", small: true));
            foreach (var file in saves)
            {
                var path = file.FullName;
                var delete = IconButton("", async () =>
                {
                    if (await DialogService.Instance.ShowYesNoAsync("Delete save", $"Delete {file.Name}?", defaultYes: false))
                    {
                        try { File.Delete(path); }
                        catch (Exception ex) { Serilog.Log.Warning(ex, "Failed to delete {Path}", path); }
                        Refresh();
                    }
                });
                rows.Add(Row(null, Path.GetFileNameWithoutExtension(file.Name), file.LastWriteTime.ToString("g"),
                    () => LoadSave(path), chevron: false, trailing: delete));
            }
            return List(rows.ToArray());
        }

        static List<FileInfo> SavedCopies()
        {
            try
            {
                var dir = new DirectoryInfo(MobileSession.SavesPath);
                if (!dir.Exists)
                    return new List<FileInfo>();
                return dir.GetFiles("*.json")
                    .Where(f => !string.Equals(f.FullName, MobileSession.AutosavePath, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ToList();
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "Failed to list saves");
                return new List<FileInfo>();
            }
        }

        void SaveCopy()
        {
            Directory.CreateDirectory(MobileSession.SavesPath);
            string name = SaveName(mState()?.PackageInstance?.GamePackage?.DisplayName);
            string path = Path.Combine(MobileSession.SavesPath, $"{name}_{DateTime.Now:yyMMdd_HHmmss}.json");
            mToast(MobileSession.WriteSave(path) ? "Saved a copy" : "Save failed");
            Refresh();
        }

        // The pack name, so saves from several packs can be told apart.
        // Characters a file name can't hold become underscores.
        static string SaveName(string packName)
        {
            if (string.IsNullOrWhiteSpace(packName))
                return "save";
            var invalid = Path.GetInvalidFileNameChars().Concat(new[] { ':', '*', '?', '"', '<', '>', '|', '\\', '/' }).ToHashSet();
            var chars = packName.Trim().Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray();
            return new string(chars);
        }

        async void LoadSave(string path)
        {
            if (!await DialogService.Instance.ShowYesNoAsync("Load save",
                    $"Load {Path.GetFileNameWithoutExtension(path)}? Progress in the current tracker will be replaced.", defaultYes: false))
                return;

            OpeningTracker?.Invoke();
            Reset();
            if (!MobileSession.LoadSave(path))
            {
                await DialogService.Instance.ShowOKAsync("Failed to load save",
                    "The save could not be loaded. Its pack or variant may no longer be installed.");
            }
        }

        // The desktop Tracking submenu, minus "Prompt When Refreshing/Closing"
        // (the mobile reset always asks) and Reload (Reset Tracker above).
        Control BuildTracking()
        {
            var settings = mState()?.Settings;
            if (settings == null)
                return List(Message("No pack loaded."));

            return List(
                Toggle("Always Allow Chest Manipulation", "Clear chests even when they are out of logic", settings, nameof(settings.AlwaysAllowClearing)),
                Toggle("Ignore All Logic", "Show every location as accessible", settings, nameof(settings.IgnoreAllLogic)),
                Toggle("Show All Locations", "Include cleared and hidden locations on maps", settings, nameof(settings.DisplayAllLocations)),
                Divider(),
                Toggle("Pin Locations on Item Capture", "Pin a location when an item is captured there", settings, nameof(settings.PinLocationsOnItemCapture)),
                Toggle("Unpin Locations when Cleared", "Remove a pin once its location is cleared", settings, nameof(settings.AutoUnpinLocationsOnClear)));
        }

        Control BuildAssistance()
        {
            var command = ApplicationModel.Instance.OpenPackageDocumentationCommand;
            bool canOpen = command.CanExecute(null);
            return List(
                Row(null, "Package Documentation",
                    canOpen ? "Opens in the browser"
                        : "Not available. Open the Package Manager once so the pack's documentation link is known.",
                    () => command.Execute(null), chevron: false, enabled: canOpen));
        }

        Control BuildAdvanced()
        {
            var pkg = mState()?.PackageInstance?.GamePackage;
            return List(
                Row(null, "Clear Overrides", "Remove your overrides for this pack and reset the tracker", ConfirmClearOverrides,
                    chevron: false, enabled: pkg != null),
                SectionHeader("Lua Environment"),
                Toggle("Support Lua 5.3 Version Checks", null, ApplicationSettings.Instance, nameof(ApplicationSettings.SupportLua53VersionChecks)));
        }

        async void ConfirmClearOverrides()
        {
            var pkg = ApplicationModel.Instance.ActiveGamePackage;
            if (pkg == null)
                return;
            if (!await DialogService.Instance.ShowYesNoAsync("Clear Overrides",
                    "Clear your overrides for this pack? The tracker is reset and all progress in it will be lost.", defaultYes: false))
                return;
            OpeningTracker?.Invoke();
            Reset();
            pkg.ResetUserOverrides();
            ApplicationModel.Instance.Reload();
        }

        #endregion

        #region Building blocks

        /// <summary>A scrolling column of rows, capped in width on wide screens.</summary>
        internal static Control List(params Control[] rows)
        {
            var stack = new StackPanel { Spacing = 6, Margin = new Thickness(12), MaxWidth = 760 };
            foreach (var row in rows)
                stack.Children.Add(row);
            return new ScrollViewer
            {
                Content = stack,
                ClipToBounds = true,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            };
        }

        internal static TextBlock Glyph(string glyph, double size = 18)
        {
            return new TextBlock
            {
                Text = glyph,
                FontFamily = IconFont,
                FontSize = size,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        internal static Button Row(string icon, string label, string detail, Action onClick,
            bool enabled = true, bool chevron = true, bool active = false, Control trailing = null)
        {
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto") };

            if (icon != null)
            {
                var glyph = Glyph(icon, 20);
                glyph.Width = 32;
                glyph.Margin = new Thickness(0, 0, 12, 0);
                grid.Children.Add(glyph);
            }

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = label, FontSize = 16, TextWrapping = TextWrapping.Wrap });
            if (!string.IsNullOrEmpty(detail))
                text.Children.Add(new TextBlock { Text = detail, FontSize = 13, Opacity = 0.65, TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);

            if (active)
            {
                var badge = new Border
                {
                    BorderBrush = ActiveBrush,
                    BorderThickness = new Thickness(1.5),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 2),
                    Margin = new Thickness(8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = "Active", FontSize = 12, Foreground = ActiveBrush },
                };
                Grid.SetColumn(badge, 2);
                grid.Children.Add(badge);
            }

            Control end = trailing ?? (chevron ? Glyph(IconChevron, 14) : null);
            if (end != null)
            {
                end.Margin = new Thickness(8, 0, 0, 0);
                Grid.SetColumn(end, 3);
                grid.Children.Add(end);
            }

            var button = new Button
            {
                Content = grid,
                Background = RowBackground,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 10),
                MinHeight = 56,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
                IsEnabled = enabled,
            };
            button.Click += (_, _) => onClick?.Invoke();
            return button;
        }

        internal static Button IconButton(string glyph, Action onClick)
        {
            var button = new Button
            {
                Content = Glyph(glyph, 16),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Width = 44,
                Height = 44,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            button.Click += (_, e) =>
            {
                // Keep the click from also activating the row underneath.
                e.Handled = true;
                onClick();
            };
            return button;
        }

        static Control Toggle(string label, string detail, object source, string property)
        {
            var toggle = new ToggleSwitch
            {
                OnContent = null,
                OffContent = null,
                VerticalAlignment = VerticalAlignment.Center,
                [!ToggleSwitch.IsCheckedProperty] = new Binding(property) { Source = source, Mode = BindingMode.TwoWay },
            };

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = label, FontSize = 16, TextWrapping = TextWrapping.Wrap });
            if (!string.IsNullOrEmpty(detail))
                text.Children.Add(new TextBlock { Text = detail, FontSize = 13, Opacity = 0.65, TextWrapping = TextWrapping.Wrap });

            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            grid.Children.Add(text);
            Grid.SetColumn(toggle, 1);
            grid.Children.Add(toggle);

            // The whole row flips the switch, not only the small thumb.
            var row = new Button
            {
                Content = grid,
                Background = RowBackground,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 6, 6, 6),
                MinHeight = 56,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            row.Click += (_, _) => toggle.IsChecked = !(toggle.IsChecked ?? false);
            return row;
        }

        internal static Control SectionHeader(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 14,
                FontWeight = FontWeight.SemiBold,
                Opacity = 0.75,
                Margin = new Thickness(4, 12, 4, 0),
                TextWrapping = TextWrapping.Wrap,
            };
        }

        static Control Divider()
        {
            return new Border { Height = 1, Background = Brushes.Gray, Opacity = 0.3, Margin = new Thickness(4, 6) };
        }

        internal static Control Message(string text, bool small = false)
        {
            return new TextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                FontSize = small ? 13 : 15,
                Opacity = 0.7,
                Margin = new Thickness(4, 8),
            };
        }

        #endregion
    }
}
