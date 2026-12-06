using System;
using System.Collections.Generic;
using UnityEngine;
using Unhyeongung.Placement;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonOperations
    {
        [Serializable] internal sealed class StockState { public string Id; public int Owned, Bought; }
        [Serializable] internal sealed class PlacedState { public string Id; public Vector3 Position; public Quaternion Rotation; }
        [Serializable] internal sealed class SavedState
        {
            public int Cash, Price, Admitted, Total, Revenue, Purchases, Demand;
            public bool Settled;
            public DailyReport Report;
            public StockState[] Stock;
            public PlacedState[] Placed;
        }

        internal SavedState CaptureState()
        {
            var stock = new List<StockState>();
            foreach (var pair in items)
            {
                localPurchases.TryGetValue(pair.Key, out int bought);
                stock.Add(new StockState { Id = pair.Key.Id, Owned = Owned(pair.Key), Bought = bought });
            }
            var placed = new List<PlacedState>();
            foreach (var item in placement.PlacedInstances)
                if (item != null && !item.IsPreview)
                    placed.Add(new PlacedState { Id = item.Definition.Id, Position = item.transform.position, Rotation = item.transform.rotation });
            return new SavedState { Cash = Cash, Price = TicketPrice, Admitted = Admitted, Total = TotalAdmitted,
                Revenue = AdmissionRevenue, Purchases = Purchases, Demand = OpeningDemand, Settled = Report != null,
                Report = Report, Stock = stock.ToArray(), Placed = placed.ToArray() };
        }

        internal static bool IsValidSave(SavedState s, TycoonOperationConfig config = null)
        {
            if (s == null || s.Stock == null || s.Placed == null || s.Cash < 0 || s.Price < MinTicketPrice ||
                s.Price > MaxTicketPrice || s.Admitted < 0 || s.Total < 0 || s.Revenue < 0 || s.Purchases < 0 ||
                s.Demand < s.Admitted || (s.Settled && (s.Report == null || s.Report.Cash != s.Cash ||
                s.Report.Admitted != s.Admitted || s.Report.AdmissionRevenue != s.Revenue))) return false;
            var available = new Dictionary<string, int>();
            foreach (var item in s.Stock)
            {
                if (item == null || string.IsNullOrEmpty(item.Id) || item.Owned < 0 || item.Bought < 0 ||
                    !available.TryAdd(item.Id, item.Owned)) return false;
                if (config != null && !Array.Exists(config.Catalogue, row => row.Furniture != null &&
                    row.Furniture.Id == item.Id && row.Furniture.Prefab != null && item.Bought <= row.Stock)) return false;
            }
            foreach (var item in s.Placed)
            {
                if (item == null || string.IsNullOrEmpty(item.Id) || !available.TryGetValue(item.Id, out int count) ||
                    count <= 0 || !TycoonSaveFile.Finite(item.Position) || !TycoonSaveFile.Finite(item.Rotation)) return false;
                available[item.Id] = count - 1;
            }
            return true;
        }

        internal void RestoreState(SavedState s)
        {
            var byId = new Dictionary<string, FurnitureDefinition>();
            foreach (var entry in config.Catalogue) byId.Add(entry.Furniture.Id, entry.Furniture);
            Cash = s.Cash; TicketPrice = s.Price; Admitted = s.Admitted; TotalAdmitted = s.Total;
            AdmissionRevenue = s.Revenue; Purchases = s.Purchases; OpeningDemand = s.Demand;
            Report = s.Settled ? s.Report : null;
            foreach (var item in s.Stock)
            {
                owned[byId[item.Id]] = item.Owned;
                localPurchases[byId[item.Id]] = item.Bought;
            }
            foreach (var item in s.Placed) placement.RestorePlaced(byId[item.Id], item.Position, item.Rotation);
            placement.RefreshEvaluation();
            Physics.SyncTransforms();
        }
    }
}
