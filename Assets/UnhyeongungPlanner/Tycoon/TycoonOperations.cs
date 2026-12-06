using System.Collections.Generic;
using UnityEngine;
using Unhyeongung.Placement;
using ItemKind = Unhyeongung.Tycoon.TycoonOperationConfig.ItemKind;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonOperations
    {
        [System.Serializable]
        internal sealed class DailyReport
        {
            public int Day, Admitted, AdmissionRevenue, Purchases, Repairs, StaffCosts, Cash, Forecast;
        }

        public const int MinTicketPrice = 500, MaxTicketPrice = 6000;
        public const float SignPlacementRadius = 2f;
        private readonly TycoonOperationConfig config;
        private readonly PlacementController placement;
        private readonly Dictionary<FurnitureDefinition, int> owned = new Dictionary<FurnitureDefinition, int>();
        private readonly Dictionary<FurnitureDefinition, int> localPurchases = new Dictionary<FurnitureDefinition, int>();
        private readonly Dictionary<FurnitureDefinition, TycoonOperationConfig.StockItem> items =
            new Dictionary<FurnitureDefinition, TycoonOperationConfig.StockItem>();

        public int Cash { get; private set; }
        public int TicketPrice { get; private set; }
        public int Admitted { get; private set; }
        public int TotalAdmitted { get; private set; }
        public int AdmissionRevenue { get; private set; }
        public int Purchases { get; private set; }
        public int OpeningDemand { get; private set; }
        public int RequiredCount { get; }
        public DailyReport Report { get; private set; }
        public int InstalledBasics
        {
            get
            {
                int installed = 0;
                foreach (var item in config.Catalogue)
                    if (item.RequiredForOpening && IsInstalled(item.Furniture))
                        installed++;
                return installed;
            }
        }

        public TycoonOperations(TycoonOperationConfig config, PlacementController placement)
        {
            this.config = config;
            this.placement = placement;
            Cash = config.StartingFunds;
            TicketPrice = config.DefaultAdmission;
            foreach (var item in config.Catalogue)
            {
                items.Add(item.Furniture, item);
                if (item.RequiredForOpening) RequiredCount++;
            }
        }

        public int Owned(FurnitureDefinition furniture) => owned.TryGetValue(furniture, out int count) ? count : 0;
        public int Stock(TycoonOperationConfig.StockItem item) =>
            item.Stock - (localPurchases.TryGetValue(item.Furniture, out int count) ? count : 0);
        public int Available(FurnitureDefinition furniture) => Mathf.Max(0, Owned(furniture) - CountPlaced(furniture, true));
        public string PurchaseBlockReason(TycoonOperationConfig.StockItem item)
        {
            if (Stock(item) <= 0) return "품절";
            if (Cash < item.Price) return $"{item.Price - Cash:N0}원 부족";
            if (item.RequiredForOpening) return null;
            int reserve = 0;
            foreach (var basic in config.Catalogue)
                if (basic.RequiredForOpening && Owned(basic.Furniture) == 0) reserve += basic.Price;
            return Cash - item.Price < reserve ? $"필수품에 {reserve:N0}원 필요" : null;
        }
        public bool IsInstalled(FurnitureDefinition furniture) => Owned(furniture) > 0 && CountPlaced(furniture) > 0;

        public string MissingBasicsPrompt()
        {
            var missing = new List<string>();
            foreach (var item in config.Catalogue)
                if (item.RequiredForOpening && !IsInstalled(item.Furniture)) missing.Add(item.Furniture.DisplayName);
            return $"B  현장 상점 · 남은 물품 {missing.Count}개 · {string.Join(", ", missing)}";
        }

        public bool CanOpen(int day) => day > 1 || InstalledBasics >= RequiredCount;

        public bool TryBuy(FurnitureDefinition furniture)
        {
            if (furniture == null || !items.TryGetValue(furniture, out var item) || PurchaseBlockReason(item) != null) return false;
            localPurchases[furniture] = item.Stock - Stock(item) + 1;
            ReceiveFurniture(furniture);
            Cash -= item.Price;
            Purchases += item.Price;
            return true;
        }

        public void ReceiveFurniture(FurnitureDefinition furniture)
        {
            owned[furniture] = Owned(furniture) + 1;
        }

        public bool TryPayForOrder(int price)
        {
            if (Report == null || Cash < price) return false;
            Cash -= price;
            Purchases += price;
            Report.Cash = Cash;
            Report.Purchases = Purchases;
            return true;
        }

        public void AdjustAdmission(int direction)
        {
            TicketPrice = Mathf.Clamp(TicketPrice + direction * 500, MinTicketPrice, MaxTicketPrice);
        }

        public void Open(int day) => OpeningDemand = Forecast(day);

        public bool RecordAdmission()
        {
            if (Report != null || Admitted >= OpeningDemand) return false;
            Admitted++;
            AdmissionRevenue += TicketPrice;
            Cash += TicketPrice;
            return true;
        }

        public DailyReport Settle(int day)
        {
            if (Report != null) return Report;
            TotalAdmitted += Admitted;
            Report = new DailyReport
            {
                Day = day, Admitted = Admitted, AdmissionRevenue = AdmissionRevenue, Purchases = Purchases,
                Repairs = 0, Cash = Cash, Forecast = Forecast(day + 1)
            };
            return Report;
        }

        public bool TryPayForRepair(int cost)
        {
            if (Report == null || Cash < cost) return false;
            Cash -= cost;
            Report.Repairs += cost;
            Report.Cash = Cash;
            return true;
        }

        public bool TryPayForStaff(int cost)
        {
            if (Report == null || Cash < cost) return false;
            Cash -= cost;
            Report.StaffCosts += cost;
            Report.Cash = Cash;
            return true;
        }

        public void StartNextDay()
        {
            Admitted = AdmissionRevenue = Purchases = OpeningDemand = 0;
            Report = null;
        }

        public int Forecast(int day)
        {
            if (day == 1) return Mathf.Min(config.FirstDayVisitors, config.DailyVisitorLimit);
            float priceEffect = Mathf.Clamp(1f + (config.DefaultAdmission - TicketPrice) / (float)config.DefaultAdmission * .55f, .35f, 1.5f);
            return Mathf.Clamp(Mathf.RoundToInt(config.BaseDailyVisitors * priceEffect), 0, config.DailyVisitorLimit);
        }

        public bool IsKind(FurnitureDefinition furniture, ItemKind kind) => furniture != null &&
            items.TryGetValue(furniture, out var item) && item.Kind == kind;

        public bool RequiresCourtyardSoil(FurnitureDefinition definition) => definition != null &&
            items.TryGetValue(definition, out var item) && (item.Kind == ItemKind.Bin || item.Kind == ItemKind.Bench);

        public string ValidPlacementHint(FurnitureDefinition furniture)
        {
            if (!items.TryGetValue(furniture, out var item)) return null;
            return item.Kind switch
            {
                ItemKind.Sign => "청록색 영역은 해설판을 놓을 수 있는 자리입니다. 클릭하여 배치하세요.",
                ItemKind.Bench => "운현궁 안 흙바닥에 벤치를 배치하세요. 관람객이 앉을 수 있게 앞쪽을 비워 두세요.",
                ItemKind.Bin => "클릭해 쓰레기통을 배치하세요. 표시된 원은 관람객의 이용 범위입니다.",
                ItemKind.Exhibition => "노안당 마루에서 관람 통로를 비워 둔 자리입니다. 클릭하여 배치하세요.",
                _ => null
            };
        }

        public string PlacementError(FurnitureDefinition definition, Vector3 contact, Bounds bounds)
        {
            if (!items.TryGetValue(definition, out var item)) return "운영 목록에 있는 물품만 놓을 수 있습니다.";
            if (RequiresCourtyardSoil(definition))
            {
                if (TycoonStreetGeometry.IsInsideCourtyard(bounds)) return null;
                return item.Kind == ItemKind.Bench ? "벤치는 운현궁 담장 안쪽 흙바닥에 놓아 주세요."
                    : "쓰레기통은 운현궁 담장 안쪽 흙바닥에 놓아 주세요.";
            }
            var point = new Vector2(contact.x, contact.z);
            if (item.Kind == ItemKind.Exhibition)
            {
                if (contact.y < .75f || contact.y > 1.22f || contact.x < -35.25f || contact.x > -31.45f || contact.z < -11.83f || contact.z > -6.85f)
                    return "전시 가구는 노안당 안쪽의 마루에 놓아 주세요.";
                bounds.Expand(new Vector3(.42f, 0f, .42f));
                return BlocksSegment(bounds, config.TourRoute[config.ExhibitWaypoint], config.InteriorStop)
                    ? "노안당 실내 관람 통로를 비워 주세요." : null;
            }

            if (contact.y > .35f || contact.y < -.15f) return "관람 시설은 평평한 바깥 마당에 놓아 주세요.";
            var sign = new Vector2(config.SignArea.x, config.SignArea.z);
            if (item.Kind == ItemKind.Sign && (point - sign).sqrMagnitude > SignPlacementRadius * SignPlacementRadius)
                return "해설판은 노안당 서쪽 입구의 청록색 영역 안에 놓아 주세요.";
            return BlocksTour(bounds) ? "관람객 통행로를 비워 주세요." : null;
        }

        private int CountPlaced(FurnitureDefinition furniture, bool includeMoving = false)
        {
            int count = 0;
            foreach (var instance in placement.PlacedInstances)
                if (instance != null && (includeMoving || !instance.IsPreview) && instance.Definition == furniture) count++;
            return count;
        }

        private bool BlocksTour(Bounds bounds)
        {
            bounds.Expand(new Vector3(1.2f, 0f, 1.2f));
            for (int i = 1; i < config.TourRoute.Length; ++i)
                if (BlocksSegment(bounds, config.TourRoute[i - 1], config.TourRoute[i])) return true;
            return false;
        }

        private static bool BlocksSegment(Bounds bounds, Vector3 start, Vector3 end)
        {
            start.y = end.y = bounds.center.y;
            Vector3 delta = end - start;
            return bounds.Contains(start) || (delta.sqrMagnitude > .0001f &&
                bounds.IntersectRay(new Ray(start, delta.normalized), out float distance) && distance <= delta.magnitude);
        }
    }
}
