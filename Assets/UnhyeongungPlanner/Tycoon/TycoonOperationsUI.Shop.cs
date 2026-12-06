using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Unhyeongung.Placement;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonOperationsUI
    {
        private static readonly string[] TabNames = { "전체", "전시 가구", "편의 시설", "관람 안내" };
        private static readonly Vector2 CardSize = new Vector2(303f, 213f);
        private static readonly Color Gold = new Color(.94f, .82f, .58f);
        private static readonly Color Separator = new Color(.27f, .34f, .29f);
        private static readonly Color CardSurface = new Color(.12f, .18f, .17f, .84f);
        private readonly CatalogueView shopCatalogue, orderCatalogue;

        private sealed class CatalogueView
        {
            public readonly UnityEngine.UI.Button[] Tabs = new UnityEngine.UI.Button[TabNames.Length];
            public readonly RectTransform[] Cards, Contents;
            public ScrollRect Scroll;
            public GridLayoutGroup Grid;

            public CatalogueView(int count)
            {
                Cards = new RectTransform[count];
                Contents = new RectTransform[count];
            }
        }

        private CatalogueView BuildCatalogue(RectTransform panel, string actionLabel, UnityEngine.UI.Button[] actions,
            UnityEngine.UI.Button[] placements, TMP_Text[] labels, Action<TycoonOperationConfig.StockItem> purchase,
            Action<FurnitureDefinition> place)
        {
            var view = new CatalogueView(config.Catalogue.Length);
            panel.GetComponent<Image>().color = new Color(.055f, .10f, .09f, .73f);
            CatalogueRule(panel, 246f);
            CatalogueRule(panel, -219f);
            Text(panel, "상품 분류", -490f, 207f, 160f, 29f, 17f, Muted, TextAlignmentOptions.MidlineLeft);
            for (int i = 0; i < TabNames.Length; ++i)
            {
                int index = i;
                var tab = Button(panel, TabNames[i], -487f, 157f - i * 54f, 166f, () => SelectTab(view, index));
                tab.image.rectTransform.sizeDelta = new Vector2(166f, 44f);
                view.Tabs[i] = tab;
            }

            var host = Rect(panel, "상품 스크롤", new Vector2(92f, 13f), new Vector2(960f, 446f));
            var viewport = Rect(host, "보기 영역", new Vector2(-7f, 0f), new Vector2(946f, 446f));
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect(viewport, "상품 목록", Vector2.zero, Vector2.zero);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1f);
            var grid = view.Grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.padding = new RectOffset(4, 4, 4, 4);
            grid.spacing = new Vector2(12f, 10f);
            grid.childAlignment = TextAnchor.UpperCenter;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = host.gameObject.AddComponent<TycoonCatalogueScrollRect>();
            view.Scroll = scroll;
            scroll.OnWidthChanged = () => FitCatalogue(view);
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 48f;
            scroll.verticalScrollbar = CatalogueScrollbar(host);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            foreach (int i in Enumerable.Range(0, config.Catalogue.Length).OrderByDescending(i => config.Catalogue[i].RequiredForOpening))
            {
                var item = config.Catalogue[i];
                var card = view.Cards[i] = Rect(content, item.Furniture.name, Vector2.zero, CardSize);
                card.gameObject.AddComponent<Image>().color = CardSurface;
                var body = view.Contents[i] = Rect(card, "상품 정보", Vector2.zero, CardSize);
                var photo = Rect(body, "상품 사진", new Vector2(-75f, 35f), new Vector2(126f, 126f));
                var image = photo.gameObject.AddComponent<Image>();
                image.sprite = item.Furniture.Icon;
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.enabled = image.sprite != null;
                if (item.RequiredForOpening)
                    Text(body, "개장 필수", 69f, 82f, 139f, 25f, 15f, Gold, TextAlignmentOptions.MidlineLeft);
                var name = Text(body, item.Furniture.DisplayName, 69f, 40f, 139f, 48f, 22f, Paper, TextAlignmentOptions.MidlineLeft);
                name.fontStyle = FontStyles.Bold;
                Text(body, $"{item.Price:N0}원", 69f, -2f, 139f, 32f, 21f, Gold, TextAlignmentOptions.MidlineLeft);
                labels[i] = Text(body, "", 0f, -48f, 277f, 36f, 15f, Muted, TextAlignmentOptions.MidlineLeft);
                actions[i] = Button(body, actionLabel, -72f, -84f, 133f, () => purchase(item));
                placements[i] = Button(body, "배치", 72f, -84f, 133f, () => place(item.Furniture));
                placements[i].image.color = new Color(.18f, .26f, .24f);
            }
            return view;
        }

        private static void CatalogueRule(Transform panel, float y)
        {
            var rect = Rect(panel, "구분선", new Vector2(0f, y), new Vector2(1140f, 1f));
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Separator;
            image.raycastTarget = false;
        }

        private static Scrollbar CatalogueScrollbar(RectTransform host)
        {
            var track = Rect(host, "스크롤 막대", new Vector2(476f, 0f), new Vector2(8f, 438f));
            track.gameObject.AddComponent<Image>().color = Surface;
            var handle = Rect(track, "손잡이", Vector2.zero, Vector2.zero);
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            var grip = handle.gameObject.AddComponent<Image>();
            grip.color = Muted;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.targetGraphic = grip;
            bar.handleRect = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            return bar;
        }

        private void SelectTab(CatalogueView view, int index)
        {
            for (int i = 0; i < view.Tabs.Length; ++i)
                view.Tabs[i].image.color = i == index ? new Color(.34f, .43f, .33f) : Surface;
            for (int i = 0; i < config.Catalogue.Length; ++i)
                view.Cards[i].gameObject.SetActive(index == 0 || CategoryTab(config.Catalogue[i].Kind) == index);
            FitCatalogue(view);
            LayoutRebuilder.ForceRebuildLayoutImmediate(view.Scroll.content);
            view.Scroll.StopMovement();
            view.Scroll.verticalNormalizedPosition = 1f;
        }

        private static void FitCatalogue(CatalogueView view)
        {
            bool compact = Screen.width < 1100;
            int columns = compact ? 2 : 3;
            float scale = compact ? 1.48f : 1f;
            if (view.Grid.constraintCount == columns && view.Grid.cellSize == CardSize * scale) return;
            view.Grid.constraintCount = columns;
            view.Grid.cellSize = CardSize * scale;
            foreach (var content in view.Contents) content.localScale = new Vector3(scale, scale, 1f);
        }

        private static int CategoryTab(TycoonOperationConfig.ItemKind kind)
        {
            switch (kind)
            {
                case TycoonOperationConfig.ItemKind.Exhibition: return 1;
                case TycoonOperationConfig.ItemKind.Bin:
                case TycoonOperationConfig.ItemKind.Bench: return 2;
                case TycoonOperationConfig.ItemKind.Sign: return 3;
                default: return 0;
            }
        }
    }

    internal sealed class TycoonCatalogueScrollRect : ScrollRect
    {
        public Action OnWidthChanged;
        private int previousWidth;

        protected override void LateUpdate()
        {
            if (Screen.width != previousWidth)
            {
                previousWidth = Screen.width;
                OnWidthChanged?.Invoke();
            }
            base.LateUpdate();
        }
    }
}
