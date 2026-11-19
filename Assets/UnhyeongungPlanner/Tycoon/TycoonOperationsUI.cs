using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using Unhyeongung.Placement;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonOperationsUI
    {
        private static readonly Color Paper = new Color(.95f, .94f, .88f);
        private static readonly Color Muted = new Color(.69f, .76f, .73f);
        private static readonly Color Surface = new Color(.12f, .18f, .17f);
        private static readonly Color ActionColor = new Color(.19f, .33f, .28f);
        private readonly TMP_FontAsset font;
        private readonly GameObject root;
        private readonly RectTransform shop, settlement;
        private readonly TMP_Text cash, ticket, forecast, closeDetails, reportTitle, reportStats;
        private readonly UnityEngine.UI.Button[] buyButtons, placeButtons;
        private readonly TMP_Text[] stockLabels;
        private readonly UnityEngine.UI.Button repairButton;
        private readonly TMP_Text repairStatus;
        private readonly TycoonOperationConfig config;

        public bool Visible => root.activeSelf;

        public TycoonOperationsUI(Transform parent, TMP_FontAsset font, TycoonOperationConfig config,
            Action dismiss, Action<FurnitureDefinition> buy, Action<FurnitureDefinition> place, Action<int> adjust, Action repair)
        {
            this.font = font;
            this.config = config;
            EnsureEvents(parent);
            root = new GameObject("Tycoon Operations", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            root.transform.SetParent(parent, false);
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            root.GetComponent<Canvas>().sortingOrder = 20;
            var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;

            var backdrop = Rect(root.transform, "Backdrop", Vector2.zero, Vector2.zero);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0f, 0f, 0f, .64f);

            shop = Panel(backdrop, "현장 상점", new Vector2(730f, 595f));
            Text(shop, "현장 상점", -215f, 250f, 240f, 43f, 28f, Paper, TextAlignmentOptions.MidlineLeft);
            Button(shop, "닫기 (Esc)", 263f, 250f, 140f, dismiss);
            cash = Text(shop, "", 0f, 207f, 655f, 35f, 18f, Muted, TextAlignmentOptions.MidlineLeft);
            buyButtons = new UnityEngine.UI.Button[config.Catalogue.Length];
            placeButtons = new UnityEngine.UI.Button[config.Catalogue.Length];
            stockLabels = new TMP_Text[config.Catalogue.Length];
            for (int i = 0; i < config.Catalogue.Length; ++i)
            {
                var item = config.Catalogue[i];
                float y = 154f - 55f * i;
                var row = Rect(shop, item.Furniture.name, new Vector2(0f, y), new Vector2(654f, 48f));
                row.gameObject.AddComponent<UnityEngine.UI.Image>().color = Surface;
                string flag = item.RequiredForOpening ? " · 필수" : "";
                Text(row, item.Furniture.DisplayName + flag, -188f, 8f, 244f, 23f, 17f, Paper, TextAlignmentOptions.MidlineLeft);
                stockLabels[i] = Text(row, "", -147f, -12f, 326f, 20f, 14f, Muted, TextAlignmentOptions.MidlineLeft);
                buyButtons[i] = Button(row, $"구매 {item.Price:N0}원", 110f, 0f, 151f, () => buy(item.Furniture));
                placeButtons[i] = Button(row, "배치", 247f, 0f, 102f, () => place(item.Furniture));
            }
            float ticketY = -4f - 55f * (config.Catalogue.Length - 3);
            ticketY = Mathf.Min(-185f, ticketY);
            ticket = Text(shop, "", -202f, ticketY, 255f, 35f, 19f, Paper, TextAlignmentOptions.MidlineLeft);
            Button(shop, "−500원", -5f, ticketY, 116f, () => adjust(-1));
            Button(shop, "+500원", 120f, ticketY, 116f, () => adjust(1));
            forecast = Text(shop, "", 0f, ticketY - 38f, 655f, 33f, 17f, Muted, TextAlignmentOptions.MidlineLeft);
            closeDetails = Text(shop, "", 0f, -265f, 655f, 34f, 16f, Paper, TextAlignmentOptions.MidlineLeft);

            settlement = Panel(backdrop, "일일 정산", new Vector2(600f, 560f));
            reportTitle = Text(settlement, "", 0f, 211f, 490f, 49f, 31f, Paper);
            reportStats = Text(settlement, "", 0f, 41f, 418f, 280f, 20f, Paper, TextAlignmentOptions.MidlineLeft);
            repairStatus = Text(settlement, "", 0f, -106f, 500f, 34f, 17f, Muted);
            repairButton = Button(settlement, $"기와 수리 {config.RoofRepairCost:N0}원", 0f, -147f, 228f, repair);
            Button(settlement, "현장으로 돌아가기", 0f, -221f, 228f, dismiss);
            Hide();
        }

        public void ShowShop(TycoonOperations operations, int day, int appeal, string message = null)
        {
            root.SetActive(true);
            shop.gameObject.SetActive(true);
            settlement.gameObject.SetActive(false);
            cash.text = $"잔액 {operations.Cash:N0}원    ·    기본 물품 설치 {operations.InstalledBasics}/{operations.RequiredCount}";
            for (int i = 0; i < config.Catalogue.Length; ++i)
            {
                var item = config.Catalogue[i];
                int ready = operations.Available(item.Furniture);
                stockLabels[i].text = $"현장 재고 {operations.Stock(item)}개 · 배치 가능 {ready}개";
                buyButtons[i].interactable = operations.CanBuy(item);
                placeButtons[i].interactable = ready > 0;
            }
            ticket.text = $"입장료 {operations.TicketPrice:N0}원";
            int expected = operations.Forecast(day, appeal);
            forecast.text = $"매력도 {appeal}/100   ·   예상 방문 {expected}명   ·   예상 입장 수익 {expected * operations.TicketPrice:N0}원";
            closeDetails.text = message ?? "구매한 물품은 바로 배치할 수 있습니다. 설치 후 정문에서 개장하세요.";
        }

        public void ShowReport(TycoonOperations.DailyReport report, bool roofDamaged)
        {
            root.SetActive(true);
            shop.gameObject.SetActive(false);
            settlement.gameObject.SetActive(true);
            reportTitle.text = $"{report.Day}일차 정산";
            repairStatus.text = roofDamaged
                ? (report.Cash >= config.RoofRepairCost ? "노안당 기와 파손 · 전각 매력도 감소" : "노안당 기와 파손 · 수리비 부족")
                : report.Repairs > 0 ? "노안당 기와 수리 완료" : string.Empty;
            repairButton.gameObject.SetActive(roofDamaged);
            repairButton.interactable = roofDamaged && report.Cash >= config.RoofRepairCost;
            reportStats.text = $"입장객  {report.Admitted}명\n입장 수익  {report.AdmissionRevenue:N0}원\n체험 수익  {report.ExperienceRevenue:N0}원\n구매 비용  {report.Purchases:N0}원\n수리 비용  {report.Repairs:N0}원\n\n잔액  {report.Cash:N0}원\n다음 날 예상 방문객  {report.Forecast}명";
        }

        public void Hide()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            root.SetActive(false);
        }

        private static void EnsureEvents(Transform parent)
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var events = new GameObject("Tycoon Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(parent, false);
            var module = events.GetComponent<InputSystemUIInputModule>();
            if (module.actionsAsset == null) module.AssignDefaultActions();
        }

        private static RectTransform Panel(Transform parent, string name, Vector2 size)
        {
            var panel = Rect(parent, name, Vector2.zero, size);
            panel.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(.055f, .10f, .09f, .98f);
            return panel;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private TMP_Text Text(Transform parent, string value, float x, float y, float w, float h, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var rect = Rect(parent, "Label", new Vector2(x, y), new Vector2(w, h));
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.raycastTarget = false;
            label.text = value;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            return label;
        }

        private UnityEngine.UI.Button Button(Transform parent, string value, float x, float y, float w, Action click)
        {
            var rect = Rect(parent, value, new Vector2(x, y), new Vector2(w, 34f));
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = ActionColor;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(.82f, 1f, .92f);
            colors.disabledColor = new Color(.48f, .5f, .5f, .50f);
            button.colors = colors;
            Text(rect, value, 0f, 0f, w - 6f, 32f, 16f, Paper);
            button.onClick.AddListener(() => click());
            return button;
        }
    }
}
