using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using EmoTracker.Data.Packages;
using EmoTracker.UI;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using Avalonia.VisualTree;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// The desktop Package Manager window as a page: search, the All /
    /// Installed / Updates filters, and the repository packs grouped by game,
    /// each with its status and Install / Update / Uninstall button. Uses the
    /// same ApplicationModel views, filters and commands as the desktop
    /// window. Android skips the repository download at startup (see
    /// <see cref="PackageManager.Initialize"/>), so the first visit starts it.
    /// </summary>
    public class MobilePackageManagerView : DockPanel
    {
        static readonly IBrush CardBackground = new SolidColorBrush(Color.Parse("#FF262626"));
        static bool sDownloadStarted;

        readonly StackPanel mList = new StackPanel { Spacing = 8, Margin = new Thickness(12), MaxWidth = 760 };
        readonly List<ToggleButton> mFilters = new List<ToggleButton>();
        readonly DispatcherTimer mSearchDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        readonly DispatcherTimer mRebuildDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        readonly DispatcherTimer mLoadingPoll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        readonly TextBox mSearch;

        public MobilePackageManagerView()
        {
            // Retried on a later visit if the repository list failed.
            if (!sDownloadStarted || PackageManager.Instance.CommunityRepositoryListError)
            {
                sDownloadStarted = true;
                PackageManager.Instance.DownloadRepositories();
            }

            var model = ApplicationModel.Instance;

            // Same chip colours as the shell's map / page chips (Fluent would
            // use the system accent).
            foreach (var key in new[] { "ToggleButtonBackgroundChecked", "ToggleButtonBackgroundCheckedPointerOver", "ToggleButtonBackgroundCheckedPressed" })
                Resources[key] = new SolidColorBrush(Color.Parse("#FF2F4F7F"));
            foreach (var key in new[] { "ToggleButtonForegroundChecked", "ToggleButtonForegroundCheckedPointerOver", "ToggleButtonForegroundCheckedPressed" })
                Resources[key] = new SolidColorBrush(Color.Parse("#FFB8D4FF"));

            mSearch = new TextBox
            {
                Text = model.PackFilterText,
                Watermark = "Search packages",
                MinHeight = 44,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            mSearch.TextChanged += (_, _) =>
            {
                mSearchDelay.Stop();
                mSearchDelay.Start();
            };
            mSearchDelay.Tick += (_, _) =>
            {
                mSearchDelay.Stop();
                model.PackFilterText = mSearch.Text;
            };

            var filterRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            foreach (var (label, filter) in new[]
            {
                ("All", ApplicationModel.AvailablePackageViewFilterType.All),
                ("Installed", ApplicationModel.AvailablePackageViewFilterType.Installed),
                ("Updates", ApplicationModel.AvailablePackageViewFilterType.InstalledAndHasUpdate),
            })
            {
                var chip = new ToggleButton
                {
                    Content = label,
                    Tag = filter,
                    MinHeight = 40,
                    Padding = new Thickness(14, 4),
                    CornerRadius = new CornerRadius(20),
                    VerticalContentAlignment = VerticalAlignment.Center,
                };
                chip.Click += (_, _) => model.AvailablePackageViewFilter = (ApplicationModel.AvailablePackageViewFilterType)chip.Tag;
                mFilters.Add(chip);
                filterRow.Children.Add(chip);
            }
            UpdateFilterChips();

            var top = new StackPanel
            {
                Spacing = 8,
                Margin = new Thickness(12, 8, 12, 0),
                MaxWidth = 760,
                Children = { mSearch, filterRow },
            };
            SetDock(top, Dock.Top);
            Children.Add(top);
            Children.Add(new ScrollViewer
            {
                Content = mList,
                ClipToBounds = true,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            });

            // Repository downloads add packs in bursts; rebuild once they settle.
            mRebuildDelay.Tick += (_, _) =>
            {
                mRebuildDelay.Stop();
                RebuildList();
            };
            // Repository download progress raises no events; poll while waiting.
            mLoadingPoll.Tick += (_, _) => RebuildList();
            RebuildList();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            RebuildList();
            ApplicationModel.Instance.PropertyChanged += OnModelChanged;
            ((INotifyCollectionChanged)PackageManager.Instance.AvailablePackages).CollectionChanged += OnPackagesChanged;
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            ApplicationModel.Instance.PropertyChanged -= OnModelChanged;
            ((INotifyCollectionChanged)PackageManager.Instance.AvailablePackages).CollectionChanged -= OnPackagesChanged;
            mSearchDelay.Stop();
            mRebuildDelay.Stop();
            mLoadingPoll.Stop();
        }

        void OnModelChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ApplicationModel.AvailablePackagesGroupedView))
                ScheduleRebuild();
            else if (e.PropertyName == nameof(ApplicationModel.AvailablePackageViewFilter))
                Dispatcher.UIThread.Post(UpdateFilterChips);
        }

        void OnPackagesChanged(object sender, NotifyCollectionChangedEventArgs e) => ScheduleRebuild();

        // Download callbacks can arrive off the UI thread.
        void ScheduleRebuild()
        {
            Dispatcher.UIThread.Post(() =>
            {
                mRebuildDelay.Stop();
                mRebuildDelay.Start();
            });
        }

        void UpdateFilterChips()
        {
            var current = ApplicationModel.Instance.AvailablePackageViewFilter;
            foreach (var chip in mFilters)
                chip.IsChecked = Equals(chip.Tag, current);
        }

        void RebuildList()
        {
            mList.Children.Clear();

            var manager = PackageManager.Instance;
            var groups = ApplicationModel.Instance.AvailablePackagesGroupedView.ToList();
            bool loading = !manager.AvailablePackages.Any();
            if (loading && this.GetVisualRoot() != null)
                mLoadingPoll.Start();
            else
                mLoadingPoll.Stop();

            if (groups.Count == 0)
            {
                mList.Children.Add(MobileMenuView.Message(loading ? LoadingText(manager) : "No packages match."));
                return;
            }

            foreach (var group in groups)
            {
                mList.Children.Add(MobileMenuView.SectionHeader(group.Name));
                foreach (var entry in group.Items)
                    mList.Children.Add(Card(entry));
            }
        }

        static string LoadingText(PackageManager manager)
        {
            if (manager.CommunityRepositoryListError)
                return "Couldn't download the package list. Check the internet connection, then open the Package Manager again.";

            var repos = manager.Repositories.ToList();
            if (repos.Count == 0)
                return "Loading the package list…\nThis needs an internet connection.";

            int failed = repos.Count(r => r.DownloadStatus == DownloadStatus.Error);
            int done = repos.Count(r => r.DownloadStatus == DownloadStatus.Complete) + failed;
            if (failed == repos.Count)
                return "Couldn't download any package repository. Check the internet connection, then open the Package Manager again.";
            return $"Loading package repositories… {done} of {repos.Count}" + (failed > 0 ? $" ({failed} failed)" : "");
        }

        static Control Card(PackageRepositoryEntry entry)
        {
            var name = new TextBlock { Text = entry.Name, FontSize = 16, TextWrapping = TextWrapping.Wrap };
            var details = new TextBlock { FontSize = 13, Opacity = 0.65, TextWrapping = TextWrapping.Wrap };
            details.Text = string.Join("  ·  ", new[]
            {
                entry.Author,
                entry.Version?.ToString(),
                entry.Variants.Count > 0 ? $"{entry.Variants.Count} variants" : null,
            }.Where(s => !string.IsNullOrWhiteSpace(s)));

            var status = new TextBlock
            {
                FontSize = 13,
                [!TextBlock.TextProperty] = new Binding(nameof(PackageRepositoryEntry.Status)) { Converter = PackageManagerWindow.PackageStatusToTextConverter },
                [!TextBlock.ForegroundProperty] = new Binding(nameof(PackageRepositoryEntry.Status)) { Converter = PackageManagerWindow.PackageStatusToColorConverter },
            };

            var progress = new ProgressBar
            {
                Height = 4,
                MinWidth = 0,
                Maximum = 100,
                [!ProgressBar.ValueProperty] = new Binding(nameof(PackageRepositoryEntry.DownloadProgress)),
                [!ProgressBar.IsVisibleProperty] = new Binding(nameof(PackageRepositoryEntry.DownloadStatus))
                {
                    Converter = new Avalonia.Data.Converters.FuncValueConverter<DownloadStatus, bool>(s => s == DownloadStatus.InProgress),
                },
            };

            var action = new Button
            {
                MinHeight = 44,
                MinWidth = 104,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                CommandParameter = entry,
                [!Button.ContentProperty] = new Binding(nameof(PackageRepositoryEntry.Status)) { Converter = PackageManagerWindow.PackageStatusToButtonTextConverter },
                [!Button.CommandProperty] = new Binding(nameof(PackageRepositoryEntry.Status)) { Converter = PackageManagerWindow.PackageStatusToCommandConverter },
                [!Button.IsVisibleProperty] = new Binding(nameof(PackageRepositoryEntry.Status)) { Converter = PackageManagerWindow.PackageStatusToButtonVisibleConverter },
                [!Button.IsEnabledProperty] = new Binding(nameof(PackageManager.DownloadNotInProgress)) { Source = PackageManager.Instance },
            };

            var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { name, details, status, progress } };
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            grid.Children.Add(text);
            Grid.SetColumn(action, 1);
            action.Margin = new Thickness(12, 0, 0, 0);
            grid.Children.Add(action);

            return new Border
            {
                DataContext = entry,
                Background = CardBackground,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 10),
                Child = grid,
            };
        }
    }
}
