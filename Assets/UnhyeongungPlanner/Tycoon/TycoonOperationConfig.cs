using System;
using UnityEngine;
using Unhyeongung.Placement;

namespace Unhyeongung.Tycoon
{
    [CreateAssetMenu(menuName = "Unhyeongung/Tycoon Operation")]
    public sealed class TycoonOperationConfig : ScriptableObject
    {
        public enum ItemKind { Exhibition, Bin, Bench, Sign }

        [Serializable]
        public sealed class StockItem
        {
            public FurnitureDefinition Furniture;
            public ItemKind Kind;
            [Min(1)] public int Price;
            [Min(1)] public int Stock = 1;
            public bool RequiredForOpening;
        }

        [Min(1)] public int StartingFunds = 60000;
        [Min(1)] public int DefaultAdmission = 3000;
        [Min(1)] public int FirstDayVisitors = 8;
        [Min(1)] public int DailyVisitorLimit = 24;
        [Min(0.5f)] public float ArrivalInterval = 5f;
        public StockItem[] Catalogue = Array.Empty<StockItem>();
        public GameObject[] VisitorPrefabs = Array.Empty<GameObject>();
        public Vector3 QueueHead = new Vector3(-23.5f, 0f, 15.4f);
        public Vector3[] TourRoute = Array.Empty<Vector3>();
        public Vector3 RestArea = new Vector3(-41.5f, 0f, -8f);
        public Vector3 SignArea = new Vector3(-40f, 0f, -9.7f);
        public Vector3[] LeafAreas = Array.Empty<Vector3>();
    }
}
