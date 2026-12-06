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
        private readonly RectTransform shop, settlement, orders, staffPanel, closeConfirmation;
        private readonly RectTransform[] staffRows = new RectTransform[TycoonStaff.Capacity];
        private readonly TMP_Text[] assignments = new TMP_Text[TycoonStaff.Capacity];
        private readonly UnityEngine.UI.Button[] changeZoneButtons = new UnityEngine.UI.Button[TycoonStaff.Capacity];
        private readonly TMP_Text staffBalance, staffEmpty;
        private readonly UnityEngine.UI.Button hireCleaner, hireLogistics;
        private readonly TMP_Text cash, ticket, forecast, closeDetails, reportTitle, reportStats;
        private readonly UnityEngine.UI.Button[] buyButtons, placeButtons;
        private readonly TMP_Text[] stockLabels, itemNames;
        private readonly TMP_Text closingDetails;
        private readonly UnityEngine.UI.Button lowerTicket, raiseTicket, continueTrading;
        private readonly UnityEngine.UI.Button repairButton;
        private readonly TMP_Text repairStatus;
        private readonly TMP_Text orderBalance, orderArrival;
        private readonly UnityEngine.UI.Button[] orderButtons, unloadPlaceButtons;
        private readonly TMP_Text[] orderLabels;
        private readonly TycoonOperationConfig config;

        public bool Visible => root.activeSelf;
        public bool ConfirmingClose => Visible && closeConfirmation.gameObject.activeSelf;

        public TycoonOperationsUI(Transform parent, TMP_FontAsset font, TycoonOperationConfig config,
            Action dismiss, Action<FurnitureDefinition> buy, Action<FurnitureDefinition> place, Action<int> adjust, Action repair,
            Action showOrders, Action backToReport, Action<TycoonOperationConfig.StockItem> placeOrder,
            Action showStaff, Action<TycoonStaff.Role> hire, Action<int> changeRole, Action<int> changeZone, Action confirmClose)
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
            itemNames = new TMP_Text[config.Catalogue.Length];
            stockLabels = new TMP_Text[config.Catalogue.Length];
            for (int i = 0; i < config.Catalogue.Length; ++i)
            {
                var item = config.Catalogue[i];
                float y = 154f - 55f * i;
                var row = Rect(shop, item.Furniture.name, new Vector2(0f, y), new Vector2(654f, 48f));
                row.gameObject.AddComponent<UnityEngine.UI.Image>().color = Surface;
                itemNames[i] = Text(row, "", -188f, 11f, 244f, 26f, 17f, Paper, TextAlignmentOptions.MidlineLeft);
                stockLabels[i] = Text(row, "", -147f, -13f, 326f, 22f, 14f, Muted, TextAlignmentOptions.MidlineLeft);
                buyButtons[i] = Button(row, $"구매 {item.Price:N0}원", 110f, 0f, 151f, () => buy(item.Furniture));
                placeButtons[i] = Button(row, "배치", 247f, 0f, 102f, () => place(item.Furniture));
            }
            float ticketY = -4f - 55f * (config.Catalogue.Length - 3);
            ticketY = Mathf.Min(-185f, ticketY);
            ticket = Text(shop, "", -202f, ticketY, 255f, 35f, 19f, Paper, TextAlignmentOptions.MidlineLeft);
            lowerTicket = Button(shop, "−500원", -5f, ticketY, 116f, () => adjust(-1));
            raiseTicket = Button(shop, "+500원", 120f, ticketY, 116f, () => adjust(1));
            forecast = Text(shop, "", 0f, ticketY - 38f, 655f, 33f, 17f, Muted, TextAlignmentOptions.MidlineLeft);
            closeDetails = Text(shop, "", 0f, -265f, 655f, 34f, 16f, Paper, TextAlignmentOptions.MidlineLeft);

            closeConfirmation = Panel(backdrop, "조기 폐장", new Vector2(520f, 240f));
            Text(closeConfirmation, "오늘 영업을 마칠까요?", 0f, 76f, 460f, 42f, 26f, Paper);
            closingDetails = Text(closeConfirmation, "", 0f, 7f, 476f, 76f, 18f, Paper);
            continueTrading = Button(closeConfirmation, "계속 영업 (Esc)", -108f, -76f, 184f, dismiss);
            Button(closeConfirmation, "지금 폐장", 108f, -76f, 184f, confirmClose);

            settlement = Panel(backdrop, "일일 정산", new Vector2(600f, 560f));
            reportTitle = Text(settlement, "", 0f, 211f, 490f, 49f, 31f, Paper);
            reportStats = Text(settlement, "", 0f, 41f, 418f, 280f, 20f, Paper, TextAlignmentOptions.MidlineLeft);
            repairStatus = Text(settlement, "", 0f, -106f, 500f, 34f, 17f, Muted);
            repairButton = Button(settlement, $"기와 수리 {config.RoofRepairCost:N0}원", 0f, -147f, 228f, repair);
            Button(settlement, "가구 주문·배치", -179f, -221f, 164f, showOrders);
            Button(settlement, "직원 관리", 0f, -221f, 164f, showStaff);
            Button(settlement, "현장으로 돌아가기", 179f, -221f, 164f, dismiss);

            orders = Panel(backdrop, "가구 주문", new Vector2(760f, 590f));
            Text(orders, "가구 주문·배치", -207f, 251f, 265f, 40f, 27f, Paper, TextAlignmentOptions.MidlineLeft);
            Button(orders, "정산으로 돌아가기", 247f, 251f, 174f, backToReport);
            orderBalance = Text(orders, "", 0f, 207f, 670f, 33f, 18f, Paper, TextAlignmentOptions.MidlineLeft);
            orderButtons = new UnityEngine.UI.Button[config.Catalogue.Length];
            unloadPlaceButtons = new UnityEngine.UI.Button[config.Catalogue.Length];
            orderLabels = new TMP_Text[config.Catalogue.Length];
            for (int i = 0; i < config.Catalogue.Length; ++i)
            {
                var item = config.Catalogue[i];
                var row = Rect(orders, item.Furniture.name, new Vector2(0f, 152f - i * 56f), new Vector2(670f, 49f));
                row.gameObject.AddComponent<UnityEngine.UI.Image>().color = Surface;
                Text(row, item.Furniture.DisplayName, -177f, 11f, 285f, 26f, 17f, Paper, TextAlignmentOptions.MidlineLeft);
                orderLabels[i] = Text(row, "", -155f, -13f, 329f, 22f, 14f, Muted, TextAlignmentOptions.MidlineLeft);
                orderButtons[i] = Button(row, $"주문 {item.Price:N0}원", 105f, 0f, 149f, () => placeOrder(item));
                unloadPlaceButtons[i] = Button(row, "배치", 250f, 0f, 100f, () => place(item.Furniture));
            }
            orderArrival = Text(orders, "", 0f, -207f, 670f, 30f, 18f, Paper, TextAlignmentOptions.MidlineLeft);
            Text(orders, "짐칸에서 상자를 들어 정문 밖 인수 구역에 놓으세요.", 0f, -248f, 670f, 32f, 16f, Muted,
                TextAlignmentOptions.MidlineLeft);

            staffPanel = Panel(backdrop, "직원 관리", new Vector2(690f, 470f));
            Text(staffPanel, "직원 관리", -200f, 180f, 210f, 40f, 27f, Paper, TextAlignmentOptions.MidlineLeft);
            Button(staffPanel, "정산으로 돌아가기", 210f, 180f, 184f, backToReport);
            staffBalance = Text(staffPanel, "", 0f, 123f, 605f, 36f, 18f, Paper, TextAlignmentOptions.MidlineLeft);
            staffEmpty = Text(staffPanel, "고용한 직원이 없습니다.", 0f, 25f, 605f, 44f, 18f, Muted);
            for (int i = 0; i < staffRows.Length; ++i)
            {
                int index = i;
                var row = staffRows[i] = Rect(staffPanel, $"직원 {i + 1}", new Vector2(0f, 58f - i * 64f), new Vector2(606f, 53f));
                row.gameObject.AddComponent<UnityEngine.UI.Image>().color = Surface;
                assignments[i] = Text(row, "", -133f, 0f, 285f, 42f, 17f, Paper, TextAlignmentOptions.MidlineLeft);
                Button(row, "역할 변경", 88f, 0f, 120f, () => changeRole(index));
                changeZoneButtons[i] = Button(row, "구역 변경", 222f, 0f, 120f, () => changeZone(index));
            }
            hireCleaner = Button(staffPanel, "청소 직원 고용", -110f, -102f, 200f, () => hire(TycoonStaff.Role.Cleaning));
            hireLogistics = Button(staffPanel, "물류 직원 고용", 110f, -102f, 200f, () => hire(TycoonStaff.Role.Delivery));
            Text(staffPanel, "배정은 다음 개장부터 적용됩니다. 물류 직원은 정문에서 하역합니다.", 0f, -170f, 605f, 49f, 16f, Muted);
            Hide();
        }

        private void ShowPanel(RectTransform panel)
        {
            shop.gameObject.SetActive(panel == shop);
            settlement.gameObject.SetActive(panel == settlement);
            orders.gameObject.SetActive(panel == orders);
            staffPanel.gameObject.SetActive(panel == staffPanel);
            closeConfirmation.gameObject.SetActive(panel == closeConfirmation);
            root.SetActive(true);
        }

        public void ShowCloseConfirmation(int seconds, int waiting)
        {
            ShowPanel(closeConfirmation);
            closingDetails.text = $"남은 시간 {seconds / 60:00}:{seconds % 60:00} · 대기 {waiting}명\n폐장하면 오늘 추가 입장을 받지 않습니다.";
            continueTrading.Select();
        }

        public void ShowShop(TycoonOperations operations, int day, string message = null)
        {
            ShowPanel(shop);
            cash.text = $"잔액 {operations.Cash:N0}원    ·    기본 물품 설치 {operations.InstalledBasics}/{operations.RequiredCount}";
            for (int i = 0; i < config.Catalogue.Length; ++i)
            {
                var item = config.Catalogue[i];
                int ready = operations.Available(item.Furniture);
                string required = item.RequiredForOpening ? " · 필수" : "";
                string installed = operations.IsInstalled(item.Furniture) ? " · 설치됨" : "";
                itemNames[i].text = item.Furniture.DisplayName + required + installed;
                string blocked = operations.PurchaseBlockReason(item);
                string stock = $"재고 {operations.Stock(item)}개 · 배치 가능 {ready}개";
                stockLabels[i].text = blocked == null ? stock : $"{stock} · {blocked}";
                buyButtons[i].interactable = blocked == null;
                placeButtons[i].interactable = ready > 0;
            }
            lowerTicket.interactable = operations.TicketPrice > TycoonOperations.MinTicketPrice;
            raiseTicket.interactable = operations.TicketPrice < TycoonOperations.MaxTicketPrice;
            ticket.text = $"입장료 {operations.TicketPrice:N0}원";
            int expected = operations.Forecast(day);
            string attendance = day == 1
                ? $"첫날 방문객 {expected}명 고정 · 둘째 날부터 입장료에 따라 변동"
                : $"예상 방문 {expected}명";
            forecast.text = $"{attendance}   ·   예상 입장 수익 {expected * operations.TicketPrice:N0}원";
            closeDetails.text = message ?? "구매한 물품은 바로 배치할 수 있습니다. 설치 후 정문에서 개장하세요.";
        }

        public void ShowReport(TycoonOperations.DailyReport report, bool roofDamaged)
        {
            ShowPanel(settlement);
            reportTitle.text = $"{report.Day}일차 정산";
            repairStatus.text = roofDamaged
                ? (report.Cash >= config.RoofRepairCost ? "노안당 기와 파손" : "노안당 기와 파손 · 수리비 부족")
                : report.Repairs > 0 ? "노안당 기와 수리 완료" : string.Empty;
            repairButton.gameObject.SetActive(roofDamaged);
            repairButton.interactable = roofDamaged && report.Cash >= config.RoofRepairCost;
            reportStats.text = $"입장객  {report.Admitted}명\n입장 수익  {report.AdmissionRevenue:N0}원\n구매·주문 비용  {report.Purchases:N0}원\n수리 비용  {report.Repairs:N0}원\n고용 비용  {report.StaffCosts:N0}원\n\n잔액  {report.Cash:N0}원\n다음 날 예상 방문객  {report.Forecast}명";
        }

        public void ShowOrders(TycoonOperations operations, TycoonDelivery delivery, int day)
        {
            ShowPanel(orders);
            orderBalance.text = $"잔액 {operations.Cash:N0}원    ·    배송 여유 {delivery.RemainingCapacity}칸";
            orderArrival.text = $"새 주문은 {day + 1}일차 개장 중 도착합니다.";
            for (int i = 0; i < config.Catalogue.Length; ++i)
            {
                var item = config.Catalogue[i];
                int ready = operations.Available(item.Furniture);
                string stock = $"미인수 {delivery.Pending(item.Furniture)}개 · 배치 가능 {ready}개";
                int shortfall = item.Price - operations.Cash;
                orderLabels[i].text = shortfall > 0 ? $"{stock} · {shortfall:N0}원 부족" : stock;
                orderButtons[i].interactable = delivery.CanOrder(item, day);
                unloadPlaceButtons[i].interactable = ready > 0 && !delivery.IsCarrying;
            }
        }

        public void ShowStaff(TycoonOperations operations, TycoonStaff staff)
        {
            ShowPanel(staffPanel);
            staffBalance.text = $"잔액 {operations.Cash:N0}원    ·    1인 고용비 {config.StaffHiringCost:N0}원    ·    직원 {staff.Team.Count}/{TycoonStaff.Capacity}명";
            staffEmpty.gameObject.SetActive(staff.Team.Count == 0);
            hireCleaner.interactable = hireLogistics.interactable = staff.CanHire;
            for (int i = 0; i < staffRows.Length; ++i)
            {
                staffRows[i].gameObject.SetActive(i < staff.Team.Count);
                if (i >= staff.Team.Count) continue;
                var employee = staff.Team[i];
                assignments[i].text = $"직원 {i + 1}  ·  {TycoonStaff.RoleName(employee.Role)} / {TycoonStaff.ZoneName(employee.AssignedZone)}";
                changeZoneButtons[i].interactable = employee.Role == TycoonStaff.Role.Cleaning;
            }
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
