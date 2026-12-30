using System.Reflection;
using HarmonyLib;
using Verse;

namespace Lilly.ScenarioEditorBulkSetup
{
    public sealed class ScenarioEditorBulkSetupMod : Mod
    {
        public const string HarmonyId = "Lilly.ScenarioEditorBulkSetup";
        private static ScenarioEditorBulkSetupMod instance;
        public static ScenarioEditorBulkSetupMod Instance => instance;
        public ScenarioEditorBulkSetupSettings Settings { get; private set; }

        public ScenarioEditorBulkSetupMod(ModContentPack content) : base(content)
        {
            instance = this;
            Settings = GetSettings<ScenarioEditorBulkSetupSettings>();
            Harmony harmony = new Harmony(HarmonyId);
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            Log.Message("[Scenario Editor: Bulk Setup] Initialized.");
        }

        public static bool IsFavorite(Def def)
        {
            return instance?.Settings?.IsFavorite(def) ?? false;
        }

        public static bool ToggleFavorite(Def def)
        {
            if (instance?.Settings == null || def == null)
                return false;
            bool favorite = instance.Settings.ToggleFavorite(def);
            instance.WriteSettings();
            return favorite;
        }
    }
}
