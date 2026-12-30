# Scenario Editor: Bulk Setup

A RimWorld 1.7 mod for browsing and bulk-registering starting items, map loot, starting animals, starting research, incidents, and quests by source mod and category.

## How to use

1. Open the Scenario Editor and choose **Add Part**.
2. Open **Bulk setup** at the top of the menu.
3. Select one of the six tabs: Starting Items, Map Loot, Starting Animals, Starting Research, Incidents, or Quests.
4. Select a source mod in the left column and a category in the middle column. Entries in the right column are displayed as icon tiles.
5. Entries are shown as an icon tile grid. Click a tile to select it and use its star to add or remove a favorite.
6. Search, the All / Selected / Unselected filter, and Favorites only can narrow the list. Changing navigation filters does not clear selections.
7. Starting Items and Map Loot provide per-entry counts. Enter a global stack count in the footer and choose **Apply to visible selected** to update only selected, stackable entries currently visible through the active search, favorites, mod, and category filters. Each value is clamped to that ThingDef's stackLimit.
8. Choose **Register selected** to add only selected entries currently visible in the item list. Selections hidden by search, favorite, or navigation filters remain selected and are not registered yet.

## Entry behavior

- **Starting Items** creates `ScenPart_StartingThing_Defined`. Stuff-made items receive the game's default stuff and quality remains at its default.
- **Map Loot** filters for items with `scatterableOnMapGen` and supports placement anywhere or near the player start.
- **Starting Animals** selects animal `PawnKindDef` entries and stores a count.
- **Starting Research** groups `ResearchProjectDef` entries by their research tab.
- **Incidents** groups `IncidentDef` entries by `IncidentCategoryDef` and supports create or disable parts.
- **Quests** groups `QuestScriptDef` entries by quest-giver tags and supports create or disable parts.

The mod checks `ScenPartDef.maxUses` and part compatibility before adding entries. Rejected entries are skipped; existing scenario parts are not edited or removed.

## Existing Scenario Part selectors

Clicking the existing item, stuff, animal, research, incident, or quest buttons inside a Scenario Part now opens a searchable mod / category icon tile grid instead of the vanilla FloatMenu. Tiles have persistent favorite stars and a Favorites only filter. Starting item and map loot rows retain their count, stuff, and quality controls. Random animal selection remains available. Research, incident, and quest navigation uses each Def's own game taxonomy.

## Dependencies

- RimWorld 1.7
- [Lilly Framework](https://github.com/RimWorldLilly/Lilly-Framework)
- Harmony 3.0

Scenario Editor UI Overhaul was supplied as a behavior reference only and is not a required dependency. This mod adds its entry point to the vanilla Scenario Editor Add Part menu.

## Status

The shared selection UI and Scenario Part registration path are implemented. In-game layout, broad DLC/mod compatibility, and save/load behavior still require separate verification.

## License

GNU General Public License v3.0 only (GPL-3.0-only). See LICENSE for the full terms.
