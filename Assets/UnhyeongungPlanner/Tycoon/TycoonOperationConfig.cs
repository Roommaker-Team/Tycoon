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

        [Serializable]
        public struct SnowSection
        {
            public string Label;
            public Vector3 Center;
            public Vector2 Size;
        }

        [Min(1)] public int StartingFunds = 60000;
        [Min(1)] public int DefaultAdmission = 3000;
        [Min(1)] public int FirstDayVisitors = 16;
        [Min(1)] public int BaseDailyVisitors = 34;
        [Min(1)] public int DailyVisitorLimit = 48;
        [Min(0.5f)] public float ArrivalInterval = 3.5f;
        [Min(1)] public int QueueCapacity = 12;
        public StockItem[] Catalogue = Array.Empty<StockItem>();
        public GameObject[] VisitorPrefabs = Array.Empty<GameObject>();
        public GameObject[] StaffPrefabs = Array.Empty<GameObject>();
        public Vector3 QueueHead = TycoonSitePlan.GateCenter + new Vector3(-1.25f, .155f, 2.85f);
        public Vector3[] TourRoute = Array.Empty<Vector3>();
        public Vector3 RestArea = new Vector3(-41.5f, 0f, -8f);
        public Vector3 SignArea = new Vector3(-40f, 0f, -9.7f);
        public Vector3[] LeafAreas = Array.Empty<Vector3>();
        public Material FallenLeafCover;
        public Texture2D LeafMoundTexture;
        public Texture2D LeafSackTexture;
        [Min(1)] public int LeafMoundThreshold = 36;
        public SnowSection[] SnowSections = Array.Empty<SnowSection>();
        public Texture2D SnowTexture;
        public Shader SnowCoatShader, WinterFoliageShader;
        public Texture2D StreetAsphalt, StreetPavers, PalaceSidewalkGranite;
        public Texture2D CourtyardDirt;
        public Texture2D CourtyardSand;
        public Mesh CourtyardWallTile;
        public Texture2D PalaceTimber;
        public Texture2D PalaceGatePlaque;
        public Texture2D StreetLeafSpray, StreetBark, HedgeLeaves;
        public Texture2D FacadeGranite, ClayBrick, PrecastPanels, MineralPlaster;
        public Texture2D FacadeGraniteNormal, ClayBrickNormal, PrecastPanelsNormal, MineralPlasterNormal;
        public Shader FacadeGlassShader;
        public TextAsset NamsanElevation;
        public Shader NamsanShader;
        public AudioClip StreetTraffic, CourtyardAmbience;
        [Min(1)] public int MaxCleaningTasks = 8;
        public int ExhibitWaypoint;
        public Vector3 InteriorStop;
        public Vector3 SlipperStation, RestrictedSpot, TouchSpot, RoofPatch;
        public TycoonDeliveryVehicle DeliveryTruck;
        [SerializeField, Tooltip("Metres north of the public gate along Samil-daero.")]
        private float deliveryStartStation = -36f;
        [SerializeField, Tooltip("Metres north of the public gate along Samil-daero.")]
        private float deliveryParkingStation = -17f;
        public Vector3 DeliveryStart => DeliveryLanePoint(deliveryStartStation);
        public Vector3 DeliveryParking => DeliveryLanePoint(deliveryParkingStation);
        public Vector3 DeliveryHandoff = TycoonSitePlan.GateCenter + new Vector3(-21.5f, .156f, 2.65f);
        [Min(0f)] public float DeliveryDelay = 12f;
        [Min(1)] public int StaffHiringCost = 8000;
        public bool EnableRoofDamage;
        [Min(1)] public int RoofRepairCost = 8000;
        [Range(0f, 1f)] public float LaterRoofDamageChance = .12f;

        private static Vector3 DeliveryLanePoint(float station)
        {
            float streetZ = TycoonSitePlan.StreetLocal(TycoonSitePlan.GateCenter).z + station;
            float laneX = TycoonSitePlan.LaneX(streetZ, true, 0);
            return TycoonSitePlan.StreetPoint(new Vector3(laneX, .017f, streetZ));
        }
    }
}
