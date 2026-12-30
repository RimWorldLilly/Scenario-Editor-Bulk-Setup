using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Lilly.ScenarioEditorBulkSetup;
using RimWorld;
using Verse;

namespace Lilly.ScenarioEditorBulkSetup.Patches
{
    [HarmonyPatch(typeof(Page_ScenarioEditor), "OpenAddScenPartMenu")]
    internal static class Page_ScenarioEditor_OpenAddScenPartMenu_Patch
    {
        private static readonly MethodInfo AddScenPartMethod =
            AccessTools.Method(typeof(Page_ScenarioEditor), "AddScenPart");

        private static bool Prefix(Page_ScenarioEditor __instance)
        {
            if (__instance == null || __instance.EditingScenario == null || AddScenPartMethod == null)
                return true;

            try
            {
                Scenario scenario = __instance.EditingScenario;
                List<FloatMenuOption> options = new List<FloatMenuOption>
                {
                    new FloatMenuOption(
                        "SEBS_OpenBulkSetup".Translate(),
                        () => Find.WindowStack.Add(new ScenarioBulkSetupWindow(scenario)),
                        MenuOptionPriority.Default,
                        null, null, 0f, null, null, true, 0)
                };

                foreach (ScenPartDef partDef in ScenarioMaker.AddableParts(scenario)
                    .Where(def => def != null && def.PlayerAddRemovable)
                    .OrderBy(def => def.label))
                {
                    ScenPartDef capturedDef = partDef;
                    options.Add(new FloatMenuOption(
                        capturedDef.LabelCap,
                        () =>
                        {
                            try
                            {
                                AddScenPartMethod.Invoke(__instance, new object[] { capturedDef });
                            }
                            catch (Exception exception)
                            {
                                Log.Error("[Scenario Editor: Bulk Setup] Could not invoke the vanilla Add Part action: " + exception);
                            }
                        },
                        MenuOptionPriority.Default,
                        null, null, 0f, null, null, true, 0));
                }

                Find.WindowStack.Add(new FloatMenu(options));
                return false;
            }
            catch (Exception exception)
            {
                Log.Error("[Scenario Editor: Bulk Setup] Could not extend the Add Part menu; vanilla behavior will run. " + exception);
                return true;
            }
        }
    }
}
