# Scenario Editor: Bulk Setup — AI Work Guide

## Project identity

- Display name: Scenario Editor: Bulk Setup
- Repository: https://github.com/RimWorldLilly/Scenario-Editor-Bulk-Setup
- PackageId: `Lilly.ScenarioEditorBulkSetup`
- AssemblyName: `Lilly.ScenarioEditorBulkSetup`
- RootNamespace: `Lilly.ScenarioEditorBulkSetup`
- Harmony ID: `Lilly.ScenarioEditorBulkSetup`
- Game: RimWorld 1.7
- Build target: .NET 10
- Required mods: Harmony 3.0 and Lilly Framework
- Main branch: `main`

## Purpose

Provide a bulk-selection layer for common Scenario Parts without replacing RimWorld's Scenario model or changing existing part serialization. The entry point is the vanilla `Page_ScenarioEditor` Add Part menu.

The attached `ScenarioEditorUIOverhaul.dll` was inspected as a behavior reference. Its source code is not copied, and this project does not require its PackageId.

## Current implementation

- `Source/ScenarioEditorBulkSetupMod.cs`: Harmony initialization and favorite settings access.
- `Source/ScenarioEditorBulkSetupSettings.cs`: persistent Def favorites stored through ModSettings and shared icon tile helpers.
- `Source/Patches/Page_ScenarioEditorPatch.cs`: inserts the Bulk Setup entry while retaining vanilla Add Part entries.
- `Source/UI/ScenarioBulkSetupWindow.cs`: separate six-tab batch registration window.
- `Source/UI/ScenarioPartDefPickerWindow.cs`: reusable Framework-backed single-Def picker used from existing Scenario Part edit rows.
- `Source/Patches/ScenarioPartSelectionPatches.cs`: replaces the existing ThingCount, StartingAnimal, StartingResearch, Incident, CreateQuest, and DisableQuest selectors.
- `Source/ScenarioEditorBulkSetup.csproj`: .NET 10 project referencing RimWorld 1.7, Harmony 3.0, and the sibling Lilly Framework checkout.
- `Languages/`: English and Korean UI keys.
- `About/About.xml`: package metadata and required dependencies.

## Confirmed RimWorld 1.7 integration points

- `ScenPart_ThingCount.DoEditInterface` is patched to retain count, stuff, and quality controls while replacing the item/stuff FloatMenus.
- `ScenPart_StartingAnimal.DoEditInterface` is patched to retain count input and replace the animal FloatMenu; random animal remains available.
- `ScenPart_StartingResearch.DoEditInterface` uses the vanilla `NonRedundantResearchProjects()` candidate list.
- `ScenPart_IncidentBase.DoIncidentEditInterface` is patched so both create and disable incident parts use the picker without replacing create-incident interval/repeat fields.
- `ScenPart_CreateQuest.DoEditInterface` and `ScenPart_DisableQuest.DoEditInterface` are patched to use the picker.
- `Page_ScenarioEditor.EditingScenario` exposes the currently edited Scenario.
- The private `OpenAddScenPartMenu` method builds the vanilla Add Part menu.
- `ScenarioMaker.AddableParts(Scenario)` enumerates parts whose `maxUses` capacity is not exhausted.
- `ScenarioMaker.MakeScenPart(ScenPartDef)` constructs the concrete ScenPart and assigns its Def.
- `Scenario` stores parts in an internal `List<ScenPart>` field named `parts`; this project accesses that field through Harmony's `AccessTools`.
- `ScenPart_ThingCount` stores `thingDef`, `stuff`, `count`, and nullable `quality` fields.
- `ScenPart_StartingAnimal` stores `animalKind` and `count`; `PawnKindDef.RaceProps.Animal` identifies animals.
- `ScenPart_StartingResearch` stores a `ResearchProjectDef` in `project`.
- `ScenPart_IncidentBase` stores the selected incident in `incident`.
- `ScenPart_CreateQuest` and `ScenPart_DisableQuest` store the selected QuestScriptDef in `questDef`.
- Incident create is an internal concrete type and is resolved by its runtime type name rather than a compile-time reference.

Reference source: https://github.com/RimWorldLilly/RimWorldLib/tree/main/Assembly-CSharp

## Framework integration

Use `Lilly.Framework.UI.ModCategoryTreeDrawer` and `ModCategoryTreeState` for the common mod / category / item picker. Pass `itemGridMinCellWidth` to render a responsive icon tile grid through the new overload. Framework preserves the original `Draw(...)` method signature for binary compatibility with older consumers. The host owns its item/category lists, selected Def keys, transient per-tab state, favorites, and Scenario Part mutations. Favorites use `ScenarioEditorBulkSetupSettings` and are not written into Scenario save data.

Use `Lilly.Framework.Core.DefIdentity.GetKey` for stable PackageId|DefName selection keys and `DefSelectionUtility.GetModGroupKey` / `GetModGroupLabel` for source-mod grouping. Keep source `List` instances stable while drawing; call `InvalidateDataCache()` after mutating a reused list.

API details: https://github.com/RimWorldLilly/Lilly-Framework/blob/main/Skills/category-tree-picker/SKILL.md

## Behavioral boundaries

- Register only entries currently visible under the active search, favorite-only, mod, category, and selection-status filters. Hidden selected entries remain selected.
- Favorite stars are independent from selection. Toggling a star must not select or register the Def.
- Render Def choices as icon tiles. The tile itself changes selection; do not add a separate checkbox to the grid.
- Apply the global stack count only to currently visible selected ThingDefs with `stackLimit > 1`; clamp each value to that Def's stack limit.
- Per-entry counts remain independently editable.
- Respect `ScenPartDef.maxUses` and `CanCoexistWith`; do not remove or overwrite pre-existing Scenario Parts.
- Do not treat ThingCategoryDef, ResearchTabDef, IncidentCategoryDef, or quest-giver tags as interchangeable taxonomies.
- Map Loot uses only ThingDefs whose `scatterableOnMapGen` flag is enabled.
- Do not add a hard dependency on Scenario Editor UI Overhaul.

## Validation status

- Source/API investigation: completed for the integration members listed above.
- Release build: successful via GitHub Actions run https://github.com/RimWorldLilly/Scenario-Editor-Bulk-Setup/actions/runs/52736396202 (0 warnings, 0 errors; DLL committed to Assemblies).
- Scenario Part edit-row patches in the current commit: build and in-game validation pending.
- RimWorld launch and menu integration: not yet verified.
- Six-tab UI interaction and save/load: not yet verified.
- Cross-mod compatibility: not yet verified.

Update this guide when real implementation or test results change.
