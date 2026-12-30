using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Lilly.Framework.UI;
using Lilly.ScenarioEditorBulkSetup.UI;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.ScenarioEditorBulkSetup.Patches
{
    internal static class ScenarioPartPickerSupport
    {
        public static List<ModCategoryTreeNode> ThingCategories(IEnumerable<ThingDef> things)
        {
            return ModCategoryTreeFactory.FromThingCategories(
                (things ?? Enumerable.Empty<ThingDef>())
                    .Where(thing => thing != null && thing.thingCategories != null)
                    .SelectMany(thing => thing.thingCategories));
        }

        public static List<ModCategoryTreeNode> FlatCategories(
            IEnumerable<KeyValuePair<string, string>> source)
        {
            return (source ?? Enumerable.Empty<KeyValuePair<string, string>>())
                .Where(pair => !string.IsNullOrWhiteSpace(pair.Key))
                .GroupBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(group => new ModCategoryTreeNode(group.Key, group.First().Value))
                .OrderBy(node => node.Label, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static string CategoryKey(string prefix, Def def)
        {
            return prefix + "|" + Lilly.Framework.Core.DefIdentity.GetKey(def);
        }

        public static void OpenThingPicker(
            ThingDef current,
            IEnumerable<ThingDef> candidates,
            bool stuffPicker,
            Action<ThingDef> onSelected)
        {
            List<ThingDef> things = (candidates ?? Enumerable.Empty<ThingDef>())
                .Where(def => def != null)
                .Distinct()
                .ToList();

            List<ModCategoryTreeNode> categories = stuffPicker
                ? new List<ModCategoryTreeNode>()
                : ThingCategories(things);

            Find.WindowStack.Add(new ScenarioPartDefPickerWindow(
                stuffPicker ? "SEBS_SelectStuff".Translate() : "SEBS_SelectThing".Translate(),
                things.Cast<Def>(),
                categories,
                def => stuffPicker
                    ? Enumerable.Empty<string>()
                    : ModCategoryTreeFactory.GetThingCategoryKeys(((ThingDef)def).thingCategories),
                current,
                selected => onSelected?.Invoke(selected as ThingDef)));
        }
    }

    [HarmonyPatch(typeof(ScenPart_ThingCount), "DoEditInterface")]
    internal static class ScenPart_ThingCount_DoEditInterface_Patch
    {
        private static readonly FieldInfo ThingDefField = AccessTools.Field(typeof(ScenPart_ThingCount), "thingDef");
        private static readonly FieldInfo StuffField = AccessTools.Field(typeof(ScenPart_ThingCount), "stuff");
        private static readonly FieldInfo CountField = AccessTools.Field(typeof(ScenPart_ThingCount), "count");
        private static readonly FieldInfo CountBufferField = AccessTools.Field(typeof(ScenPart_ThingCount), "countBuf");
        private static readonly FieldInfo QualityField = AccessTools.Field(typeof(ScenPart_ThingCount), "quality");
        private static readonly MethodInfo PossibleThingDefsMethod = AccessTools.Method(typeof(ScenPart_ThingCount), "PossibleThingDefs");

        private static bool Prefix(ScenPart_ThingCount __instance, Listing_ScenEdit listing)
        {
            if (__instance == null || listing == null
                || ThingDefField == null || StuffField == null
                || CountField == null || CountBufferField == null || QualityField == null
                || PossibleThingDefsMethod == null)
                return true;

            try
            {
                Rect row = listing.GetScenPartRect(__instance, ScenPart.RowHeight * 4f);
                float height = row.height / 4f;
                Rect thingRect = new Rect(row.x, row.y, row.width, height);
                Rect stuffRect = new Rect(row.x, row.y + height, row.width, height);
                Rect qualityRect = new Rect(row.x, row.y + height * 2f, row.width, height);
                Rect countRect = new Rect(row.x, row.y + height * 3f, row.width, height);

                ThingDef thingDef = ThingDefField.GetValue(__instance) as ThingDef;
                ThingDef stuff = StuffField.GetValue(__instance) as ThingDef;
                string thingLabel = thingDef == null
                    ? "SEBS_SelectThing".Translate().ToString()
                    : thingDef.LabelCap.ToString();

                if (Widgets.ButtonText(thingRect, thingLabel, true, true, true, null))
                {
                    IEnumerable<ThingDef> possible = PossibleThingDefsMethod.Invoke(__instance, null)
                        as IEnumerable<ThingDef>;

                    ScenarioPartPickerSupport.OpenThingPicker(
                        thingDef,
                        possible,
                        false,
                        selected =>
                        {
                            ThingDefField.SetValue(__instance, selected);
                            StuffField.SetValue(__instance, selected == null ? null : GenStuff.DefaultStuffFor(selected));
                            QualityField.SetValue(__instance, null);
                        });
                }

                if (thingDef != null && thingDef.MadeFromStuff)
                {
                    string stuffLabel = stuff == null
                        ? "SEBS_SelectStuff".Translate().ToString()
                        : stuff.LabelCap.ToString();

                    if (Widgets.ButtonText(stuffRect, stuffLabel, true, true, true, null))
                    {
                        IEnumerable<ThingDef> allowed = GenStuff.AllowedStuffsFor(
                            thingDef, TechLevel.Undefined, false);
                        ScenarioPartPickerSupport.OpenThingPicker(
                            stuff,
                            allowed,
                            true,
                            selected => StuffField.SetValue(__instance, selected));
                    }
                }

                if (thingDef != null && thingDef.HasComp(typeof(CompQuality)))
                {
                    QualityCategory? quality = (QualityCategory?)QualityField.GetValue(__instance);
                    string qualityLabel = quality.HasValue
                        ? quality.Value.GetLabel()
                        : "Default".Translate().ToString();

                    if (Widgets.ButtonText(qualityRect, qualityLabel.CapitalizeFirst(), true, true, true, null))
                    {
                        List<FloatMenuOption> options = new List<FloatMenuOption>
                        {
                            new FloatMenuOption(
                                "Default".Translate().CapitalizeFirst(),
                                () => QualityField.SetValue(__instance, null),
                                MenuOptionPriority.Default)
                        };

                        foreach (QualityCategory value in QualityUtility.AllQualityCategories)
                        {
                            QualityCategory captured = value;
                            options.Add(new FloatMenuOption(
                                captured.GetLabel().CapitalizeFirst(),
                                () => QualityField.SetValue(__instance, (QualityCategory?)captured),
                                MenuOptionPriority.Default));
                        }

                        Find.WindowStack.Add(new FloatMenu(options));
                    }
                }

                int count = (int)CountField.GetValue(__instance);
                string countBuffer = CountBufferField.GetValue(__instance) as string;
                if (string.IsNullOrEmpty(countBuffer))
                    countBuffer = count.ToString();

                Widgets.TextFieldNumeric<int>(countRect, ref count, ref countBuffer, 1f, 1E+09f);
                CountField.SetValue(__instance, count);
                CountBufferField.SetValue(__instance, countBuffer);
                return false;
            }
            catch (Exception exception)
            {
                Log.Error("[Scenario Editor: Bulk Setup] ThingCount picker failed; reverting to vanilla UI. " + exception);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(ScenPart_StartingAnimal), "DoEditInterface")]
    internal static class ScenPart_StartingAnimal_DoEditInterface_Patch
    {
        private static readonly FieldInfo AnimalKindField = AccessTools.Field(typeof(ScenPart_StartingAnimal), "animalKind");
        private static readonly FieldInfo CountField = AccessTools.Field(typeof(ScenPart_StartingAnimal), "count");
        private static readonly FieldInfo CountBufferField = AccessTools.Field(typeof(ScenPart_StartingAnimal), "countBuf");

        private static bool Prefix(ScenPart_StartingAnimal __instance, Listing_ScenEdit listing)
        {
            if (__instance == null || listing == null
                || AnimalKindField == null || CountField == null || CountBufferField == null)
                return true;

            try
            {
                Rect row = listing.GetScenPartRect(__instance, ScenPart.RowHeight * 2f + 1f);
                float half = row.height * 0.5f;
                Rect countRect = new Rect(row.x, row.y, row.width, half);
                Rect animalRect = new Rect(row.x, row.y + half, row.width, row.height - half);

                int count = (int)CountField.GetValue(__instance);
                string buffer = CountBufferField.GetValue(__instance) as string;
                if (string.IsNullOrEmpty(buffer))
                    buffer = count.ToString();

                Widgets.TextFieldNumeric<int>(countRect, ref count, ref buffer, 1f, 1E+09f);
                CountField.SetValue(__instance, count);
                CountBufferField.SetValue(__instance, buffer);

                PawnKindDef current = AnimalKindField.GetValue(__instance) as PawnKindDef;
                string label = current == null
                    ? "RandomPet".Translate().CapitalizeFirst().ToString()
                    : current.LabelCap.ToString();

                if (Widgets.ButtonText(animalRect, label, true, true, true, null))
                {
                    List<PawnKindDef> animals = DefDatabase<PawnKindDef>.AllDefsListForReading
                        .Where(def => def != null && def.race != null && def.RaceProps != null && def.RaceProps.Animal)
                        .ToList();

                    Dictionary<string, string> labels = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (PawnKindDef animal in animals)
                    {
                        string key = ScenarioPartPickerSupport.CategoryKey("animal-race", animal.race);
                        labels[key] = animal.race.LabelCap.ToString();
                    }

                    Find.WindowStack.Add(new ScenarioPartDefPickerWindow(
                        "SEBS_SelectAnimal".Translate(),
                        animals.Cast<Def>(),
                        ScenarioPartPickerSupport.FlatCategories(labels),
                        def =>
                        {
                            PawnKindDef animal = (PawnKindDef)def;
                            return animal.race == null
                                ? Enumerable.Empty<string>()
                                : new[] { ScenarioPartPickerSupport.CategoryKey("animal-race", animal.race) };
                        },
                        current,
                        selected => AnimalKindField.SetValue(__instance, selected as PawnKindDef),
                        "SEBS_RandomAnimal".Translate(),
                        () => AnimalKindField.SetValue(__instance, null)));
                }

                return false;
            }
            catch (Exception exception)
            {
                Log.Error("[Scenario Editor: Bulk Setup] StartingAnimal picker failed; reverting to vanilla UI. " + exception);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(ScenPart_StartingResearch), "DoEditInterface")]
    internal static class ScenPart_StartingResearch_DoEditInterface_Patch
    {
        private static readonly FieldInfo ProjectField = AccessTools.Field(typeof(ScenPart_StartingResearch), "project");
        private static readonly MethodInfo ProjectsMethod = AccessTools.Method(typeof(ScenPart_StartingResearch), "NonRedundantResearchProjects");

        private static bool Prefix(ScenPart_StartingResearch __instance, Listing_ScenEdit listing)
        {
            if (__instance == null || listing == null || ProjectField == null || ProjectsMethod == null)
                return true;

            try
            {
                Rect rect = listing.GetScenPartRect(__instance, ScenPart.RowHeight);
                ResearchProjectDef current = ProjectField.GetValue(__instance) as ResearchProjectDef;
                string label = current == null
                    ? "SEBS_SelectResearch".Translate().ToString()
                    : current.LabelCap.ToString();

                if (Widgets.ButtonText(rect, label, true, true, true, null))
                {
                    List<ResearchProjectDef> projects =
                        (ProjectsMethod.Invoke(__instance, null) as IEnumerable<ResearchProjectDef>
                            ?? Enumerable.Empty<ResearchProjectDef>())
                        .Where(def => def != null)
                        .ToList();

                    Dictionary<string, string> labels = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (ResearchProjectDef project in projects)
                    {
                        if (project.tab == null)
                            continue;
                        string key = ScenarioPartPickerSupport.CategoryKey("research-tab", project.tab);
                        labels[key] = project.tab.LabelCap.ToString();
                    }

                    Find.WindowStack.Add(new ScenarioPartDefPickerWindow(
                        "SEBS_SelectResearch".Translate(),
                        projects.Cast<Def>(),
                        ScenarioPartPickerSupport.FlatCategories(labels),
                        def =>
                        {
                            ResearchProjectDef project = (ResearchProjectDef)def;
                            return project.tab == null
                                ? Enumerable.Empty<string>()
                                : new[] { ScenarioPartPickerSupport.CategoryKey("research-tab", project.tab) };
                        },
                        current,
                        selected => ProjectField.SetValue(__instance, selected as ResearchProjectDef)));
                }

                return false;
            }
            catch (Exception exception)
            {
                Log.Error("[Scenario Editor: Bulk Setup] StartingResearch picker failed; reverting to vanilla UI. " + exception);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(ScenPart_IncidentBase), "DoIncidentEditInterface")]
    internal static class ScenPart_IncidentBase_DoIncidentEditInterface_Patch
    {
        private static readonly FieldInfo IncidentField = AccessTools.Field(typeof(ScenPart_IncidentBase), "incident");

        private static bool Prefix(ScenPart_IncidentBase __instance, Rect rect)
        {
            if (__instance == null || IncidentField == null)
                return true;

            try
            {
                IncidentDef current = IncidentField.GetValue(__instance) as IncidentDef;
                string label = current == null
                    ? "SEBS_SelectIncident".Translate().ToString()
                    : current.LabelCap.ToString();

                if (Widgets.ButtonText(rect, label, true, true, true, null))
                {
                    List<IncidentDef> incidents = DefDatabase<IncidentDef>.AllDefsListForReading
                        .Where(def => def != null)
                        .ToList();

                    Dictionary<string, string> labels = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (IncidentDef incident in incidents)
                    {
                        if (incident.category == null)
                            continue;
                        string key = ScenarioPartPickerSupport.CategoryKey("incident-category", incident.category);
                        labels[key] = incident.category.LabelCap.ToString();
                    }

                    Find.WindowStack.Add(new ScenarioPartDefPickerWindow(
                        "SEBS_SelectIncident".Translate(),
                        incidents.Cast<Def>(),
                        ScenarioPartPickerSupport.FlatCategories(labels),
                        def =>
                        {
                            IncidentDef incident = (IncidentDef)def;
                            return incident.category == null
                                ? Enumerable.Empty<string>()
                                : new[] { ScenarioPartPickerSupport.CategoryKey("incident-category", incident.category) };
                        },
                        current,
                        selected => IncidentField.SetValue(__instance, selected as IncidentDef)));
                }

                return false;
            }
            catch (Exception exception)
            {
                Log.Error("[Scenario Editor: Bulk Setup] Incident picker failed; reverting to vanilla UI. " + exception);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(ScenPart_CreateQuest), "DoEditInterface")]
    internal static class ScenPart_CreateQuest_DoEditInterface_Patch
    {
        private static readonly FieldInfo QuestField = AccessTools.Field(typeof(ScenPart_CreateQuest), "questDef");

        private static bool Prefix(ScenPart_CreateQuest __instance, Listing_ScenEdit listing)
        {
            return ScenarioQuestPicker.Draw(__instance, listing, QuestField);
        }
    }

    [HarmonyPatch(typeof(ScenPart_DisableQuest), "DoEditInterface")]
    internal static class ScenPart_DisableQuest_DoEditInterface_Patch
    {
        private static readonly FieldInfo QuestField = AccessTools.Field(typeof(ScenPart_DisableQuest), "questDef");

        private static bool Prefix(ScenPart_DisableQuest __instance, Listing_ScenEdit listing)
        {
            return ScenarioQuestPicker.Draw(__instance, listing, QuestField);
        }
    }

    internal static class ScenarioQuestPicker
    {
        public static bool Draw(object instance, Listing_ScenEdit listing, FieldInfo questField)
        {
            if (instance == null || listing == null || questField == null)
                return true;

            try
            {
                ScenPart part = instance as ScenPart;
                Rect rect = listing.GetScenPartRect(part, ScenPart.RowHeight);
                QuestScriptDef current = questField.GetValue(instance) as QuestScriptDef;
                string label = current == null
                    ? "ScenPart_SelectQuestDef".Translate().ToString()
                    : string.IsNullOrWhiteSpace(current.label) ? current.defName : current.LabelCap.ToString();

                if (Widgets.ButtonText(rect, label, true, true, true, null))
                {
                    List<QuestScriptDef> quests = DefDatabase<QuestScriptDef>.AllDefsListForReading
                        .Where(def => def != null)
                        .ToList();

                    Dictionary<string, string> labels = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (QuestScriptDef quest in quests)
                    {
                        foreach (QuestGiverTag tag in quest.givenBy ?? new List<QuestGiverTag>())
                        {
                            string key = "quest-giver|" + tag;
                            labels[key] = tag.ToString().Translate().ToString();
                        }
                    }

                    Find.WindowStack.Add(new ScenarioPartDefPickerWindow(
                        "SEBS_SelectQuest".Translate(),
                        quests.Cast<Def>(),
                        ScenarioPartPickerSupport.FlatCategories(labels),
                        def =>
                        {
                            QuestScriptDef quest = (QuestScriptDef)def;
                            return (quest.givenBy ?? new List<QuestGiverTag>())
                                .Select(tag => "quest-giver|" + tag)
                                .Distinct(StringComparer.Ordinal)
                                .ToList();
                        },
                        current,
                        selected => questField.SetValue(instance, selected as QuestScriptDef)));
                }

                return false;
            }
            catch (Exception exception)
            {
                Log.Error("[Scenario Editor: Bulk Setup] Quest picker failed; reverting to vanilla UI. " + exception);
                return true;
            }
        }
    }
}
