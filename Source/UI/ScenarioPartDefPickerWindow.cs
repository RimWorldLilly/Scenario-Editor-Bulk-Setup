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
    /// <summary>
    /// Single-definition picker used by the existing Scenario Part edit rows.
    /// Search, mod grouping and category navigation are supplied by Lilly Framework.
    /// </summary>
    internal sealed class ScenarioPartDefPickerWindow : Window
    {
        private const float SearchHeight = 24f;
        private const float FooterHeight = 36f;

        private readonly List<ModCategoryTreeItem<Def>> items;
        private readonly List<ModCategoryTreeNode> categories;
        private readonly HashSet<string> selectedKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly ModCategoryTreeState state = new ModCategoryTreeState();
        private readonly Action<Def> onSelected;
        private readonly Action onRandom;
        private readonly string randomLabel;

        public ScenarioPartDefPickerWindow(
            string title,
            IEnumerable<Def> definitions,
            IEnumerable<ModCategoryTreeNode> categoryNodes,
            Func<Def, IEnumerable<string>> getCategoryKeys,
            Def current,
            Action<Def> onSelected,
            string randomLabel = null,
            Action onRandom = null)
        {
            optionalTitle = title ?? "Scenario Editor";
            this.onSelected = onSelected;
            this.randomLabel = randomLabel;
            this.onRandom = onRandom;

            categories = (categoryNodes ?? Enumerable.Empty<ModCategoryTreeNode>())
                .Where(node => node != null)
                .GroupBy(node => node.Key, StringComparer.Ordinal)
                .Select(group => group.First())
                .ToList();

            items = (definitions ?? Enumerable.Empty<Def>())
                .Where(def => def != null)
                .Distinct()
                .Select(def =>
                {
                    string label = string.IsNullOrWhiteSpace(def.label)
                        ? def.defName ?? def.GetType().Name
                        : def.LabelCap.ToString();

                    IEnumerable<string> categoryKeys = getCategoryKeys == null
                        ? Enumerable.Empty<string>()
                        : getCategoryKeys(def) ?? Enumerable.Empty<string>();

                    return new ModCategoryTreeItem<Def>(
                        DefIdentity.GetKey(def),
                        label,
                        DefSelectionUtility.GetModGroupKey(def),
                        DefSelectionUtility.GetModGroupLabel(def),
                        def,
                        categoryKeys,
                        new[]
                        {
                            def.defName,
                            def.modContentPack?.PackageId,
                            def.modContentPack?.Name
                        });
                })
                .OrderBy(item => item.ModLabel, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Key, StringComparer.Ordinal)
                .ToList();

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

            float contentY = inRect.y + SearchHeight + 7f;
            float footerHeight = onRandom == null ? 0f : FooterHeight;
            Rect contentRect = new Rect(
                inRect.x,
                contentY,
                inRect.width,
                Mathf.Max(80f, inRect.yMax - contentY - footerHeight - 4f));

            ModCategoryTreeDrawer.Draw(
                contentRect,
                items,
                categories,
                selectedKeys,
                state,
                isItemSelected: item => selectedKeys.Contains(item.Key),
                setItemSelected: (item, selected) =>
                {
                    selectedKeys.Clear();
                    if (selected)
                        selectedKeys.Add(item.Key);
                },
                drawItem: DrawItem,
                itemRowHeight: 30f,
                showModColumn: true,
                showBulkActions: false,
                showMissingItems: false,
                showStatusFilterButtons: false);

            if (onRandom != null)
            {
                Rect randomRect = new Rect(inRect.x, inRect.yMax - 30f, 160f, 28f);
                if (Widgets.ButtonText(
                    randomRect,
                    string.IsNullOrWhiteSpace(randomLabel) ? "Random" : randomLabel))
                {
                    onRandom();
                    Close();
                }
            }
        }

        private void DrawItem(
            Rect rect,
            ModCategoryTreeItem<Def> item,
            bool selected,
            Action<bool> setSelected)
        {
            if (selected)
                Widgets.DrawHighlightSelected(rect);
            else if (Mouse.IsOver(rect))
                Widgets.DrawHighlight(rect);

            Rect labelRect = rect.ContractedBy(5f);
            Widgets.Label(labelRect, Text.ClampTextWithEllipsis(labelRect, item.Label));
            TooltipHandler.TipRegion(rect, item.Label + "\n" + item.ModLabel + "\n" + item.Key);

            if (Widgets.ButtonInvisible(rect) && !selected)
            {
                setSelected(true);
                onSelected?.Invoke(item.Value);
                Close();
            }
        }
    }
}
