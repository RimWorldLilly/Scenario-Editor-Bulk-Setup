# Scenario Editor: Bulk Setup — Development Plan

## Plan management

| Item | Value |
|---|---|
| Status | [~] Existing Scenario Part picker integration added; new Release build and in-game validation pending |
| Updated | 2026-12-30 |
| Repository | https://github.com/RimWorldLilly/Scenario-Editor-Bulk-Setup |
| Main branch | main |
| PackageId | Lilly.ScenarioEditorBulkSetup |
| Game | RimWorld 1.7 |
| Build | .NET SDK 10 |

Status: `[ ]` not started, `[~]` in progress, `[?]` investigation/decision needed, `[x]` implementation and required validation complete, `[!]` blocked.

## 1. Purpose and scope

Replace repetitive one-item-at-a-time Scenario Part selection with a reusable mod / category / item picker. The entry point remains in the vanilla Scenario Editor Add Part menu. Existing Scenario Part serialization is retained.

Included tabs: Starting Items, Map Loot, Starting Animals, Starting Research, Incidents, and Quests. Starting Items and Map Loot additionally provide per-entry counts and a global count field for visible selected stackable entries.

Out of scope for this first implementation: rewriting Scenario serialization, changing how Scenario Parts execute, importing or patching Scenario Editor UI Overhaul, and creating a new taxonomy that alters game ThingCategoryDef data.

## 2. Requirements

| ID | Requirement | Acceptance criteria | State |
|---|---|---|---|
| REQ-01 | Add Bulk Setup to the Scenario Editor Add Part menu. | Vanilla Add Part choices remain available and Bulk Setup receives the current edited Scenario. | [~] |
| REQ-02 | Provide six bulk selection tabs. | Each tab uses Framework mod / category / item navigation and keeps selections while filtering. | [~] |
| REQ-03 | Starting Items and Map Loot have per-entry counts. | Stackable ThingDefs show an editable count bounded by stackLimit. | [~] |
| REQ-04 | Provide global stack count. | Applies only to visible selected stackable entries and clamps each value to its own stackLimit. | [~] |
| REQ-05 | Register selected Scenario Parts in a batch. | Uses vanilla ScenarioMaker construction and writes the native serialized fields. | [~] |
| REQ-06 | Preserve scenario compatibility rules. | Enforces maxUses and CanCoexistWith; leaves existing parts unchanged. | [~] |
| REQ-07 | Provide map placement and create/disable modes. | Map Loot supports Anywhere/Near Start; Incidents and Quests support Create/Disable. | [~] |

## 3. UI design

- Top navigation uses six stable tabs.
- Search and selection-status filter use Framework's fixed-width search/filter group.
- Main area is Framework's three-column Mod / Category / Item picker.
- Item rows show a checkbox before the name. Quantity inputs appear only where applicable.
- Footer shows selection scope and registration action. Starting Items and Map Loot additionally show global stack count and Apply to visible selected.
- Search, mode, category, and status filters alter visibility only. They do not clear selection.

## 4. Technical design

| Component | Responsibility |
|---|---|
| Page_ScenarioEditorPatch | Extend vanilla Add Part menu while retaining its existing options. |
| ScenarioBulkSetupWindow | Selection UI and batch registration orchestration. |
| Framework ModCategoryTreeDrawer | Mode/category/item navigation, search, filter, selection counts, and visible-list actions. |
| Scenario Part factory adapter | Resolve ScenPartDef by concrete class, create via ScenarioMaker.MakeScenPart, and populate verified fields. |
| Scenario parts access | Access Scenario's internal `parts` list with AccessTools; no custom serialization. |

Confirmed source members were inspected in RimWorldLib's RimWorld 1.7 Assembly-CSharp mirror. The actual local game DLL must still be validated by Release compilation.

## 5. Compatibility and safety

- Direct required dependencies: Harmony 3.0 and Lilly Framework.
- Scenario Editor UI Overhaul is not a dependency.
- Avoid hardcoded local paths; Build.bat and CI use relative/project properties.
- Respect `ScenPartDef.maxUses` and bidirectional CanCoexistWith checks.
- Do not alter pre-existing Scenario Parts.
- Keep batch registration scoped to the current visible selected list.
- Do not add custom data to Scenario saves.

## 6. Work items

| ID | Work | State |
|---|---|---|
| TASK-01 | Create project metadata, plan, guides, license, icon, and build pipeline. | [~] |
| TASK-02 | Add vanilla Add Part menu integration. | [~] |
| TASK-03 | Replace existing Scenario Part FloatMenu selectors with Framework-backed pickers. | [~] |
| TASK-04 | Implement quantity and visible-scope global stack count. | [~] |
| TASK-05 | Implement Scenario Part creation and compatibility checks. | [~] |
| TASK-06 | Release CI build and inspect generated DLL. | [x] |
| TASK-07 | Test in RimWorld 1.7 including filters, maxUses, coexistence, and save/load. | [ ] |

## 7. Test plan

| ID | Test | Expected result | Status |
|---|---|---|---|
| TEST-00 | GitHub Actions Release compilation. | DLL produced with 0 compiler warnings and 0 errors. | [x] | https://github.com/RimWorldLilly/Scenario-Editor-Bulk-Setup/actions/runs/52736396202
| TEST-01 | Click the existing starting-item, map-loot, animal, research, incident, and quest selectors. | Each opens the custom searchable picker instead of a vanilla FloatMenu. | [ ] |\n| TEST-02 | Open Add Part menu. | Bulk Setup appears and all vanilla Add Part options remain. | [ ] |
| TEST-03 | Switch all six tabs. | Correct source Def types and categories are shown. | [ ] |
| TEST-04 | Search, switch mod/category, change status filter. | Selection state is retained. | [ ] |
| TEST-05 | Apply global stack count with hidden selections. | Only visible selected stackable entries change; hidden entries remain unchanged. | [ ] |
| TEST-06 | Register Starting Items and Map Loot. | Native ThingCount fields and placement class are correct. | [ ] |
| TEST-07 | Register Starting Animals, Research, Incidents, and Quests. | Native target Def fields are populated. | [ ] |
| TEST-08 | Exceed maxUses or select incompatible entries. | Invalid additions are skipped without changing existing parts. | [ ] |
| TEST-09 | Save and reload a scenario. | The game restores the registered native Scenario Parts. | [ ] |
| TEST-10 | Large lists and small window sizes. | No overlapping controls, missing footer, or excessive frame cost. | [ ] |

## 8. Open items and risks

| ID | Item | How to resolve | State |
|---|---|---|---|
| OPEN-01 | Confirm exact UI dimensions and row behavior in-game. | Test on standard and small resolutions. | [?] |
| OPEN-02 | Confirm class-to-ScenPartDef mappings across DLC/mod combinations. | Inspect loaded ScenPartDefs in the target game. | [?] |
| OPEN-03 | Confirm reflection field names against the local RimWorld 1.7 Assembly-CSharp.dll. | Release build and in-game registration test. | [?] |

## 9. Decision history

| Date | Decision | Reason |
|---|---|---|
| 2026-12-30 | Use the Framework 3-column picker and retain native Scenario Parts. | Avoid another independent selection UI and preserve scenario save compatibility. |
| 2026-12-30 | Global stack count only updates visible selected stackable entries. | Avoid hidden filtered items changing unexpectedly. |

## 10. Current status

**Implementation:** initial implementation added in this commit; exact compilation and game testing still pending.

**Build:** successful. GitHub Actions Release build generated and committed `Assemblies/Lilly.ScenarioEditorBulkSetup.dll` with 0 warnings and 0 errors.

**Game execution:** not yet tested.
