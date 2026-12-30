using System;
using System.Collections.Generic;
using System.Linq;
using Lilly.Framework.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.ScenarioEditorBulkSetup
{
    public sealed class ScenarioEditorBulkSetupSettings : ModSettings
    {
        private List<string> favoriteDefKeys = new List<string>();
        private HashSet<string> favoriteLookup = new HashSet<string>(StringComparer.Ordinal);
        public int FavoriteRevision { get; private set; }

        public bool IsFavorite(Def def)
        {
            string key = GetFavoriteKey(def);
            return !string.IsNullOrEmpty(key) && favoriteLookup.Contains(key);
        }

        public bool ToggleFavorite(Def def)
        {
            string key = GetFavoriteKey(def);
            if (string.IsNullOrEmpty(key))
                return false;
            bool isFavorite;
            if (favoriteLookup.Remove(key))
            {
                favoriteDefKeys.RemoveAll(value => string.Equals(value, key, StringComparison.Ordinal));
                isFavorite = false;
            }
            else
            {
                favoriteLookup.Add(key);
                favoriteDefKeys.Add(key);
                isFavorite = true;
            }
            FavoriteRevision++;
            return isFavorite;
        }

        public static string GetFavoriteKey(Def def)
        {
            if (def == null)
                return string.Empty;
            return (def.GetType().FullName ?? def.GetType().Name) + "|" + DefIdentity.GetKey(def);
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref favoriteDefKeys, "favoriteDefKeys", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                favoriteDefKeys = (favoriteDefKeys ?? new List<string>())
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
                favoriteLookup = new HashSet<string>(favoriteDefKeys, StringComparer.Ordinal);
                FavoriteRevision++;
            }
        }
    }

    internal static class ScenarioDefTileUtility
    {
        public static bool DrawFavoriteButton(Rect rect, Def def)
        {
            bool favorite = ScenarioEditorBulkSetupMod.IsFavorite(def);
            string glyph = favorite ? "★" : "☆";
            string tooltip = favorite
                ? "SEBS_RemoveFavorite".Translate().ToString()
                : "SEBS_AddFavorite".Translate().ToString();
            if (Widgets.ButtonText(rect, glyph, true, true, true, null))
                ScenarioEditorBulkSetupMod.ToggleFavorite(def);
            TooltipHandler.TipRegion(rect, tooltip);
            return favorite;
        }

        public static void DrawIcon(Rect rect, Def def)
        {
            if (def == null)
                return;
            ThingDef iconThing = def as ThingDef;
            if (def is PawnKindDef pawnKind)
                iconThing = pawnKind.race;
            if (iconThing != null)
            {
                Widgets.DefIcon(rect, iconThing, null, 1f, null, true);
                return;
            }

            string glyph = def is ResearchProjectDef ? "R"
                : def is IncidentDef ? "!"
                : def is QuestScriptDef ? "Q"
                : "?";
            Rect badge = rect.ContractedBy(7f);
            Widgets.DrawMenuSection(badge);
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWordWrap = Text.WordWrap;
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.WordWrap = false;
            Widgets.Label(badge, glyph);
            Text.WordWrap = oldWordWrap;
            Text.Anchor = oldAnchor;
            Text.Font = oldFont;
        }
    }
}
