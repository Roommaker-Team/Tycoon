using System;
using System.Collections.Generic;
using UnityEngine;
using Unhyeongung.Placement;
using ItemKind = Unhyeongung.Tycoon.TycoonOperationConfig.ItemKind;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonOperations
    {
        internal sealed class DailyReport
        {
            public int Day, Admitted, AdmissionRevenue, ExperienceRevenue, Purchases, Repairs, Cash, Forecast;
        }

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
                    if (item.RequiredForOpening && CountPlaced(item.Furniture) > 0 && Owned(item.Furniture) > 0)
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
        public bool CanBuy(TycoonOperationConfig.StockItem item)
        {
            if (Stock(item) <= 0 || Cash < item.Price) return false;
            if (item.RequiredForOpening) return true;
            int reserve = 0;
            foreach (var basic in config.Catalogue)
                if (basic.RequiredForOpening && Owned(basic.Furniture) == 0) reserve += basic.Price;
            return Cash - item.Price >= reserve;
        }
        public bool CanOpen(int day) => day > 1 || InstalledBasics >= RequiredCount;

        public bool TryBuy(FurnitureDefinition furniture)
        {
            if (furniture == null || !items.TryGetValue(furniture, out var item) || !CanBuy(item)) return false;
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
            TicketPrice = Mathf.Clamp(TicketPrice + direction * 500, 500, 6000);
        }

        public void Open(int day, int appeal) => OpeningDemand = Forecast(day, appeal);

        public bool RecordAdmission()
        {
            if (Report != null || Admitted >= OpeningDemand) return false;
            Admitted++;
            AdmissionRevenue += TicketPrice;
            Cash += TicketPrice;
            return true;
        }

        public DailyReport Settle(int day, int appeal)
        {
            if (Report != null)
            {
                Report.Forecast = Forecast(day + 1, appeal);
                return Report;
            }
            TotalAdmitted += Admitted;
            Report = new DailyReport
            {
                Day = day, Admitted = Admitted, AdmissionRevenue = AdmissionRevenue, Purchases = Purchases,
                ExperienceRevenue = 0, Repairs = 0, Cash = Cash, Forecast = Forecast(day + 1, appeal)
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

        public void StartNextDay()
        {
            Admitted = AdmissionRevenue = Purchases = OpeningDemand = 0;
            Report = null;
        }

        public int Appeal(int cleanScore, int roofPenalty)
        {
            int exhibitionCount = 0, signs = 0, benches = 0;
            foreach (var pair in items)
            {
                int count = CountPlaced(pair.Key);
                switch (pair.Value.Kind)
                {
                    case ItemKind.Exhibition: exhibitionCount += count; break;
                    case ItemKind.Sign: signs += count; break;
                    case ItemKind.Bench: benches += count; break;
                }
            }
            float exhibition = 18f + 20f * Mathf.Clamp01(exhibitionCount / 3f) + 7f * placement.Completion;
            int facilities = (signs > 0 ? 15 : 0) + (benches > 0 ? 10 : 0) + Mathf.Min(5, Mathf.Max(0, benches - 1) * 3);
            return Mathf.Clamp(Mathf.Max(0, Mathf.RoundToInt(exhibition) - roofPenalty) + facilities + Mathf.Clamp(cleanScore, 0, 25), 0, 100);
        }

        public int Forecast(int day, int appeal)
        {
            if (day == 1) return Mathf.Min(config.FirstDayVisitors, config.DailyVisitorLimit);
            float visitors = appeal switch
            {
                <= 20 => Mathf.Lerp(0, 8, appeal / 20f),
                <= 40 => Mathf.Lerp(8, 12, (appeal - 20) / 20f),
                <= 60 => Mathf.Lerp(12, 17, (appeal - 40) / 20f),
                <= 80 => Mathf.Lerp(17, 21, (appeal - 60) / 20f),
                _ => Mathf.Lerp(21, 24, (appeal - 80) / 20f)
            };
            visitors *= config.DailyVisitorLimit / 24f;
            float priceEffect = Mathf.Clamp(1f + (config.DefaultAdmission - TicketPrice) / (float)config.DefaultAdmission * .55f, .35f, 1.5f);
            return Mathf.Clamp(Mathf.RoundToInt(visitors * priceEffect), 0, config.DailyVisitorLimit);
        }

        public bool IsKind(FurnitureDefinition furniture, ItemKind kind) => furniture != null &&
            items.TryGetValue(furniture, out var item) && item.Kind == kind;

        public string ValidPlacementHint(FurnitureDefinition furniture)
        {
            if (!items.TryGetValue(furniture, out var item)) return null;
            return item.Kind switch
            {
                ItemKind.Sign => "노안당 서쪽 입구에서 해설판을 읽을 수 있는 자리입니다. 클릭하여 배치하세요.",
                ItemKind.Bench => "노안당 서쪽 그늘 쉼터에서 관람객이 쉴 수 있는 자리입니다. 클릭하여 배치하세요.",
                ItemKind.Bin => "서쪽 쉼터 주변입니다. 표시된 원 안에서 관람객이 쓰레기통을 이용할 수 있습니다. 클릭하여 배치하세요.",
                ItemKind.Exhibition => "노안당 마루에서 관람 통로를 비워 둔 자리입니다. 클릭하여 배치하세요.",
                _ => null
            };
        }

        public string PlacementError(FurnitureInstance furniture, Bounds bounds)
        {
            if (!items.TryGetValue(furniture.Definition, out var item)) return "운영 목록에 있는 물품만 놓을 수 있습니다.";
            var contact = furniture.transform.TransformPoint(furniture.Definition.PivotToBase);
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
            var rest = new Vector2(config.RestArea.x, config.RestArea.z);
            var sign = new Vector2(config.SignArea.x, config.SignArea.z);
            if (item.Kind == ItemKind.Sign && (point - sign).sqrMagnitude > 4f)
                return "해설판은 노안당 서쪽 입구 가까이에 놓아 주세요.";
            if (item.Kind == ItemKind.Bench && (point - rest).sqrMagnitude > 6.25f)
                return "벤치는 노안당 서쪽 그늘 쉼터에 놓아 주세요.";
            if (item.Kind == ItemKind.Bin && (point - rest).sqrMagnitude > 20.25f)
                return "쓰레기통은 노안당 서쪽 쉼터 주변에 놓아 주세요.";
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
