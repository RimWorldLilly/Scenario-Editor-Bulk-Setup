using System.Reflection;
using HarmonyLib;
using Verse;

namespace Lilly.ScenarioEditorBulkSetup
{
    public sealed class ScenarioEditorBulkSetupMod : Mod
    {
        public const string HarmonyId = "Lilly.ScenarioEditorBulkSetup";

        public ScenarioEditorBulkSetupMod(ModContentPack content) : base(content)
        {
            Harmony harmony = new Harmony(HarmonyId);
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            Log.Message("[Scenario Editor: Bulk Setup] Initialized.");
        }
    }
}
