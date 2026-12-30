using System;
using System.Collections.Generic;
using System.Linq;
using Lilly.Framework.Core;
using Lilly.Framework.UI;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.ScenarioEditorBulkSetup.UI
{
    internal sealed class ScenarioPartDefPickerWindow : Window
    {
        private const float SearchHeight = 24f;
        private const float TileHeight = 112f;
        private const float MinimumTileWidth = 112f;
        private readonly List<ModCategoryTreeItem<Def>> items;
        private readonly List<ModCategoryTreeNode> categories;
        private readonly List<ModCategoryTreeItem<Def>> favoriteItems = new List<ModCategoryTreeItem<Def>>();
        private readonly HashSet<string> selectedKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly ModCategoryTreeState state = new ModCategoryTreeState();
        private readonly Action<Def> onSelected;
        private readonly Action onRandom;
        private readonly string randomLabel;
        private bool favoritesOnly;
        private int cachedFavoriteRevision = -1;

        public ScenarioPartDefPickerWindow(
            string title, IEnumerable<Def> definitions,
            IEnumerable<ModCategoryTreeNode> categoryNodes,
            Func<Def, IEnumerable<string>> getCategoryKeys,
            Def current, Action<Def> onSelected,
            string randomLabel = null, Action onRandom = null)
        {
            optionalTitle = title ?? "Scenario Editor";
            this.onSelected = onSelected;
            this.randomLabel = randomLabel;
            this.onRandom = onRandom;
            categories = (categoryNodes ?? Enumerable.Empty<ModCategoryTreeNode>())
                .Where(node => node != null)
                .GroupBy(node => node.Key, StringComparer.Ordinal)
                .Select(group => group.First()).ToList();
            items = (definitions ?? Enumerable.Empty<Def>())
                .Where(def => def != null).Distinct()
                .Select(def =>
                {
                    string label = string.IsNullOrWhiteSpace(def.label)
                        ? def.defName ?? def.GetType().Name : def.LabelCap.ToString();
                    IEnumerable<string> categoryKeys = getCategoryKeys == null
                        ? Enumerable.Empty<string>()
                        : getCategoryKeys(def) ?? Enumerable.Empty<string>();
                    return new ModCategoryTreeItem<Def>(
                        DefIdentity.GetKey(def), label,
                        DefSelectionUtility.GetModGroupKey(def),
                        DefSelectionUtility.GetModGroupLabel(def),
                        def, categoryKeys,
                        new[] { def.defName, def.modContentPack?.PackageId, def.modContentPack?.Name });
                })
                .OrderBy(item => item.ModLabel, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Key, StringComparer.Ordinal).ToList();
            if (current != null)
                selectedKeys.Add(DefIdentity.GetKey(current));
            doCloseX = true;
            closeOnClickedOutside = false;
            closeOnCancel = true;
            absorbInputAroundWindow = true;
            resizeable = true;
            draggable = true;
        }

        public override Vector2 InitialSize => new Vector2(1180f, 740f);

        public override void DoWindowContents(Rect inRect)
        {
            ModCategoryTreeDrawer.DrawSearchAndFilter(
                new Rect(inRect.x, inRect.y, ModCategoryTreeDrawer.SearchAndFilterPreferredWidth, SearchHeight),
                state);
            Rect favoriteRect = new Rect(
                inRect.x + ModCategoryTreeDrawer.SearchAndFilterPreferredWidth + 12f,
                inRect.y, 150f, SearchHeight);
            DrawFavoriteFilterButton(favoriteRect);

            float contentY = inRect.y + SearchHeight + 7f;
            float footerHeight = onRandom == null ? 0f : 36f;
            Rect contentRect = new Rect(inRect.x, contentY, inRect.width,
                Mathf.Max(80f, inRect.yMax - contentY - footerHeight - 4f));
            ModCategoryTreeDrawer.Draw(
                contentRect, GetDisplayItems(), categories, selectedKeys, state,
                isItemSelected: item => selectedKeys.Contains(item.Key),
                setItemSelected: (item, selected) =>
                {
                    selectedKeys.Clear();
                    if (selected) selectedKeys.Add(item.Key);
                },
                drawItem: DrawItemTile,
                itemRowHeight: TileHeight,
                showModColumn: true,
                showBulkActions: false,
                showMissingItems: false,
                showStatusFilterButtons: false,
                itemGridMinCellWidth: MinimumTileWidth);

            if (onRandom != null)
            {
                Rect randomRect = new Rect(inRect.x, inRect.yMax - 30f, 160f, 28f);
                if (Widgets.ButtonText(randomRect,
                    string.IsNullOrWhiteSpace(randomLabel) ? "Random" : randomLabel))
                {
                    onRandom();
                    Close();
                }
            }
        }

        private void DrawFavoriteFilterButton(Rect rect)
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

        private List<ModCategoryTreeItem<Def>> GetDisplayItems()
        {
            if (!favoritesOnly) return items;
            int revision = ScenarioEditorBulkSetupMod.Instance?.Settings?.FavoriteRevision ?? 0;
            if (cachedFavoriteRevision != revision)
            {
                favoriteItems.Clear();
                favoriteItems.AddRange(items.Where(item => ScenarioEditorBulkSetupMod.IsFavorite(item.Value)));
                cachedFavoriteRevision = revision;
                state.InvalidateDataCache();
            }
            return favoriteItems;
        }

        private void DrawItemTile(Rect rect, ModCategoryTreeItem<Def> item,
            bool selected, Action<bool> setSelected)
        {
            if (selected) Widgets.DrawHighlightSelected(rect);
            else Widgets.DrawMenuSection(rect);
            ScenarioDefTileUtility.DrawFavoriteButton(
                new Rect(rect.xMax - 22f, rect.y + 2f, 20f, 20f), item.Value);

            float iconSize = Mathf.Min(58f, rect.width - 12f);
            Rect iconRect = new Rect(rect.x + (rect.width - iconSize) * 0.5f,
                rect.y + 19f, iconSize, iconSize);
            ScenarioDefTileUtility.DrawIcon(iconRect, item.Value);

            Rect labelRect = new Rect(rect.x + 4f, rect.y + 78f,
                Mathf.Max(0f, rect.width - 8f), Mathf.Max(0f, rect.height - 80f));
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

            Rect clickRect = new Rect(rect.x, rect.y + 22f,
                Mathf.Max(0f, rect.width - 23f), Mathf.Max(0f, rect.height - 22f));
            if (Widgets.ButtonInvisible(clickRect) && !selected)
            {
                setSelected(true);
                onSelected?.Invoke(item.Value);
                Close();
            }
            TooltipHandler.TipRegion(rect, item.Label + "\n" + item.ModLabel + "\n" + item.Key);
        }
    }
}
