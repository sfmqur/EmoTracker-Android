# How packs appear in the Android app

The Android app shows packs unchanged, but not as one desktop window. It splits
the pack's tracker layout across four tabs: **Map | Items | Pins | Menu**. The
code is `EmoTracker.Android/Mobile/MobileLayoutPlan.cs`.

## Which layout is used

The first one the pack defines, in this order:

| Screen shape | Layouts tried |
|--------------|---------------|
| Wider than tall (both AYN Thor screens, landscape phones) | `tracker_mobile`, `tracker_horizontal`, `tracker_default` |
| Taller than wide (portrait phones) | `tracker_mobile`, `tracker_vertical`, `tracker_default` |

`tracker_mobile` is optional and Android-only. It uses the normal layout schema,
so pack authors can arrange it for the phone without affecting the desktop app.

## How it is split

The layout tree is walked, following `layout` references:

- **Map tab:** every `map` element is one page, chosen from a row of chips.
  A page is titled by the pack tab or group that holds it. Nested tabs are
  flattened, so a "Dungeons" tab holding one tab per dungeon gives one chip per
  dungeon. A `map` showing several maps (ALTTPR's Light and Dark World) stays
  one page.
- **Pins tab:** not taken from the layout. It lists every pinned location of
  the tracker (a card per location, with Unpin and Clear), so it works even
  for packs whose layout has no `recentpins` panel.
- **Items tab:** every other part of the layout:
  - Groups and panels outside the map and pins areas (Items, Counters,
    Options, ...) share one page, scaled to fill the screen. They go side by
    side or stacked, whichever fits larger. A `dock` holding only groups is
    split into those groups, so they can be rearranged. Other panels, such as
    an `array` of item grids, keep the pack's arrangement.
  - Each pack tab without a map (Settings, ...) gets its own page, chosen
    with chips. It is scaled to the screen width and scrolls vertically.
- Packs without any `map` (items-only variants) hide the Map and Pins tabs.

## Map interaction

The map tab replaces the desktop mouse actions with touch ones:

| Desktop | Android |
|---------|---------|
| Click a location (details popup) | Tap it: details panel (bottom sheet in portrait, side panel in landscape) |
| Double-click a location (pin) | Tap it, then **Pin** |
| Right-click a location (clear all) | Tap it, then **Clear all** |
| Mouse wheel / window size | Pinch to zoom, drag to pan, double-tap empty map to zoom in or out |

Everywhere else, **press and hold is the right click**: on an item it
regresses or clears it (the Items tab), on a chest in a location's details it
restores the chest (a tap clears it), and on a map location it clears the
location. The device buzzes when a hold registers. **Undo** (same as Ctrl+Z)
and **Save** (writes the autosave immediately) are always on the toolbar.

## Menu tab

The Menu tab follows the desktop gear menu as a stack of pages (the Android
Back button goes up one page):

- **First page:** Installed Packages (a pack with variants opens its variant
  list), Variants of the current pack, Notes, Package Manager, Reset Tracker.
- **File:** Save a copy, Open from device, and the saved copies in the app's
  `saves` folder (tap to load, trash to delete).
- **Tracking:** the desktop's per-tracker logic and pin toggles.
- **Assistance:** pack documentation (known once the Package Manager has
  downloaded the repository list).
- **Advanced:** Clear Overrides, Lua 5.3 version checks.

Reset Tracker, Clear Overrides, loading a save and deleting always ask first.
The package list is not downloaded at startup; opening the Package Manager
starts the download.

Android saves (autosave and saved copies) also store the tracker's notes,
under an `android_tracker_extensions` key that the desktop app ignores.
Desktop single-pack saves do not include tracker notes.

## Tips for pack authors

- Keep item grids in named layouts (`shared_item_grid` is the common name) and
  reference them, rather than repeating them.
- Put settings and options in their own tab or group, so they get their own
  page instead of shrinking the item grid.
- A tab strip or row wider than about 750 px (desktop units) makes its page
  scroll sideways on a landscape phone.

## Tested packs (AYN Thor, landscape)

ALTTPR (EmoSaru), Minish Cap (Cube and CandyCrystal), OoT (Hamsda, and the
JrJatHome items-only pack), Twilight Princess (Phantom), Wind Waker (Darkened5ky).
