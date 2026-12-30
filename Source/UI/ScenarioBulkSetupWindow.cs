using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Lilly.Framework.Core;
using Lilly.Framework.UI;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.ScenarioEditorBulkSetup
{
    internal enum ScenarioBulkTab
    {
        StartingItems,
        MapLoot,
        StartingAnimals,
        StartingResearch,
        Incidents,
        Quests
    }

    internal enum MapLootPlacement
    {
        Anywhere,
        NearPlayerStart
    }

    internal enum IncidentRegistrationMode
    {
        Create,
        Disable
    }

    internal enum QuestRegistrationMode
    {
        Create,
        Disable
    }

    internal sealed class ScenarioBulkTabData
    {
        public List<ModCategoryTreeItem<Def>> Items = new List<ModCategoryTreeItem<Def>>();
        public List<ModCategoryTreeNode> Categories = new List<ModCategoryTreeNode>();
        public Dictionary<string, ModCategoryTreeItem<Def>> ItemLookup =
            new Dictionary<string, ModCategoryTreeItem<Def>>(StringComparer.Ordinal);
        public Dictionary<string, ModCategoryTreeNode> CategoryLookup =
            new Dictionary<string, ModCategoryTreeNode>(StringComparer.Ordinal);
        public List<ModCategoryTreeItem<Def>> FavoriteItems = new List<ModCategoryTreeItem<Def>>();
        public int FavoriteRevision = -1;

        public List<ModCategoryTreeItem<Def>> GetFavoriteItems()
        {
            int revision = ScenarioEditorBulkSetupMod.Instance?.Settings?.FavoriteRevision ?? 0;
            if (FavoriteRevision != revision)
            {
                FavoriteItems = Items.Where(item => ScenarioEditorBulkSetupMod.IsFavorite(item.Value)).ToList();
                FavoriteRevision = revision;
            }
            return FavoriteItems;
        }

        public void BuildLookups()
        {
            ItemLookup = Items
                .GroupBy(item => item.Key, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            CategoryLookup = Categories
                .GroupBy(node => node.Key, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        }
    }

    internal sealed class ScenarioBulkSetupWindow : Window
    {
        private const float TabHeight = 30f;
        private const float SearchHeight = 24f;
        private const float FooterHeight = 54f;

        private static readonly FieldInfo ScenarioPartsField =
            AccessTools.Field(typeof(Scenario), "parts");
        private static readonly FieldInfo ThingDefField =
            AccessTools.Field(typeof(ScenPart_ThingCount), "thingDef");
        private static readonly FieldInfo StuffField =
            AccessTools.Field(typeof(ScenPart_ThingCount), "stuff");
        private static readonly FieldInfo ThingCountField =
            AccessTools.Field(typeof(ScenPart_ThingCount), "count");
        private static readonly FieldInfo QualityField =
            AccessTools.Field(typeof(ScenPart_ThingCount), "quality");
        private static readonly FieldInfo AnimalKindField =
            AccessTools.Field(typeof(ScenPart_StartingAnimal), "animalKind");
        private static readonly FieldInfo AnimalCountField =
            AccessTools.Field(typeof(ScenPart_StartingAnimal), "count");
        private static readonly FieldInfo ResearchProjectField =
            AccessTools.Field(typeof(ScenPart_StartingResearch), "project");
        private static readonly FieldInfo IncidentField =
            AccessTools.Field(typeof(ScenPart_IncidentBase), "incident");
        private static readonly FieldInfo CreateQuestField =
            AccessTools.Field(typeof(ScenPart_CreateQuest), "questDef");
        private static readonly FieldInfo DisableQuestField =
            AccessTools.Field(typeof(ScenPart_DisableQuest), "questDef");

        private static readonly Type CreateIncidentPartType =
            typeof(ScenPart_IncidentBase).Assembly.GetType("RimWorld.ScenPart_CreateIncident");

        private readonly Scenario scenario;
        private readonly Dictionary<ScenarioBulkTab, ScenarioBulkTabData> tabData =
            new Dictionary<ScenarioBulkTab, ScenarioBulkTabData>();
        private readonly Dictionary<ScenarioBulkTab, ModCategoryTreeState> pickerStates =
            new Dictionary<ScenarioBulkTab, ModCategoryTreeState>();
        private readonly Dictionary<ScenarioBulkTab, HashSet<string>> selectedKeys =
            new Dictionary<ScenarioBulkTab, HashSet<string>>();
        private readonly Dictionary<string, int> itemCounts =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> itemCountBuffers =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private ScenarioBulkTab activeTab = ScenarioBulkTab.StartingItems;
        private MapLootPlacement mapLootPlacement = MapLootPlacement.NearPlayerStart;
        private IncidentRegistrationMode incidentMode = IncidentRegistrationMode.Create;
        private QuestRegistrationMode questMode = QuestRegistrationMode.Create;
        private int bulkStackCount = 10;
        private string bulkStackCountBuffer = "10";
        private bool favoritesOnly;

        public ScenarioBulkSetupWindow(Scenario scenario)
        {
            this.scenario = scenario;
            optionalTitle = "SEBS_Title".Translate().ToString();
            doCloseX = true;
            closeOnClickedOutside = false;
            absorbInputAroundWindow = true;
            resizeable = true;
            draggable = true;

            foreach (ScenarioBulkTab tab in Enum.GetValues(typeof(ScenarioBulkTab)))
            {
                pickerStates[tab] = new ModCategoryTreeState();
                selectedKeys[tab] = new HashSet<string>(StringComparer.Ordinal);
            }
        }

        public override Vector2 InitialSize => new Vector2(1180f, 760f);

        public override void DoWindowContents(Rect inRect)
        {
            if (scenario == null)
            {
                Widgets.Label(inRect, "SEBS_NoScenario".Translate());
                return;
            }

            DrawTabs(new Rect(inRect.x, inRect.y, inRect.width, TabHeight));

            float controlsY = inRect.y + TabHeight + 7f;
            ModCategoryTreeState state = pickerStates[activeTab];
            ModCategoryTreeDrawer.DrawSearchAndFilter(
                new Rect(inRect.x, controlsY, ModCategoryTreeDrawer.SearchAndFilterPreferredWidth, SearchHeight),
                state);
            Rect favoriteFilterRect = new Rect(
                inRect.x + ModCategoryTreeDrawer.SearchAndFilterPreferredWidth + 12f,
                controlsY, 150f, SearchHeight);
            DrawFavoriteFilterButton(favoriteFilterRect, state);
            DrawTabOptions(new Rect(
                favoriteFilterRect.xMax + 8f, controlsY,
                Mathf.Max(0f, inRect.xMax - favoriteFilterRect.xMax - 8f), SearchHeight));

            float contentY = controlsY + SearchHeight + 7f;
            float footerY = inRect.yMax - FooterHeight;
            Rect contentRect = new Rect(
                inRect.x,
                contentY,
                inRect.width,
                Mathf.Max(80f, footerY - contentY - 5f));

            ScenarioBulkTabData data = GetTabData(activeTab);
            HashSet<string> selection = selectedKeys[activeTab];

            ModCategoryTreeDrawer.Draw(
                contentRect,
                favoritesOnly ? data.GetFavoriteItems() : data.Items,
                data.Categories,
                selection,
                state,
                isItemSelected: item => selection.Contains(item.Key),
                setItemSelected: (item, value) =>
                {
                    if (value) selection.Add(item.Key);
                    else selection.Remove(item.Key);
                },
                drawItem: DrawItemRow,
                itemRowHeight: 144f,
                drawItemHeader: DrawItemHeader,
                showModColumn: true,
                showBulkActions: true,
                showMissingItems: false,
                itemGridMinCellWidth: 116f);

            DrawFooter(new Rect(inRect.x, footerY, inRect.width, FooterHeight));
        }

        private void DrawFavoriteFilterButton(Rect rect, ModCategoryTreeState state)
        {
            string label = favoritesOnly
                ? "SEBS_ShowAllItems".Translate().ToString()
                : "SEBS_FavoritesOnly".Translate().ToString();
            if (Widgets.ButtonText(rect, label, true, true, true, null))
            {
                favoritesOnly = !favoritesOnly;
                state.ResetNavigation();
            }
            TooltipHandler.TipRegion(rect, label);
        }

        private void DrawTabs(Rect rect)
        {}
            ScenarioBulkTab[] tabs = (ScenarioBulkTab[])Enum.GetValues(typeof(ScenarioBulkTab));
            float tabWidth = rect.width / tabs.Length;

            for (int i = 0; i < tabs.Length; i++)
            {
                ScenarioBulkTab tab = tabs[i];
                Rect tabRect = new Rect(rect.x + i * tabWidth, rect.y, tabWidth - 3f, rect.height);
                bool active = activeTab == tab;

                Widgets.DrawMenuSection(tabRect);
                if (active)
                    Widgets.DrawHighlightSelected(tabRect);
                else if (Mouse.IsOver(tabRect))
                    Widgets.DrawHighlight(tabRect);

                Rect labelRect = tabRect.ContractedBy(4f);
                Widgets.Label(labelRect, GetTabLabel(tab));
                TooltipHandler.TipRegion(tabRect, GetTabLabel(tab));

                if (Widgets.ButtonInvisible(tabRect) && !active)
                    activeTab = tab;
            }
        }

        private void DrawTabOptions(Rect rect)
        {
            switch (activeTab)
            {
                case ScenarioBulkTab.MapLoot:
                    DrawModeOption(
                        new Rect(rect.x, rect.y, 132f, rect.height),
                        "SEBS_MapNearStart".Translate(),
                        mapLootPlacement == MapLootPlacement.NearPlayerStart,
                        () => mapLootPlacement = MapLootPlacement.NearPlayerStart);
                    DrawModeOption(
                        new Rect(rect.x + 137f, rect.y, 105f, rect.height),
                        "SEBS_MapAnywhere".Translate(),
                        mapLootPlacement == MapLootPlacement.Anywhere,
                        () => mapLootPlacement = MapLootPlacement.Anywhere);
                    break;

                case ScenarioBulkTab.Incidents:
                    DrawModeOption(
                        new Rect(rect.x, rect.y, 105f, rect.height),
                        "SEBS_Create".Translate(),
                        incidentMode == IncidentRegistrationMode.Create,
                        () => incidentMode = IncidentRegistrationMode.Create);
                    DrawModeOption(
                        new Rect(rect.x + 110f, rect.y, 105f, rect.height),
                        "SEBS_Disable".Translate(),
                        incidentMode == IncidentRegistrationMode.Disable,
                        () => incidentMode = IncidentRegistrationMode.Disable);
                    break;

                case ScenarioBulkTab.Quests:
                    DrawModeOption(
                        new Rect(rect.x, rect.y, 105f, rect.height),
                        "SEBS_Create".Translate(),
                        questMode == QuestRegistrationMode.Create,
                        () => questMode = QuestRegistrationMode.Create);
                    DrawModeOption(
                        new Rect(rect.x + 110f, rect.y, 105f, rect.height),
                        "SEBS_Disable".Translate(),
                        questMode == QuestRegistrationMode.Disable,
                        () => questMode = QuestRegistrationMode.Disable);
                    break;
            }
        }

        private static void DrawModeOption(Rect rect, string label, bool active, Action onClick)
        {
            Widgets.DrawMenuSection(rect);
            if (active)
                Widgets.DrawHighlightSelected(rect);
            else if (Mouse.IsOver(rect))
                Widgets.DrawHighlight(rect);

            Widgets.Label(rect.ContractedBy(3f), label);
            if (Widgets.ButtonInvisible(rect) && !active)
                onClick?.Invoke();
        }

        private static string GetTabLabel(ScenarioBulkTab tab)
        {
            switch (tab)
            {
                case ScenarioBulkTab.StartingItems: return "SEBS_TabStartingItems".Translate();
                case ScenarioBulkTab.MapLoot: return "SEBS_TabMapLoot".Translate();
                case ScenarioBulkTab.StartingAnimals: return "SEBS_TabStartingAnimals".Translate();
                case ScenarioBulkTab.StartingResearch: return "SEBS_TabStartingResearch".Translate();
                case ScenarioBulkTab.Incidents: return "SEBS_TabIncidents".Translate();
                case ScenarioBulkTab.Quests: return "SEBS_TabQuests".Translate();
                default: return tab.ToString();
            }
        }

        private void DrawItemHeader(Rect rect)
        {
            Widgets.Label(new Rect(rect.x + 4f, rect.y, rect.width - 8f, rect.height),
                "SEBS_ItemHeader".Translate());
        }

        private void DrawItemRow(
            Rect rect,
            ModCategoryTreeItem<Def> item,
            bool isSelected,
            Action<bool> setSelected)
        {
            if (isSelected) Widgets.DrawHighlightSelected(rect);
            else Widgets.DrawMenuSection(rect);

            ScenarioDefTileUtility.DrawFavoriteButton(
                new Rect(rect.xMax - 22f, rect.y + 2f, 20f, 20f), item.Value);

            float iconSize = Mathf.Min(58f, rect.width - 12f);
            Rect iconRect = new Rect(rect.x + (rect.width - iconSize) * 0.5f,
                rect.y + 18f, iconSize, iconSize);
            ScenarioDefTileUtility.DrawIcon(iconRect, item.Value);

            bool hasCount = TryGetCountTarget(item.Value, out int maximum);
            float labelBottom = hasCount ? rect.yMax - 28f : rect.yMax - 3f;
            Rect labelRect = new Rect(rect.x + 4f, rect.y + 78f,
                Mathf.Max(0f, rect.width - 8f),
                Mathf.Max(0f, labelBottom - rect.y - 80f));
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWordWrap = Text.WordWrap;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.WordWrap = true;
            Widgets.Label(labelRect, item.Label);
            Text.WordWrap = oldWordWrap;
            Text.Anchor = oldAnchor;
            Text.Font = oldFont;

            if (hasCount)
            {
                string countKey = GetCountKey(activeTab, item.Key);
                int value = GetItemCount(activeTab, item.Key);
                string buffer = GetItemCountBuffer(countKey, value);
                Rect countRect = new Rect(rect.x + 3f, rect.yMax - 25f,
                    Mathf.Max(0f, rect.width - 6f), 22f);
                Widgets.TextFieldNumeric<int>(countRect, ref value, ref buffer, 1f, Mathf.Max(1f, maximum));
                itemCounts[countKey] = Mathf.Clamp(value, 1, maximum);
                itemCountBuffers[countKey] = buffer;
            }

            float clickBottom = hasCount ? rect.yMax - 27f : rect.yMax;
            Rect clickRect = new Rect(rect.x + 1f, rect.y + 22f,
                Mathf.Max(0f, rect.width - 24f),
                Mathf.Max(0f, clickBottom - rect.y - 22f));
            if (Widgets.ButtonInvisible(clickRect))
                setSelected(!isSelected);

            TooltipHandler.TipRegion(rect, item.Label + "\n" + item.Key + "\n" + item.ModLabel);
        }

        private void DrawFooter(Rect rect)
        {
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, rect.width, 1f), new Color(0.45f, 0.45f, 0.45f, 0.8f));

            HashSet<string> selected = selectedKeys[activeTab];
            int visibleSelected = CountVisibleSelected(activeTab);
            Widgets.Label(
                new Rect(rect.x + 4f, rect.y + 9f, 190f, 28f),
                "SEBS_SelectionSummary".Translate(visibleSelected, selected.Count));

            float right = rect.xMax;
            const float buttonHeight = 28f;

            if (activeTab == ScenarioBulkTab.StartingItems || activeTab == ScenarioBulkTab.MapLoot)
            {
                Widgets.Label(
                    new Rect(rect.x + 205f, rect.y + 9f, 112f, 28f),
                    "SEBS_BulkStackCount".Translate());
                Rect numberRect = new Rect(rect.x + 319f, rect.y + 9f, 62f, 28f);
                Widgets.TextFieldNumeric<int>(
                    numberRect,
                    ref bulkStackCount,
                    ref bulkStackCountBuffer,
                    1f,
                    1000000000f);
                bulkStackCount = Mathf.Max(1, bulkStackCount);

                bool oldEnabled = GUI.enabled;
                GUI.enabled = visibleSelected > 0;
                Rect applyRect = new Rect(rect.x + 386f, rect.y + 9f, 184f, buttonHeight);
                if (Widgets.ButtonText(applyRect, "SEBS_ApplyBulkStackCount".Translate()))
                    ApplyBulkStackCountToVisibleSelected();
                GUI.enabled = oldEnabled;
            }

            const float registerWidth = 156f;
            const float closeWidth = 92f;
            Rect closeRect = new Rect(right - closeWidth, rect.y + 9f, closeWidth, buttonHeight);
            Rect registerRect = new Rect(closeRect.x - registerWidth - 6f, rect.y + 9f, registerWidth, buttonHeight);

            bool previousEnabled = GUI.enabled;
            GUI.enabled = visibleSelected > 0;
            if (Widgets.ButtonText(registerRect, "SEBS_RegisterSelected".Translate()))
                RegisterVisibleSelected();
            GUI.enabled = previousEnabled;

            if (Widgets.ButtonText(closeRect, "SEBS_Close".Translate()))
                Close();
        }

        private void ApplyBulkStackCountToVisibleSelected()
        {
            int changed = 0;
            foreach (ModCategoryTreeItem<Def> item in GetVisibleItems(activeTab))
            {
                if (!selectedKeys[activeTab].Contains(item.Key))
                    continue;
                if (!(item.Value is ThingDef thingDef) || thingDef.stackLimit <= 1)
                    continue;

                int clamped = Mathf.Clamp(bulkStackCount, 1, thingDef.stackLimit);
                string key = GetCountKey(activeTab, item.Key);
                itemCounts[key] = clamped;
                itemCountBuffers[key] = clamped.ToString();
                changed++;
            }

            if (changed > 0)
                Messages.Message("SEBS_BulkCountApplied".Translate(changed), MessageTypeDefOf.PositiveEvent, false);
            else
                Messages.Message("SEBS_NoStackableSelected".Translate(), MessageTypeDefOf.RejectInput, false);
        }

        private void RegisterVisibleSelected()
        {
            List<ModCategoryTreeItem<Def>> targets = GetVisibleItems(activeTab)
                .Where(item => selectedKeys[activeTab].Contains(item.Key))
                .ToList();

            if (targets.Count == 0)
                return;

            if (ScenarioPartsField == null)
            {
                Log.Error("[Scenario Editor: Bulk Setup] Could not locate Scenario.parts.");
                Messages.Message("SEBS_RegisterFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            List<ScenPart> parts = ScenarioPartsField.GetValue(scenario) as List<ScenPart>;
            if (parts == null)
            {
                Log.Error("[Scenario Editor: Bulk Setup] Scenario.parts was not a List<ScenPart>.");
                Messages.Message("SEBS_RegisterFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            int added = 0;
            int skippedLimit = 0;
            int skippedConflict = 0;
            int skippedUnavailable = 0;

            foreach (ModCategoryTreeItem<Def> item in targets)
            {
                Type partType = GetPartType(activeTab);
                if (partType == null)
                {
                    skippedUnavailable++;
                    continue;
                }

                ScenPartDef partDef = DefDatabase<ScenPartDef>.AllDefsListForReading
                    .FirstOrDefault(def => def != null && def.scenPartClass == partType);

                if (partDef == null || !partDef.PlayerAddRemovable)
                {
                    skippedUnavailable++;
                    continue;
                }

                int currentUses = parts.Count(part => part != null && part.def == partDef);
                if (currentUses >= partDef.maxUses)
                {
                    skippedLimit++;
                    continue;
                }

                ScenPart newPart;
                try
                {
                    newPart = ScenarioMaker.MakeScenPart(partDef);
                    if (partType == CreateIncidentPartType)
                        newPart.Randomize();
                    ConfigurePart(newPart, item.Value);
                }
                catch (Exception exception)
                {
                    Log.Error("[Scenario Editor: Bulk Setup] Could not create " + item.Key + ": " + exception);
                    skippedUnavailable++;
                    continue;
                }

                bool compatible = true;
                foreach (ScenPart existingPart in parts)
                {
                    if (existingPart == null)
                        continue;

                    try
                    {
                        if (!newPart.CanCoexistWith(existingPart)
                            || !existingPart.CanCoexistWith(newPart))
                        {
                            compatible = false;
                            break;
                        }
                    }
                    catch (Exception exception)
                    {
                        Log.Error("[Scenario Editor: Bulk Setup] Compatibility check failed for " + item.Key + ": " + exception);
                        compatible = false;
                        break;
                    }
                }

                if (!compatible)
                {
                    skippedConflict++;
                    continue;
                }

                parts.Add(newPart);
                selectedKeys[activeTab].Remove(item.Key);
                added++;
            }

            if (added > 0)
                Messages.Message("SEBS_RegisterComplete".Translate(added, skippedLimit, skippedConflict, skippedUnavailable), MessageTypeDefOf.PositiveEvent, false);
            else
                Messages.Message("SEBS_RegisterNothing".Translate(skippedLimit, skippedConflict, skippedUnavailable), MessageTypeDefOf.RejectInput, false);
        }

        private Type GetPartType(ScenarioBulkTab tab)
        {
            switch (tab)
            {
                case ScenarioBulkTab.StartingItems:
                    return typeof(ScenPart_StartingThing_Defined);
                case ScenarioBulkTab.MapLoot:
                    return mapLootPlacement == MapLootPlacement.Anywhere
                        ? typeof(ScenPart_ScatterThingsAnywhere)
                        : typeof(ScenPart_ScatterThingsNearPlayerStart);
                case ScenarioBulkTab.StartingAnimals:
                    return typeof(ScenPart_StartingAnimal);
                case ScenarioBulkTab.StartingResearch:
                    return typeof(ScenPart_StartingResearch);
                case ScenarioBulkTab.Incidents:
                    return incidentMode == IncidentRegistrationMode.Create
                        ? CreateIncidentPartType
                        : typeof(ScenPart_DisableIncident);
                case ScenarioBulkTab.Quests:
                    return questMode == QuestRegistrationMode.Create
                        ? typeof(ScenPart_CreateQuest)
                        : typeof(ScenPart_DisableQuest);
                default:
                    return null;
            }
        }

        private void ConfigurePart(ScenPart part, Def target)
        {
            switch (activeTab)
            {
                case ScenarioBulkTab.StartingItems:
                case ScenarioBulkTab.MapLoot:
                {
                    ThingDef thingDef = target as ThingDef;
                    if (thingDef == null)
                        throw new ArgumentException("Expected a ThingDef.");

                    SetField(ThingDefField, part, thingDef);
                    SetField(StuffField, part, thingDef.MadeFromStuff ? GenStuff.DefaultStuffFor(thingDef) : null);
                    SetField(ThingCountField, part, Mathf.Clamp(
                        GetItemCount(activeTab, DefIdentity.GetKey(target)),
                        1,
                        Mathf.Max(1, thingDef.stackLimit)));
                    SetField(QualityField, part, null);
                    break;
                }

                case ScenarioBulkTab.StartingAnimals:
                {
                    PawnKindDef pawnKind = target as PawnKindDef;
                    if (pawnKind == null)
                        throw new ArgumentException("Expected a PawnKindDef.");

                    SetField(AnimalKindField, part, pawnKind);
                    SetField(AnimalCountField, part, GetItemCount(activeTab, DefIdentity.GetKey(target)));
                    break;
                }

                case ScenarioBulkTab.StartingResearch:
                    SetField(ResearchProjectField, part, target as ResearchProjectDef);
                    break;

                case ScenarioBulkTab.Incidents:
                    SetField(IncidentField, part, target as IncidentDef);
                    break;

                case ScenarioBulkTab.Quests:
                    FieldInfo questField = questMode == QuestRegistrationMode.Create
                        ? CreateQuestField
                        : DisableQuestField;
                    SetField(questField, part, target as QuestScriptDef);
                    break;
            }
        }

        private static void SetField(FieldInfo field, object instance, object value)
        {
            if (field == null)
                throw new MissingFieldException("A required Scenario Part field could not be resolved.");
            field.SetValue(instance, value);
        }

        private ScenarioBulkTabData GetTabData(ScenarioBulkTab tab)
        {
            if (!tabData.TryGetValue(tab, out ScenarioBulkTabData data))
            {
                data = BuildTabData(tab);
                data.BuildLookups();
                tabData[tab] = data;
            }

            return data;
        }

        private static ScenarioBulkTabData BuildTabData(ScenarioBulkTab tab)
        {
            ScenarioBulkTabData data = new ScenarioBulkTabData();

            switch (tab)
            {
                case ScenarioBulkTab.StartingItems:
                case ScenarioBulkTab.MapLoot:
                {
                    bool mapLoot = tab == ScenarioBulkTab.MapLoot;
                    List<ThingDef> things = DefDatabase<ThingDef>.AllDefsListForReading
                        .Where(def => def != null
                            && def.category == ThingCategory.Item
                            && def.thingClass != null
                            && (!mapLoot || def.scatterableOnMapGen))
                        .ToList();

                    data.Categories = ModCategoryTreeFactory.FromThingCategories(
                        DefDatabase<ThingCategoryDef>.AllDefsListForReading);

                    foreach (ThingDef thing in things)
                    {
                        data.Items.Add(CreateItem(
                            thing,
                            ModCategoryTreeFactory.GetThingCategoryKeys(thing.thingCategories),
                            new[] { thing.defName, thing.modContentPack?.PackageId }));
                    }
                    break;
                }

                case ScenarioBulkTab.StartingAnimals:
                {
                    List<PawnKindDef> animals = DefDatabase<PawnKindDef>.AllDefsListForReading
                        .Where(def => def != null && def.race != null && def.RaceProps != null && def.RaceProps.Animal)
                        .ToList();

                    Dictionary<string, ModCategoryTreeNode> nodes = new Dictionary<string, ModCategoryTreeNode>(StringComparer.Ordinal);
                    foreach (PawnKindDef animal in animals)
                    {
                        string key = "animal-race|" + DefIdentity.GetKey(animal.race);
                        if (!nodes.ContainsKey(key))
                            nodes[key] = new ModCategoryTreeNode(key, animal.race.LabelCap.ToString());
                    }

                    data.Categories = nodes.Values
                        .OrderBy(node => node.Label, StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    foreach (PawnKindDef animal in animals)
                    {
                        string categoryKey = "animal-race|" + DefIdentity.GetKey(animal.race);
                        data.Items.Add(CreateItem(
                            animal,
                            new[] { categoryKey },
                            new[] { animal.defName, animal.race.LabelCap.ToString() }));
                    }
                    break;
                }

                case ScenarioBulkTab.StartingResearch:
                {
                    List<ResearchProjectDef> projects = DefDatabase<ResearchProjectDef>.AllDefsListForReading
                        .Where(def => def != null)
                        .ToList();

                    Dictionary<string, ModCategoryTreeNode> nodes = new Dictionary<string, ModCategoryTreeNode>(StringComparer.Ordinal);
                    foreach (ResearchProjectDef project in projects)
                    {
                        if (project.tab == null)
                            continue;

                        string key = "research-tab|" + DefIdentity.GetKey(project.tab);
                        if (!nodes.ContainsKey(key))
                            nodes[key] = new ModCategoryTreeNode(key, project.tab.LabelCap.ToString());
                    }

                    data.Categories = nodes.Values
                        .OrderBy(node => node.Label, StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    foreach (ResearchProjectDef project in projects)
                    {
                        IEnumerable<string> categories = project.tab == null
                            ? Enumerable.Empty<string>()
                            : new[] { "research-tab|" + DefIdentity.GetKey(project.tab) };
                        data.Items.Add(CreateItem(project, categories, new[] { project.defName }));
                    }
                    break;
                }

                case ScenarioBulkTab.Incidents:
                {
                    List<IncidentDef> incidents = DefDatabase<IncidentDef>.AllDefsListForReading
                        .Where(def => def != null && !def.hidden)
                        .ToList();

                    Dictionary<string, ModCategoryTreeNode> nodes = new Dictionary<string, ModCategoryTreeNode>(StringComparer.Ordinal);
                    foreach (IncidentDef incident in incidents)
                    {
                        if (incident.category == null)
                            continue;

                        string key = "incident-category|" + DefIdentity.GetKey(incident.category);
                        if (!nodes.ContainsKey(key))
                            nodes[key] = new ModCategoryTreeNode(key, incident.category.LabelCap.ToString());
                    }

                    data.Categories = nodes.Values
                        .OrderBy(node => node.Label, StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    foreach (IncidentDef incident in incidents)
                    {
                        IEnumerable<string> categories = incident.category == null
                            ? Enumerable.Empty<string>()
                            : new[] { "incident-category|" + DefIdentity.GetKey(incident.category) };
                        data.Items.Add(CreateItem(incident, categories, new[] { incident.defName }));
                    }
                    break;
                }

                case ScenarioBulkTab.Quests:
                {
                    List<QuestScriptDef> quests = DefDatabase<QuestScriptDef>.AllDefsListForReading
                        .Where(def => def != null)
                        .ToList();

                    Dictionary<string, ModCategoryTreeNode> nodes = new Dictionary<string, ModCategoryTreeNode>(StringComparer.Ordinal);
                    foreach (QuestScriptDef quest in quests)
                    {
                        foreach (QuestGiverTag tag in quest.givenBy ?? new List<QuestGiverTag>())
                        {
                            string tagKey = tag.ToString();
                            if (string.IsNullOrWhiteSpace(tagKey))
                                continue;

                            string key = "quest-giver|" + tagKey;
                            if (!nodes.ContainsKey(key))
                                nodes[key] = new ModCategoryTreeNode(key, tagKey.Translate().ToString());
                        }
                    }

                    data.Categories = nodes.Values
                        .OrderBy(node => node.Label, StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    foreach (QuestScriptDef quest in quests)
                    {
                        List<string> categories = (quest.givenBy ?? new List<QuestGiverTag>())
                            .Select(tag => "quest-giver|" + tag.ToString())
                            .Distinct(StringComparer.Ordinal)
                            .ToList();
                        data.Items.Add(CreateItem(quest, categories, new[] { quest.defName }));
                    }
                    break;
                }
            }

            return data;
        }

        private static ModCategoryTreeItem<Def> CreateItem(
            Def def,
            IEnumerable<string> categoryKeys,
            IEnumerable<string> additionalSearchValues)
        {
            IEnumerable<string> searchValues = (additionalSearchValues ?? Enumerable.Empty<string>())
                .Concat(new[] { def.defName, def.modContentPack?.PackageId });

            return new ModCategoryTreeItem<Def>(
                DefIdentity.GetKey(def),
                def.LabelCap.ToString(),
                DefSelectionUtility.GetModGroupKey(def),
                DefSelectionUtility.GetModGroupLabel(def),
                def,
                categoryKeys,
                searchValues);
        }

        private int CountVisibleSelected(ScenarioBulkTab tab)
        {
            ScenarioBulkTabData data = GetTabData(tab);
            ModCategoryTreeState state = pickerStates[tab];
            HashSet<string> selection = selectedKeys[tab];
            if (selection.Count == 0 || state.StatusFilter == DefSelectionFilter.Unselected)
                return 0;

            string search = (state.SearchText ?? string.Empty).Trim();
            int count = 0;
            foreach (string key in selection)
            {
                if (!data.ItemLookup.TryGetValue(key, out ModCategoryTreeItem<Def> item))
                    continue;
                if (favoritesOnly && !ScenarioEditorBulkSetupMod.IsFavorite(item.Value))
                    continue;
                if (!string.IsNullOrWhiteSpace(search)
                    && !MatchesItemSearch(item, search, data.CategoryLookup))
                    continue;
                if (state.SelectedModKey != ModCategoryTreeState.AllModsKey
                    && item.ModKey != state.SelectedModKey)
                    continue;

                string selectedCategory = state.SelectedCategoryKey;
                if (selectedCategory == ModCategoryTreeState.UncategorizedKey)
                {
                    if (item.CategoryKeys.Count != 0)
                        continue;
                }
                else if (selectedCategory != ModCategoryTreeState.AllCategoriesKey
                    && !IsInCategoryBranch(item, selectedCategory, data.CategoryLookup))
                {
                    continue;
                }

                count++;
            }

            return count;
        }

        private List<ModCategoryTreeItem<Def>> GetVisibleItems(ScenarioBulkTab tab)
        {
            ScenarioBulkTabData data = GetTabData(tab);
            ModCategoryTreeState state = pickerStates[tab];
            HashSet<string> selection = selectedKeys[tab];
            Dictionary<string, ModCategoryTreeNode> nodes = data.CategoryLookup;

            string search = (state.SearchText ?? string.Empty).Trim();
            IEnumerable<ModCategoryTreeItem<Def>> query = data.Items;
            if (favoritesOnly)
                query = query.Where(item => ScenarioEditorBulkSetupMod.IsFavorite(item.Value));

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(item => MatchesItemSearch(item, search, nodes));

            if (state.StatusFilter == DefSelectionFilter.Selected)
                query = query.Where(item => selection.Contains(item.Key));
            else if (state.StatusFilter == DefSelectionFilter.Unselected)
                query = query.Where(item => !selection.Contains(item.Key));

            if (state.SelectedModKey != ModCategoryTreeState.AllModsKey)
                query = query.Where(item => item.ModKey == state.SelectedModKey);

            string selectedCategory = state.SelectedCategoryKey;
            if (selectedCategory == ModCategoryTreeState.UncategorizedKey)
            {
                query = query.Where(item => item.CategoryKeys.Count == 0);
            }
            else if (selectedCategory != ModCategoryTreeState.AllCategoriesKey)
            {
                query = query.Where(item => IsInCategoryBranch(item, selectedCategory, nodes));
            }

            return query.ToList();
        }

        private static bool MatchesItemSearch(
            ModCategoryTreeItem<Def> item,
            string search,
            IDictionary<string, ModCategoryTreeNode> nodes)
        {
            if (Contains(item.Key, search)
                || Contains(item.Label, search)
                || Contains(item.ModKey, search)
                || Contains(item.ModLabel, search)
                || item.SearchValues.Any(value => Contains(value, search)))
                return true;

            foreach (string categoryKey in item.CategoryKeys)
            {
                HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
                string current = categoryKey;
                while (!string.IsNullOrEmpty(current) && visited.Add(current)
                    && nodes.TryGetValue(current, out ModCategoryTreeNode node))
                {
                    if (Contains(node.Key, search) || Contains(node.Label, search))
                        return true;
                    current = node.ParentKey;
                }
            }

            return false;
        }

        private static bool Contains(string value, string search)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsInCategoryBranch(
            ModCategoryTreeItem<Def> item,
            string selectedCategory,
            IDictionary<string, ModCategoryTreeNode> nodes)
        {
            foreach (string categoryKey in item.CategoryKeys)
            {
                HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
                string current = categoryKey;
                while (!string.IsNullOrEmpty(current) && visited.Add(current))
                {
                    if (current == selectedCategory)
                        return true;
                    if (!nodes.TryGetValue(current, out ModCategoryTreeNode node))
                        break;
                    current = node.ParentKey;
                }
            }

            return false;
        }

        private static bool HasQuantityColumn(ScenarioBulkTab tab)
        {
            return tab == ScenarioBulkTab.StartingItems
                || tab == ScenarioBulkTab.MapLoot
                || tab == ScenarioBulkTab.StartingAnimals;
        }

        private static bool TryGetCountTarget(Def def, out int maximum)
        {
            if (def is PawnKindDef)
            {
                maximum = 1000000000;
                return true;
            }

            if (def is ThingDef thingDef && thingDef.stackLimit > 1)
            {
                maximum = thingDef.stackLimit;
                return true;
            }

            maximum = 1;
            return false;
        }

        private int GetItemCount(ScenarioBulkTab tab, string itemKey)
        {
            string key = GetCountKey(tab, itemKey);
            return itemCounts.TryGetValue(key, out int value) ? value : 1;
        }

        private string GetItemCountBuffer(string key, int value)
        {
            if (!itemCountBuffers.TryGetValue(key, out string buffer))
                itemCountBuffers[key] = buffer = value.ToString();
            return buffer;
        }

        private static string GetCountKey(ScenarioBulkTab tab, string itemKey)
        {
            return tab + "|" + itemKey;
        }
    }
}
