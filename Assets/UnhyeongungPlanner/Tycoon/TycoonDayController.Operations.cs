using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Unhyeongung.Placement;
using ItemKind = Unhyeongung.Tycoon.TycoonOperationConfig.ItemKind;

namespace Unhyeongung.Tycoon
{
    public sealed partial class TycoonDayController
    {
        [SerializeField] private TycoonOperationConfig operationConfig;
        [SerializeField] private GameObject courtyardGround;
        [SerializeField] private GameObject[] tourEntranceDoors = Array.Empty<GameObject>();
        [SerializeField] private MeshFilter tourEntranceWall;
        [SerializeField] private MeshCollider tourEntranceCollision;
        [SerializeField] private Mesh tourOpenWall;
        [SerializeField] private Mesh tourOpenCollision;
        [SerializeField] private Renderer tourSiteSign;
        private Mesh closedTourWall, closedTourCollision;
        private TycoonOperations operations;
        private TycoonVisitors visitors;
        private TycoonCleaning cleaning;
        private TycoonRoof roof;
        private TycoonOperationsUI operationsUI;
        private TycoonDelivery delivery;
        private LineRenderer binRange;
        private Material binRangeMaterial;

        private void ConfigureOperations()
        {
            var ground = courtyardGround.GetComponent<PlacementSurface>();
            if (ground == null) courtyardGround.AddComponent<PlacementSurface>();
            operations = new TycoonOperations(operationConfig, placement);
            cleaning = new TycoonCleaning(operationConfig, operations, placement, transform);
            if (tourEntranceWall != null) closedTourWall = tourEntranceWall.sharedMesh;
            if (tourEntranceCollision != null) closedTourCollision = tourEntranceCollision.sharedMesh;
            var tours = new TycoonVisitorTours(operationConfig, operations, placement, tourSiteSign);
            visitors = new TycoonVisitors(operationConfig, cleaning, tours, transform);
            roof = new TycoonRoof(operationConfig, visibility, transform);
            delivery = new TycoonDelivery(operationConfig, operations, transform, worldCamera.transform, planner.Font);
            placement.Catalogue = Array.ConvertAll(operationConfig.Catalogue, stock => stock.Furniture);
            placement.AvailableStock = operations.Available;
            placement.PlacementError = operations.PlacementError;
            placement.ValidPlacementHint = operations.ValidPlacementHint;
            planner.Stages = Array.FindAll(planner.Stages, stage => stage != null && stage.BuildingName == "노안당");
        }

        private void StartOperations()
        {
            operationsUI = new TycoonOperationsUI(transform, planner.Font, operationConfig, HideOperations,
                Purchase, PlaceStock, AdjustTicket, RepairRoof, ShowOrders, ShowSettlement, OrderFurniture);
            cleaning.StartDay(true);
        }

        private int Appeal() => operations.Appeal(cleaning.CleanScore, roof.AppealPenalty);

        private void TickOperations(float delta)
        {
            visitors.Tick(delta, Phase == DayPhase.Open);
            delivery.Tick(delta, Day, Phase == DayPhase.Open);
            if (Phase != DayPhase.Closing || visitors.InsideCount != 0) return;
            Phase = DayPhase.AfterClosing;
            SetTourEntranceOpen(false);
            ShowOperations();
        }

        private bool HandleOperationsInput(Keyboard keys)
        {
            if (keys != null && keys.bKey.wasPressedThisFrame)
            {
                if (operationsUI.Visible) HideOperations();
                else ShowOperations();
                return true;
            }
            if (!operationsUI.Visible) return false;
            if (keys != null && keys.escapeKey.wasPressedThisFrame) HideOperations();
            return true;
        }

        private void ShowOperations()
        {
            if (Phase != DayPhase.BeforeOpening && Phase != DayPhase.AfterClosing) return;
            if (IsInPlacement) ExitPlacement();
            if (Phase == DayPhase.BeforeOpening) operationsUI.ShowShop(operations, Day, Appeal());
            else ShowSettlement();
            SetCursorLocked(false);
        }

        private void ShowSettlement()
        {
            operationsUI.ShowReport(operations.Settle(Day, Appeal()), roof.IsDamaged);
        }

        private void ShowOrders()
        {
            if (Phase != DayPhase.AfterClosing || operations.Report == null) return;
            operationsUI.ShowOrders(operations, delivery, Day);
        }

        private void OrderFurniture(TycoonOperationConfig.StockItem item)
        {
            if (Phase != DayPhase.AfterClosing || !delivery.TryOrder(item, Day)) return;
            ShowOrders();
        }

        private void RepairRoof()
        {
            if (Phase != DayPhase.AfterClosing || !roof.IsDamaged ||
                !operations.TryPayForRepair(operationConfig.RoofRepairCost)) return;
            roof.Repair();
            ShowSettlement();
        }

        private void HideOperations()
        {
            operationsUI.Hide();
            SetCursorLocked(true);
        }

        private void Purchase(FurnitureDefinition furniture)
        {
            if (Phase != DayPhase.BeforeOpening) return;
            bool bought = operations.TryBuy(furniture);
            operationsUI.ShowShop(operations, Day, Appeal(), bought
                ? $"{furniture.DisplayName} 인수 완료. 오른쪽 배치 버튼을 눌러 설치하세요."
                : "현장 재고와 잔액을 확인해 주세요.");
        }

        private void PlaceStock(FurnitureDefinition furniture)
        {
            if (!CanEnterPlacement || operations.Available(furniture) <= 0) return;
            operationsUI.Hide();
            if (!TryEnterPlacement()) return;
            if (operations.IsKind(furniture, ItemKind.Exhibition))
            {
                orbit.SetView(new Vector3(-33.32f, 1.15f, -9.34f), 8f, 325f, 69f);
                visibility.SetRoofVisible(false);
                visibility.SetWallsVisible(false);
            }
            else
            {
                Vector3 focus = operations.IsKind(furniture, ItemKind.Sign) ? operationConfig.SignArea : operationConfig.RestArea;
                orbit.SetView(focus, 7.5f, 325f, 71f);
            }
            placement.SelectFurniture(furniture);
        }

        private void AdjustTicket(int direction)
        {
            if (Phase != DayPhase.BeforeOpening) return;
            operations.AdjustAdmission(direction);
            operationsUI.ShowShop(operations, Day, Appeal());
        }

        private void BeginClosing()
        {
            if (Phase != DayPhase.Open) return;
            RemainingOpenSeconds = 0f;
            Phase = DayPhase.Closing;
            visitors.Close();
        }

        private void SetTourEntranceOpen(bool open)
        {
            foreach (var door in tourEntranceDoors)
                if (door != null) door.SetActive(!open);
            if (tourEntranceWall != null && tourOpenWall != null)
                tourEntranceWall.sharedMesh = open ? tourOpenWall : closedTourWall;
            if (tourEntranceCollision != null && tourOpenCollision != null)
                tourEntranceCollision.sharedMesh = open ? tourOpenCollision : closedTourCollision;
            Physics.SyncTransforms();
        }

        private void AdmitVisitor()
        {
            if (Phase != DayPhase.Open || !visitors.CanAdmit || !operations.RecordAdmission()) return;
            visitors.Admit();
            roof.CheckAfterAdmission(Day);
        }

        private string OperationSummary()
        {
            var summary = Phase switch
            {
                DayPhase.BeforeOpening => $"잔액 {operations.Cash:N0}원  ·  기본 물품 {operations.InstalledBasics}/{operations.RequiredCount}  ·  청소 {cleaning.TaskCount}건",
                DayPhase.Open => $"대기 {visitors.QueueCount}명  ·  입장 {operations.Admitted}/{operations.OpeningDemand}명  ·  청소 {cleaning.TaskCount}건",
                DayPhase.Closing => $"퇴장 대기 {visitors.InsideCount}명  ·  마지막 손님 퇴장 후 정산",
                _ => $"입장 {operations.Admitted}명  ·  잔액 {operations.Cash:N0}원  ·  청소 {cleaning.TaskCount}건"
            };
            if (visitors.IncidentCount > 0) summary += $"  ·  노안당 관람 안내 {visitors.IncidentCount}건";
            if (roof.IsDamaged) summary += "  ·  노안당 기와 파손";
            return summary;
        }

        private void UpdateBinRange()
        {
            var preview = placement.Preview;
            bool show = IsInPlacement && preview != null && placement.HasPlacementSurface &&
                operations.IsKind(preview.Definition, ItemKind.Bin);
            if (!show)
            {
                if (binRange != null) binRange.enabled = false;
                return;
            }
            if (binRange == null)
            {
                var circle = new GameObject("쓰레기통 영향 범위");
                circle.transform.SetParent(transform, false);
                binRange = circle.AddComponent<LineRenderer>();
                binRange.useWorldSpace = false;
                binRange.positionCount = 48;
                binRange.loop = true;
                binRange.widthMultiplier = .028f;
                binRange.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                binRangeMaterial = new Material(placement.TargetMaterial) {color = new Color(.2f, .9f, .7f)};
                binRange.sharedMaterial = binRangeMaterial;
                for (int i = 0; i < binRange.positionCount; ++i)
                {
                    float angle = i * Mathf.PI * 2f / binRange.positionCount;
                    binRange.SetPosition(i, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * TycoonCleaning.BinRadius);
                }
            }
            binRange.transform.position = preview.transform.TransformPoint(preview.Definition.PivotToBase) + Vector3.up * .035f;
            binRange.enabled = true;
        }

        private void OnDestroy()
        {
            cleaning?.Dispose();
            visitors?.Dispose();
            roof?.Dispose();
            delivery?.Dispose();
            if (binRangeMaterial != null) Destroy(binRangeMaterial);
        }
    }
}
