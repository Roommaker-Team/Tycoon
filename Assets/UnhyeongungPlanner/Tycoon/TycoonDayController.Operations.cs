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
        private TycoonPalaceDoor tourEntrance;
        private bool tourEntranceClosePending;
        private TycoonOperations operations;
        private TycoonVisitors visitors;
        private TycoonCleaning cleaning;
        private TycoonRoof roof;
        private TycoonOperationsUI operationsUI;
        private TycoonDelivery delivery;
        private TycoonStaff staff;
        private TycoonWinterLandscape winterLandscape;
        private TycoonStreet street;
        private LineRenderer binRange;
        private Material binRangeMaterial;
        private TycoonSignPlacementZone signZone;
        private FurnitureInstance guidedSign;

        private void ConfigureOperations()
        {
            var ground = courtyardGround.GetComponent<PlacementSurface>();
            if (ground == null) ground = courtyardGround.AddComponent<PlacementSurface>();
            ground.IsSoil = true;
            operations = new TycoonOperations(operationConfig, placement);
            cleaning = new TycoonCleaning(operationConfig, operations, placement, transform, worldCamera.transform);
            winterLandscape = new TycoonWinterLandscape(operationConfig, visibility, transform, worldCamera.transform);
            if (operationConfig.StreetAsphalt != null)
            {
                var gate = gateTarget.bounds.center;
                gate.y = 0f;
                street = new TycoonStreet(operationConfig, transform, worldCamera, gate);
            }
            tourEntrance = TycoonPalaceEntrances.InstallNoandang(tourEntranceDoors, tourEntranceWall,
                tourEntranceCollision, tourOpenWall, tourOpenCollision);
            TycoonPalaceEntrances.InstallAdditional();
            var tours = new TycoonVisitorTours(operationConfig, operations, placement, tourSiteSign);
            visitors = new TycoonVisitors(operationConfig, cleaning, tours, transform);
            roof = new TycoonRoof(operationConfig, visibility, transform);
            delivery = new TycoonDelivery(operationConfig, operations, transform, worldCamera.transform, planner.Font);
            staff = new TycoonStaff(operationConfig, operations, cleaning, delivery, visitors, AdmitVisitor,
                transform, worldCamera.transform, planner.Font);
            placement.Catalogue = Array.ConvertAll(operationConfig.Catalogue, stock => stock.Furniture);
            placement.AvailableStock = operations.Available;
            placement.RequiresExposedSoil = operations.RequiresCourtyardSoil;
            placement.PlacementError = operations.PlacementError;
            placement.ValidPlacementHint = operations.ValidPlacementHint;
            // Keep all configured building stages available.
        }

        private void StartOperations()
        {
            operationsUI = new TycoonOperationsUI(transform, planner.Font, operationConfig, HideOperations,
                Purchase, PlaceStock, AdjustTicket, RepairRoof, ShowOrders, ShowSettlement, OrderFurniture,
                ShowStaff, HireStaff, ChangeStaffRole, ChangeStaffZone, BeginClosing);
            PrepareWeather();
        }

        private void PrepareWeather()
        {
            cleaning.StartDay(Day);
            var conditions = TycoonDayConditions.ForDay(Day);
            street?.SetSeason(conditions.CurrentSeason);
            winterLandscape.StartDay(conditions);
            street?.RefreshReflections();
        }

        private void TickOperations(float delta)
        {
            visitors.Tick(delta, Phase == DayPhase.Open);
            delivery.Tick(delta, Day, Phase == DayPhase.Open);
            cleaning.Tick(delta, Phase == DayPhase.Open);
            if (winterLandscape.Tick(delta)) street?.RefreshReflections();
            street?.Tick(player.transform.position, delta);
            cleaning.TickPlayerWork(delta, Phase != DayPhase.Closing && !IsInPlacement &&
                !operationsUI.Visible && Cursor.lockState == CursorLockMode.Locked, interactionDistance);
            if (Phase == DayPhase.Open) staff.Tick(delta);
            if (tourEntranceClosePending && (!tourEntrance.IsOpen || tourEntrance.TrySetOpen(false)))
                tourEntranceClosePending = false;
            if (Phase == DayPhase.Closing && visitors.InsideCount == 0) FinishClosing();
        }

        private void FinishClosing()
        {
            Phase = DayPhase.AfterClosing;
            // Settlement proceeds even while a player is standing in the doorway.
            tourEntranceClosePending = tourEntrance != null && tourEntrance.IsOpen && !tourEntrance.TrySetOpen(false);
            ShowOperations();
        }

        private bool HandleOperationsInput(Keyboard keys)
        {
            if (Phase == DayPhase.Closing && keys != null && keys.rKey.wasPressedThisFrame)
            {
                visitors.FinishDepartures();
                FinishClosing();
                return true;
            }
            if (keys != null && keys.bKey.wasPressedThisFrame && !PlacementController.IsTypingInUI())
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
            if (Phase == DayPhase.BeforeOpening) operationsUI.ShowShop(operations, Day);
            else ShowSettlement();
            SetCursorLocked(false);
        }

        private void ShowSettlement()
        {
            operationsUI.ShowReport(operations.Settle(Day), roof.IsDamaged);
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

        private void ShowStaff()
        {
            if (Phase == DayPhase.AfterClosing && operations.Report != null)
                operationsUI.ShowStaff(operations, staff);
        }

        private void HireStaff(TycoonStaff.Role role)
        {
            if (Phase == DayPhase.AfterClosing && staff.Hire(role)) ShowStaff();
        }

        private void ChangeStaffRole(int index)
        {
            if (Phase != DayPhase.AfterClosing) return;
            staff.ChangeRole(index);
            ShowStaff();
        }

        private void ChangeStaffZone(int index)
        {
            if (Phase != DayPhase.AfterClosing) return;
            staff.ChangeZone(index);
            ShowStaff();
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
            operationsUI.ShowShop(operations, Day, bought
                ? $"{furniture.DisplayName} 인수 완료. 상품 카드의 배치 버튼을 눌러 설치하세요."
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
            else if (!operations.IsKind(furniture, ItemKind.Sign))
            {
                orbit.SetView(operationConfig.RestArea, 7.5f, 325f, 71f);
            }
            placement.SelectFurniture(furniture);
        }

        private void AdjustTicket(int direction)
        {
            if (Phase != DayPhase.BeforeOpening) return;
            operations.AdjustAdmission(direction);
            operationsUI.ShowShop(operations, Day);
        }

        private void BeginClosing()
        {
            if (Phase != DayPhase.Open) return;
            if (operationsUI.ConfirmingClose) HideOperations();
            RemainingOpenSeconds = 0f;
            Phase = DayPhase.Closing;
            visitors.Close();
            staff.EndShift();
        }

        private bool AdmitVisitor()
        {
            if (Phase != DayPhase.Open || !visitors.CanAdmit || !operations.RecordAdmission()) return false;
            visitors.Admit();
            roof.CheckAfterAdmission(Day);
            return true;
        }

        private string OperationSummary()
        {
            var summary = Phase switch
            {
                DayPhase.BeforeOpening => PreparationSummary(),
                DayPhase.Open => $"대기 {visitors.QueueCount}명  ·  입장 {operations.Admitted}/{operations.OpeningDemand}명  ·  청소 {cleaning.TaskCount}건",
                DayPhase.Closing => $"퇴장 대기 {visitors.InsideCount}명  ·  마지막 손님 퇴장 후 정산",
                _ => $"입장 {operations.Admitted}명  ·  잔액 {operations.Cash:N0}원  ·  청소 {cleaning.TaskCount}건"
            };
            if (visitors.IncidentCount > 0) summary += $"  ·  노안당 관람 안내 {visitors.IncidentCount}건";
            if (roof.IsDamaged) summary += "  ·  노안당 기와 파손";
            return summary;
        }

        private string PreparationSummary()
        {
            int installed = operations.InstalledBasics;
            string summary = $"잔액 {operations.Cash:N0}원  ·  기본 물품 {installed}/{operations.RequiredCount}  ·  청소 {cleaning.TaskCount}건";
            if (Day != 1 || IsInPlacement || operationsUI.Visible) return summary;

            return summary + (installed < operations.RequiredCount
                ? "  ·  B로 현장 상점을 열어 필수품을 구매하고 배치하세요."
                : "  ·  정문을 바라보고 E로 개장하세요.");
        }

        private void UpdatePlacementGuides()
        {
            var preview = placement.Preview;
            if (IsInPlacement && preview != null && operations.IsKind(preview.Definition, ItemKind.Sign))
            {
                if (preview != guidedSign && !placement.IsMovingExisting)
                    orbit.SetView(operationConfig.SignArea, 7.5f, 325f, 71f);
                guidedSign = preview;
                signZone ??= new TycoonSignPlacementZone(transform, placement, operationConfig.SignArea);
                signZone.Show(preview);
            }
            else
            {
                guidedSign = null;
                signZone?.Hide();
            }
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
            winterLandscape?.Dispose();
            street?.Dispose();
            cleaning?.Dispose();
            visitors?.Dispose();
            roof?.Dispose();
            staff?.Dispose();
            delivery?.Dispose();
            if (binRangeMaterial != null) Destroy(binRangeMaterial);
            signZone?.Dispose();
        }
    }
}
