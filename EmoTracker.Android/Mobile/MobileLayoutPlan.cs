using EmoTracker.Data.Layout;
using System.Collections.Generic;
using System.Linq;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Splits a pack's desktop tracker layout into the pieces the mobile shell
    /// shows on its own tabs, without changing the pack:
    ///
    ///   Map   - every <c>map</c> element, one page each. Pages are titled by
    ///           the pack tab that holds them, so nested map tabs (a "Dungeons"
    ///           tab holding one tab per dungeon) are flattened into one list.
    ///   Items - every other group / panel that isn't a map or pins panel
    ///           (Items, Counters, Options, ...), stacked on one page, plus one
    ///           extra page per non-map pack tab (Settings, ...).
    ///   Pins  - the pack's <c>recentpins</c> elements.
    ///
    /// The source layout is <c>tracker_mobile</c> when the pack defines one,
    /// otherwise the layout the desktop app would pick for the screen shape
    /// (<c>tracker_horizontal</c> / <c>tracker_vertical</c>, falling back to
    /// <c>tracker_default</c>), so packs with a wide and a tall item grid get
    /// the one that suits the screen.
    /// </summary>
    public sealed class MobileLayoutPlan
    {
        public sealed class Page
        {
            public string Title { get; }
            public LayoutItem Content { get; }

            public Page(string title, LayoutItem content)
            {
                Title = title;
                Content = content;
            }
        }

        public const string MobileLayoutKey = "tracker_mobile";

        public string SourceLayoutKey { get; private set; }
        public List<Page> Maps { get; } = new List<Page>();
        public List<Page> ItemSections { get; } = new List<Page>();
        public List<Page> ExtraPages { get; } = new List<Page>();
        public List<LayoutItem> Pins { get; } = new List<LayoutItem>();

        public bool HasMaps => Maps.Count > 0;

        public static MobileLayoutPlan Build(LayoutManager layouts, bool landscape)
        {
            var plan = new MobileLayoutPlan();
            if (layouts == null)
                return plan;

            string[] keys = landscape
                ? new[] { MobileLayoutKey, "tracker_horizontal", "tracker_default" }
                : new[] { MobileLayoutKey, "tracker_vertical", "tracker_default" };

            foreach (var key in keys)
            {
                var layout = layouts.FindLayout(key);
                if (layout?.Root == null)
                    continue;

                plan.SourceLayoutKey = key;
                plan.Classify(layout.Root, null, new HashSet<LayoutItem>());
                break;
            }

            return plan;
        }

        void Classify(LayoutItem node, string title, HashSet<LayoutItem> visited)
        {
            if (node == null || !visited.Add(node))
                return;

            switch (node)
            {
                case RecentPinnedLocations pins:
                    Pins.Add(pins);
                    return;

                case MapPanel map:
                    Maps.Add(new Page(UniqueMapTitle(title, map), map));
                    return;
            }

            if (!Contains<MapPanel>(node) && !Contains<RecentPinnedLocations>(node))
            {
                // A dock of groups (Items | Counters | Presets) becomes one
                // section per group, so the Items page can arrange them for
                // the screen. Other panels (arrays of item grids, ...) are
                // the pack's own arrangement and stay whole.
                if (node is DockPanel dock && dock.Children.Count() > 1 && dock.Children.All(IsGroup))
                {
                    foreach (var child in dock.Children)
                        ItemSections.Add(new Page(title, child));
                    return;
                }

                ItemSections.Add(new Page(title, node));
                return;
            }

            switch (node)
            {
                case LayoutReference reference:
                    Classify(reference.Layout?.Root, title, visited);
                    break;

                case TabPanel tabs:
                    foreach (var tab in tabs.Tabs)
                    {
                        if (tab?.Content == null)
                            continue;
                        if (Contains<MapPanel>(tab.Content) || Contains<RecentPinnedLocations>(tab.Content))
                            Classify(tab.Content, tab.Title, visited);
                        else
                            ExtraPages.Add(new Page(tab.Title, tab.Content));
                    }
                    break;

                case GroupBox group:
                    foreach (var child in group.EnumerateChildren())
                        Classify(child, string.IsNullOrWhiteSpace(group.Header) ? title : group.Header, visited);
                    break;

                default:
                    foreach (var child in node.EnumerateChildren())
                        Classify(child, title, visited);
                    break;
            }
        }

        // A map's page title: the pack tab or group it sits in, else the names
        // of the maps it shows. Two maps under one tab get the map names.
        string UniqueMapTitle(string title, MapPanel map)
        {
            if (!string.IsNullOrWhiteSpace(title) && Maps.All(p => p.Title != title))
                return title;

            var names = string.Join(" + ", map.Maps.Select(m => m.DisplayName).Where(n => !string.IsNullOrWhiteSpace(n)));
            if (string.IsNullOrWhiteSpace(names))
                names = "Map";

            string candidate = names;
            for (int i = 2; Maps.Any(p => p.Title == candidate); ++i)
                candidate = names + " " + i;
            return candidate;
        }

        static bool IsGroup(LayoutItem node)
        {
            return node is GroupBox
                || node is LayoutReference reference && reference.Layout?.Root is GroupBox;
        }

        static bool Contains<T>(LayoutItem node) where T : LayoutItem
        {
            return Contains<T>(node, new HashSet<LayoutItem>());
        }

        static bool Contains<T>(LayoutItem node, HashSet<LayoutItem> visited) where T : LayoutItem
        {
            if (node == null || !visited.Add(node))
                return false;
            if (node is T)
                return true;
            if (node is LayoutReference reference)
                return Contains<T>(reference.Layout?.Root, visited);
            return node.EnumerateChildren().Any(child => Contains<T>(child, visited));
        }
    }
}
