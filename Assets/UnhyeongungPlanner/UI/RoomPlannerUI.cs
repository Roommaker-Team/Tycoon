using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Unhyeongung.Placement
{
    /// <summary>Runtime uGUI shell. Assign the imported Korean TMP font and scene services before Start.</summary>
    [DisallowMultipleComponent]
    public sealed class RoomPlannerUI : MonoBehaviour
    {
        [Serializable]
        public sealed class BuildingStage
        {
            public string StageCode;
            public string BuildingName;
            [TextArea(1, 2)] public string Description;
            [Tooltip("해당 건물 바닥/마루 중심의 월드 좌표")]
            public Vector3 FocusPoint;
            [Min(1f), Tooltip("건물 중심으로부터 카메라까지의 거리")]
            public float Distance = 14f;
            [Tooltip("카메라 좌우 회전각")]
            public float Yaw = -35f;
            [Range(8f, 82f), Tooltip("카메라 상하 부감 각도 (상단 시점은 65~78 추천)")]
            public float Pitch = 70f;
            [Tooltip("이 스테이지(전각) 전용 배치 목표 목록")]
            public PlacementTarget[] Targets = Array.Empty<PlacementTarget>();
        }

        public TMP_FontAsset Font;
        public PlacementController Controller;
        public BuildingVisibility Visibility;
        public OrbitCameraController Orbit;
        [TextArea] public string SourceStatus = "공개 전시 자료를 참고한 게임용 배치입니다.";

        [Header("Stage Selection")]
        public bool ShowStageSelectOnStart = true;
        public BuildingStage[] Stages = new[]
        {
            new BuildingStage { StageCode = "STAGE 01", BuildingName = "노안당 서행각", Description = "노안당 서쪽에 위치한 행각 공간", FocusPoint = new Vector3(-34.26f, 1.15f, 6.83f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
            new BuildingStage { StageCode = "STAGE 02", BuildingName = "노안당", Description = "흥선대원군이 거처하던 사랑채 중심 건물", FocusPoint = new Vector3(-33.32f, 1.15f, -9.34f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
            new BuildingStage { StageCode = "STAGE 03", BuildingName = "노락당 남행각", Description = "노락당 남쪽을 감싸는 행각 공간", FocusPoint = new Vector3(-19.79f, 1.15f, -7.56f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
            new BuildingStage { StageCode = "STAGE 04", BuildingName = "노락당", Description = "운현궁의 중심 내당이자 가장 큰 안채", FocusPoint = new Vector3(-1.60f, 1.15f, -5.17f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
            new BuildingStage { StageCode = "STAGE 05", BuildingName = "노락당 북행각", Description = "노락당 북쪽에 자리한 행각 공간", FocusPoint = new Vector3(12.20f, 1.15f, -11.31f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
            new BuildingStage { StageCode = "STAGE 06", BuildingName = "이로당 동행각", Description = "이로당 동쪽에 연결된 행각 공간", FocusPoint = new Vector3(22.96f, 1.15f, -3.77f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
            new BuildingStage { StageCode = "STAGE 07", BuildingName = "이로당", Description = "안채 기능을 겸한 ㅁ자형 별당 건물", FocusPoint = new Vector3(32.97f, 1.15f, 1.44f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f }
        };

        // Keep transparency on backgrounds only so labels remain legible over the scene.
        readonly Color panelTint = new Color(0.018f, 0.022f, 0.026f, 0.78f);
        readonly Color modalBackdropTint = new Color(0.01f, 0.014f, 0.018f, 0.80f);
        readonly Color modalPanelTint = new Color(0.025f, 0.030f, 0.036f, 0.95f);
        readonly Color surfaceTint = new Color(0.10f, 0.11f, 0.12f, 0.58f);
        readonly Color textPrimary = new Color(0.96f, 0.97f, 0.98f, 1f);
        readonly Color textSecondary = new Color(0.76f, 0.79f, 0.81f, 1f);
        readonly Color accent = new Color(0.62f, 0.85f, 0.79f, 1f);
        readonly Color line = new Color(1f, 1f, 1f, 0.16f);
        readonly Color selectedTint = new Color(0.18f, 0.34f, 0.30f, 0.75f);

        RectTransform root, plannerHudRoot, catalogueContent, targetContent;
        RectTransform fullModalRoot, fullCatalogueContent;
        RectTransform stageModalRoot;
        TMP_Text catalogueCount, emptyCatalogue, completionTitleText, completionText, progressDetail, emptyTargetsText;
        TMP_Text fullCatalogueCount, fullEmptyCatalogue;
        TMP_Text statusText, selectionText, sourceText, roofText, wallText, targetToggleText;
        TMP_InputField sideSearchInput, modalSearchInput;
        UnityEngine.UI.Image progressFill;
        UnityEngine.UI.Button roofButton, wallButton, rotateLeft, rotateRight, confirm, cancel, delete, stageCloseButton;
        PlacementController boundController;
        BuildingVisibility boundVisibility;
        readonly List<Card> cards = new List<Card>();
        readonly List<Card> modalCards = new List<Card>();
        readonly List<StageCard> stageCards = new List<StageCard>();
        readonly List<TargetRow> targetRows = new List<TargetRow>();
        readonly List<UnityEngine.UI.Button> filters = new List<UnityEngine.UI.Button>();
        readonly List<UnityEngine.UI.Button> modalFilters = new List<UnityEngine.UI.Button>();
        int currentStageIndex = -1;
        string category = "전체";
        string searchQuery = "";
        bool syncingSearch;
        bool built;

        sealed class Card
        {
            public FurnitureDefinition Definition;
            public TMP_Text Details;
            public string DefaultDetails;
            public GameObject Root;
            public UnityEngine.UI.Image Background;
            public UnityEngine.UI.Button Button;
        }

        sealed class StageCard
        {
            public int Index;
            public UnityEngine.UI.Image Background;
            public UnityEngine.UI.Image AccentBar;
        }

        sealed class TargetRow
        {
            public PlacementTarget Target;
            public GameObject Root;
            public UnityEngine.UI.Button Button;
            public TMP_Text Name;
            public UnityEngine.UI.Image Background;
            public UnityEngine.UI.Image Accent;
        }

        void Start()
        {
            PreserveInitialNoandangTargets();
            BuildUI();
            RebuildCatalogue();
            RebuildTargetRows();
            BindServices();
            Refresh();

            bool isVerification = SceneManager.GetActiveScene().name == "InteractionVerification";
            if (ShowStageSelectOnStart && !isVerification && Stages != null && Stages.Length > 0)
                ShowStageSelect(open: true, canDismiss: currentStageIndex >= 0);
            else if (plannerHudRoot != null)
                plannerHudRoot.gameObject.SetActive(true);
        }

        /// <summary>
        /// Keeps the scene's existing PlacementController.Targets bound exclusively to Stage 02 (노안당)
        /// so other stages do not inherit 노안당's completion metrics or 3D silhouettes.
        /// </summary>
        void PreserveInitialNoandangTargets()
        {
            if (Controller == null || Controller.Targets == null || Controller.Targets.Length == 0 || Stages == null)
                return;

            int noandangIndex = -1;
            for (int i = 0; i < Stages.Length; ++i)
            {
                if (Stages[i] != null && Stages[i].BuildingName == "노안당")
                {
                    noandangIndex = i;
                    break;
                }
            }
            if (noandangIndex < 0 && Stages.Length > 1) noandangIndex = 1;
            if (noandangIndex < 0 || Stages[noandangIndex] == null) return;

            if (Stages[noandangIndex].Targets == null || Stages[noandangIndex].Targets.Length == 0)
            {
                Stages[noandangIndex].Targets = (PlacementTarget[])Controller.Targets.Clone();
            }
        }

        void Update()
        {
            if (!built) return;
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;

            if (fullModalRoot != null && fullModalRoot.gameObject.activeSelf)
            {
                SetFullCatalogueOpen(false);
                return;
            }
            if (stageCloseButton != null && stageCloseButton.gameObject.activeInHierarchy)
            {
                SetStageSelectOpen(false);
            }
        }

        void OnEnable()
        {
            if (!built) return;
            if (root != null) root.gameObject.SetActive(true);
            BindServices();
            Refresh();
        }

        void OnDisable()
        {
            Unbind();
            if (root != null) root.gameObject.SetActive(false);
        }

        void OnDestroy() { Unbind(); }

        void BindServices()
        {
            Unbind();
            boundController = Controller;
            boundVisibility = Visibility;
            if (boundController != null) boundController.Changed += Refresh;
            if (boundVisibility != null) boundVisibility.Changed += Refresh;
        }

        void Unbind()
        {
            if (boundController != null) boundController.Changed -= Refresh;
            if (boundVisibility != null) boundVisibility.Changed -= Refresh;
            boundController = null;
            boundVisibility = null;
        }

        void BuildUI()
        {
            if (built) return;
            EnsureEventSystem();
            root = Rect("RoomPlannerCanvas", transform);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = root.gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            // Shared gameplay HUD across all stages (hidden until a stage is chosen).
            plannerHudRoot = Rect("PlannerHUD", root);
            Fill(plannerHudRoot, 0, 0);

            var header = Rect("HeaderButtons", plannerHudRoot);
            Stretch(header, new Vector2(0, 1), Vector2.one, new Vector2(0, -88), Vector2.zero);
            var roof = Button(header, "지붕 표시", () => { if (Visibility != null) Visibility.SetRoofVisible(!Visibility.RoofVisible); }, false);
            AnchorRight(roof.GetComponent<RectTransform>(), -550, -24, 110, 40);
            roofButton = roof; roofText = roof.GetComponentInChildren<TMP_Text>();
            var wall = Button(header, "벽 표시", () => { if (Visibility != null) Visibility.SetWallsVisible(!Visibility.WallsVisible); }, false);
            AnchorRight(wall.GetComponent<RectTransform>(), -430, -24, 110, 40);
            wallButton = wall; wallText = wall.GetComponentInChildren<TMP_Text>();
            var targets = Button(header, "목표 표시", () => { if (Controller != null) { Controller.ShowTargets = !Controller.ShowTargets; Refresh(); } }, false);
            AnchorRight(targets.GetComponent<RectTransform>(), -304, -24, 116, 40);
            targetToggleText = targets.GetComponentInChildren<TMP_Text>();
            var stageBtn = Button(header, "스테이지 선택", () => SetStageSelectOpen(true), false);
            AnchorRight(stageBtn.GetComponent<RectTransform>(), -162, -24, 132, 40);
            var reset = Button(header, "시점 초기화", () => { if (Orbit != null) Orbit.ResetView(); }, true);
            AnchorRight(reset.GetComponent<RectTransform>(), -28, -24, 124, 40);

            var left = Panel("CataloguePanel", plannerHudRoot, panelTint, true);
            Stretch(left, new Vector2(0, 0), new Vector2(0, 1), new Vector2(24, 222), new Vector2(304, -24));
            Label(left, "배치할 물건", 24, textPrimary, new Vector2(20, -15), new Vector2(148, 46), FontStyles.Bold);
            var expandButton = Button(left, "전체 보기", () => SetFullCatalogueOpen(true), true);
            Top(expandButton.GetComponent<RectTransform>(), 172, -19, 88, 36);
            catalogueCount = Label(left, "", 18, textSecondary, new Vector2(20, -61), new Vector2(240, 34));
            string[] names = { "전체", "가구", "소품" };
            for (int i = 0; i < names.Length; ++i)
            {
                string name = names[i];
                var filter = Button(left, name, () => { category = name; ApplyFilter(); }, false);
                Top(filter.GetComponent<RectTransform>(), 20 + i * 80, -105, 72, 40);
                filters.Add(filter);
            }
            sideSearchInput = BuildSearchField(left, new Vector2(20, -157), new Vector2(240, 42));
            catalogueContent = Scroll(left, "Catalogue", new Vector2(14, 18), new Vector2(-14, -214));
            emptyCatalogue = Text(catalogueContent, "아직 배치할 물건이 없습니다.\n\n가구와 소품 프리팹을 가져오면\n이곳에서 선택할 수 있습니다.", 19, textSecondary);
            PreferredHeight(emptyCatalogue.gameObject, 270);
            emptyCatalogue.alignment = TextAlignmentOptions.TopLeft;
            emptyCatalogue.margin = new Vector4(10, 16, 10, 0);

            // Stage-specific completion & target list panel.
            var right = Panel("ProgressPanel", plannerHudRoot, panelTint, true);
            Stretch(right, new Vector2(1, 0), Vector2.one, new Vector2(-264, 222), new Vector2(-24, -112));
            completionTitleText = Label(right, "배치 완성도", 22, textPrimary, new Vector2(20, -15), new Vector2(200, 44), FontStyles.Bold);
            completionText = Label(right, "—", 49, accent, new Vector2(20, -56), new Vector2(200, 98), FontStyles.Bold);
            var track = Panel("ProgressTrack", right, line, false);
            Top(track, 20, -160, 200, 6);
            progressFill = Image(Rect("ProgressFill", track), accent);
            Stretch(progressFill.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            progressFill.type = UnityEngine.UI.Image.Type.Simple;
            progressDetail = Label(right, "목표 배치 검토 중", 18, textSecondary, new Vector2(20, -178), new Vector2(200, 36));
            Label(right, "목표 목록", 19, textPrimary, new Vector2(20, -220), new Vector2(200, 36), FontStyles.Bold);
            targetContent = Scroll(right, "Targets", new Vector2(14, 18), new Vector2(-14, -270));
            emptyTargetsText = Text(targetContent, "이 전각의 배치 목표가\n아직 등록되지 않았습니다.\n\n자유롭게 가구를 배치해\n공간을 꾸며 보세요.", 17, textSecondary);
            PreferredHeight(emptyTargetsText.gameObject, 150);
            emptyTargetsText.alignment = TextAlignmentOptions.TopLeft;
            emptyTargetsText.margin = new Vector4(6, 10, 6, 0);

            var footer = Panel("PlacementDock", plannerHudRoot, panelTint, true);
            Stretch(footer, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 198));
            var footerLine = Panel("Divider", footer, line, false);
            Stretch(footerLine, new Vector2(0, 1), Vector2.one, new Vector2(24, -1), new Vector2(-24, 0));
            selectionText = Label(footer, "물건을 선택해 시작하세요", 24, textPrimary, new Vector2(28, -12), new Vector2(700, 46), FontStyles.Bold);
            statusText = Label(footer, "", 19, textSecondary, new Vector2(28, -61), new Vector2(1516, 34));
            sourceText = Label(footer, "", 18, textSecondary, new Vector2(28, -98), new Vector2(1516, 32));
            Label(footer, "WASD / 가운데 버튼 이동  ·  우클릭 회전  ·  휠 확대  |  Q / E 가구 회전  ·  Esc 취소", 18, textPrimary,
                new Vector2(28, -132), new Vector2(1516, 32));
            var credit = Text(footer, "3D 에셋 · 국가유산청 / KOREA HERITAGE SERVICE", 18, textSecondary);
            AnchorRight(credit.rectTransform, -28, -165, 650, 30);
            credit.alignment = TextAlignmentOptions.Right;
            rotateLeft = Button(footer, "왼쪽 회전", () => { if (Controller != null) Controller.Rotate(-Controller.RotationStep); }, false);
            AnchorRight(rotateLeft.GetComponent<RectTransform>(), -482, -16, 120, 40);
            rotateRight = Button(footer, "오른쪽 회전", () => { if (Controller != null) Controller.Rotate(Controller.RotationStep); }, false);
            AnchorRight(rotateRight.GetComponent<RectTransform>(), -352, -16, 120, 40);
            confirm = Button(footer, "배치 확정", () => { if (Controller != null) Controller.Confirm(); }, true);
            AnchorRight(confirm.GetComponent<RectTransform>(), -216, -16, 126, 40);
            cancel = Button(footer, "취소", () => { if (Controller != null) Controller.Cancel(); }, false);
            AnchorRight(cancel.GetComponent<RectTransform>(), -122, -16, 84, 40);
            delete = Button(footer, "삭제", () => { if (Controller != null) Controller.DeleteSelected(); }, false);
            AnchorRight(delete.GetComponent<RectTransform>(), -28, -16, 84, 40);

            BuildFullCatalogueModal();
            BuildStageSelectModal();
            built = true;
        }

        void BuildStageSelectModal()
        {
            stageModalRoot = Panel("StageSelectModal", root, modalBackdropTint, true);
            Fill(stageModalRoot, 0, 0);

            var window = Panel("StageWindow", stageModalRoot, modalPanelTint, true);
            Stretch(window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-620, -340), new Vector2(620, 340));

            Label(window, "운현궁 실내 배치 · 건물 선택", 30, textPrimary, new Vector2(36, -26), new Vector2(620, 48), FontStyles.Bold);
            Label(window, "배치를 진행할 운현궁 전각을 선택하세요. 선택 시 해당 건물 상단 시점으로 이동합니다.", 19, textSecondary,
                new Vector2(36, -76), new Vector2(920, 34));

            stageCloseButton = Button(window, "돌아가기", () => SetStageSelectOpen(false), false);
            AnchorRight(stageCloseButton.GetComponent<RectTransform>(), -36, -30, 124, 42);

            var divider = Panel("StageDivider", window, line, false);
            Stretch(divider, new Vector2(0, 1), Vector2.one, new Vector2(36, -124), new Vector2(-36, -123));

            stageCards.Clear();
            if (Stages != null)
            {
                const int columns = 4;
                const float cardWidth = 276f;
                const float cardHeight = 224f;
                const float gapX = 18f;
                const float gapY = 18f;
                const float startX = 36f;
                const float startY = -148f;

                for (int i = 0; i < Stages.Length; ++i)
                {
                    var stage = Stages[i];
                    int col = i % columns;
                    int row = i / columns;
                    float x = startX + col * (cardWidth + gapX);
                    float y = startY - row * (cardHeight + gapY);

                    var card = Panel("StageCard_" + (i + 1), window, surfaceTint, false);
                    Top(card, x, y, cardWidth, cardHeight);

                    var bg = card.GetComponent<UnityEngine.UI.Image>();
                    bg.raycastTarget = true;
                    var btn = card.gameObject.AddComponent<UnityEngine.UI.Button>();
                    btn.targetGraphic = bg;
                    StyleButton(btn);
                    int capturedIndex = i;
                    btn.onClick.AddListener(() => SelectStage(capturedIndex));

                    var accentBar = Image(Rect("AccentBar", card), line);
                    Stretch(accentBar.rectTransform, new Vector2(0, 1), Vector2.one, Vector2.zero, new Vector2(0, -4));

                    string code = string.IsNullOrWhiteSpace(stage.StageCode) ? $"STAGE {i + 1:00}" : stage.StageCode;
                    Label(card, code, 16, accent, new Vector2(20, -18), new Vector2(236, 26), FontStyles.Bold);
                    Label(card, stage.BuildingName, 24, textPrimary, new Vector2(20, -48), new Vector2(236, 40), FontStyles.Bold);

                    var desc = Label(card, stage.Description, 17, textSecondary, new Vector2(20, -94), new Vector2(236, 72));
                    desc.alignment = TextAlignmentOptions.TopLeft;

                    var enterTag = Label(card, "상단 시점으로 이동  →", 16, accent, new Vector2(20, -180), new Vector2(236, 28), FontStyles.Bold);
                    enterTag.alignment = TextAlignmentOptions.MidlineRight;

                    stageCards.Add(new StageCard { Index = i, Background = bg, AccentBar = accentBar });
                }
            }

            var footerNote = Label(window, "3D 에셋 · 국가유산청 / KOREA HERITAGE SERVICE   |   상단 '스테이지 선택' 버튼으로 언제든 건물을 변경할 수 있습니다.",
                16, textSecondary, new Vector2(36, -632), new Vector2(1168, 30));
            footerNote.alignment = TextAlignmentOptions.MidlineLeft;

            stageModalRoot.gameObject.SetActive(false);
        }

        public void SetStageSelectOpen(bool open) => ShowStageSelect(open, canDismiss: true);

        void ShowStageSelect(bool open, bool canDismiss)
        {
            if (stageModalRoot == null) return;
            if (open)
            {
                if (Controller != null && Controller.Preview != null)
                    Controller.Cancel();
                SetFullCatalogueOpen(false);
            }

            stageModalRoot.gameObject.SetActive(open);
            if (plannerHudRoot != null)
                plannerHudRoot.gameObject.SetActive(!open);

            if (stageCloseButton != null)
                stageCloseButton.gameObject.SetActive(canDismiss);

            if (open) UpdateStageCardVisuals();
        }

        public void SelectStage(int index)
        {
            if (Stages == null || index < 0 || index >= Stages.Length) return;
            currentStageIndex = index;
            var stage = Stages[index];

            if (Orbit != null)
                Orbit.SetView(stage.FocusPoint, stage.Distance, stage.Yaw, stage.Pitch, true);

            // Swap only the stage-specific target set so completion UI and 3D target markers are separated per stage.
            if (Controller != null)
            {
                Controller.Targets = stage.Targets ?? Array.Empty<PlacementTarget>();
                Controller.RefreshEvaluation();
            }

            if (Unhyeongung.UI.StageDirectionIndicator.Instance != null)
            {
                Unhyeongung.UI.StageDirectionIndicator.Instance.SetTarget(stage.BuildingName, stage.FocusPoint);
            }

            SourceStatus = $"{stage.BuildingName} · 상단 배치 시점";
            UpdateStageCardVisuals();
            SetStageSelectOpen(false);
            Refresh();
        }

        void UpdateStageCardVisuals()
        {
            foreach (var card in stageCards)
            {
                bool active = card.Index == currentStageIndex;
                card.Background.color = active ? selectedTint : surfaceTint;
                card.AccentBar.color = active ? accent : line;
            }
        }

        void BuildFullCatalogueModal()
        {
            fullModalRoot = Panel("FullCatalogueModal", root, modalBackdropTint, true);
            Fill(fullModalRoot, 0, 0);

            var backdropButton = fullModalRoot.GetComponentInChildren<UnityEngine.UI.RawImage>().gameObject.AddComponent<UnityEngine.UI.Button>();
            backdropButton.transition = UnityEngine.UI.Selectable.Transition.None;
            backdropButton.onClick.AddListener(() => SetFullCatalogueOpen(false));

            var window = Panel("ModalWindow", fullModalRoot, modalPanelTint, true);
            Stretch(window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-680, -390), new Vector2(680, 390));

            Label(window, "전체 배치 물건 도감", 28, textPrimary, new Vector2(32, -22), new Vector2(320, 46), FontStyles.Bold);
            fullCatalogueCount = Label(window, "", 19, textSecondary, new Vector2(32, -68), new Vector2(420, 32));

            string[] names = { "전체", "가구", "소품" };
            for (int i = 0; i < names.Length; ++i)
            {
                string name = names[i];
                var filter = Button(window, name, () => { category = name; ApplyFilter(); }, false);
                Top(filter.GetComponent<RectTransform>(), 360 + i * 96, -26, 86, 42);
                modalFilters.Add(filter);
            }

            modalSearchInput = BuildSearchField(window, new Vector2(670, -26), new Vector2(340, 42));

            var closeButton = Button(window, "닫기 (Esc)", () => SetFullCatalogueOpen(false), false);
            AnchorRight(closeButton.GetComponent<RectTransform>(), -32, -26, 128, 42);

            var divider = Panel("ModalDivider", window, line, false);
            Stretch(divider, new Vector2(0, 1), Vector2.one, new Vector2(32, -112), new Vector2(-32, -111));

            fullCatalogueContent = GridScroll(window, "FullCatalogueGrid", new Vector2(32, 28), new Vector2(-32, -126),
                new Vector2(246, 224), new Vector2(16, 16));

            fullEmptyCatalogue = Text(window, "조건에 맞는 물건이 없습니다.\n다른 분류를 선택하거나 검색어를 지워 주세요.", 21, textSecondary);
            Stretch(fullEmptyCatalogue.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(32, 28), new Vector2(-32, -126));
            fullEmptyCatalogue.alignment = TextAlignmentOptions.Center;
            fullEmptyCatalogue.gameObject.SetActive(false);

            fullModalRoot.gameObject.SetActive(false);
        }

        public void SetFullCatalogueOpen(bool open)
        {
            if (fullModalRoot == null) return;
            fullModalRoot.gameObject.SetActive(open);
            if (open)
            {
                ApplyFilter();
                Refresh();
            }
        }

        /// <summary>Call after replacing catalogue/target references or SourceStatus at runtime.</summary>
        public void Refresh()
        {
            if (!built) return;
            if (boundController != Controller || boundVisibility != Visibility) BindServices();
            if (!CatalogueMatches()) RebuildCatalogue();
            if (!TargetsMatch()) RebuildTargetRows();
            bool preview = Controller != null && Controller.Preview != null;
            string selectedName = Controller != null && Controller.SelectedDefinition != null ? Controller.SelectedDefinition.DisplayName : "";
            Set(selectionText, preview ? selectedName + (Controller.IsMovingExisting ? "  ·  이동 중" : "  ·  배치 중") : "물건을 선택해 시작하세요");
            Set(statusText, Controller != null ? Controller.Status : "배치 시스템 연결을 기다리고 있습니다.");
            Set(sourceText, SourceStatus);
            rotateLeft.interactable = rotateRight.interactable = cancel.interactable = delete.interactable = preview;
            confirm.interactable = preview && Controller.CanPlace;

            string stageTitle = (Stages != null && currentStageIndex >= 0 && currentStageIndex < Stages.Length && Stages[currentStageIndex] != null)
                ? Stages[currentStageIndex].BuildingName + " 완성도"
                : "배치 완성도";
            Set(completionTitleText, stageTitle);

            int approved = Controller != null ? Controller.ApprovedTargetCount : 0;
            int complete = Controller != null ? Controller.CompletedTargets : 0;
            Set(completionText, approved > 0 ? Mathf.RoundToInt(Controller.Completion * 100f) + "%" : "—");
            Set(progressDetail, approved > 0 ? "완료 가구 " + complete + " / " + approved + "개" : "배치 목표 설정 대기");
            progressFill.rectTransform.anchorMax = new Vector2(approved > 0 ? Mathf.Clamp01(Controller.Completion) : 0f, 1f);
            if (emptyTargetsText != null)
                emptyTargetsText.gameObject.SetActive(targetRows.Count == 0);

            foreach (var row in targetRows)
            {
                bool scorable = row.Target != null && row.Target.IsScorable;
                bool done = scorable && Controller != null && Controller.IsCompleted(row.Target);
                row.Button.interactable = CanSelectTarget(row.Target);
                row.Background.color = done ? selectedTint : surfaceTint;
                row.Name.color = done ? accent : textPrimary;
                row.Accent.color = done ? accent : line;
            }
            UpdateCardSelections(cards);
            UpdateCardSelections(modalCards);
            roofButton.interactable = Visibility != null && HasRenderer(Visibility.RoofRenderers);
            wallButton.interactable = Visibility != null && HasRenderer(Visibility.WallRenderers);
            Set(roofText, !roofButton.interactable ? "지붕 대기" : Visibility.RoofVisible ? "지붕 숨기기" : "지붕 표시");
            Set(wallText, !wallButton.interactable ? "벽 대기" : Visibility.WallsVisible ? "벽 숨기기" : "벽 표시");
            Set(targetToggleText, Controller != null && Controller.ShowTargets ? "목표 숨기기" : "목표 표시");
        }

        void UpdateCardSelections(List<Card> targetCards)
        {
            foreach (var card in targetCards)
            {
                bool selected = Controller != null && Controller.SelectedDefinition == card.Definition;
                card.Background.color = selected ? selectedTint : surfaceTint;
                var stock = Controller != null ? Controller.AvailableStock : null;
                int available = stock != null && card.Definition != null ? stock(card.Definition) : 0;
                card.Button.interactable = card.Definition != null && card.Definition.Prefab != null && (stock == null || available > 0);
                Set(card.Details, stock == null ? card.DefaultDetails : available > 0 ? $"배치 가능 {available}개" : "배치 가능 재고 없음");
            }
        }

        bool CatalogueMatches()
        {
            int count = Controller != null && Controller.Catalogue != null ? Controller.Catalogue.Length : 0;
            if (count != cards.Count || count != modalCards.Count) return false;
            for (int i = 0; i < count; ++i)
                if (cards[i].Definition != Controller.Catalogue[i]) return false;
            return true;
        }

        void RebuildCatalogue()
        {
            foreach (var card in cards) { card.Root.SetActive(false); Destroy(card.Root); }
            cards.Clear();
            foreach (var card in modalCards) { card.Root.SetActive(false); Destroy(card.Root); }
            modalCards.Clear();

            if (Controller != null && Controller.Catalogue != null)
            {
                for (int i = 0; i < Controller.Catalogue.Length; ++i)
                {
                    var definition = Controller.Catalogue[i];
                    cards.Add(CreateSideCard(definition, i + 1));
                    modalCards.Add(CreateModalCard(definition, i + 1));
                }
            }
            ApplyFilter();
        }

        Card CreateSideCard(FurnitureDefinition definition, int order)
        {
            var cardRoot = Panel("FurnitureCard", catalogueContent, surfaceTint, false);
            PreferredHeight(cardRoot.gameObject, 108);
            var button = cardRoot.gameObject.AddComponent<UnityEngine.UI.Button>();
            var background = cardRoot.GetComponent<UnityEngine.UI.Image>();
            background.raycastTarget = true;
            button.targetGraphic = background;
            StyleButton(button);
            var captured = definition;
            button.onClick.AddListener(() => { if (Controller != null) Controller.SelectFurniture(captured); });

            var iconRoot = Panel("Icon", cardRoot, panelTint, false);
            Top(iconRoot, 10, -22, 60, 60);
            PopulateIcon(iconRoot, definition, order, 22);

            var title = Label(cardRoot, definition != null ? definition.DisplayName : "연결되지 않은 항목", 19, textPrimary,
                new Vector2(82, -8), new Vector2(150, 64), FontStyles.Bold);
            title.alignment = TextAlignmentOptions.TopLeft;
            string category = definition != null && definition.Prefab != null ? definition.Category : "프리팹 연결 대기";
            var details = Label(cardRoot, category, 17, textSecondary, new Vector2(82, -74), new Vector2(150, 31));
            return new Card { Definition = definition, Root = cardRoot.gameObject, Background = background, Button = button,
                Details = details, DefaultDetails = category };
        }

        Card CreateModalCard(FurnitureDefinition definition, int order)
        {
            var cardRoot = Panel("ModalFurnitureCard", fullCatalogueContent, surfaceTint, false);
            var button = cardRoot.gameObject.AddComponent<UnityEngine.UI.Button>();
            var background = cardRoot.GetComponent<UnityEngine.UI.Image>();
            background.raycastTarget = true;
            button.targetGraphic = background;
            StyleButton(button);
            var captured = definition;
            button.onClick.AddListener(() =>
            {
                if (Controller != null) Controller.SelectFurniture(captured);
                SetFullCatalogueOpen(false);
            });

            var iconRoot = Panel("Icon", cardRoot, panelTint, false);
            Top(iconRoot, 16, -16, 214, 112);
            PopulateIcon(iconRoot, definition, order, 28);

            var title = Label(cardRoot, definition != null ? definition.DisplayName : "연결되지 않은 항목", 19, textPrimary,
                new Vector2(16, -138), new Vector2(214, 46), FontStyles.Bold);
            title.alignment = TextAlignmentOptions.TopLeft;

            string meta = "프리팹 연결 대기";
            if (definition != null && definition.Prefab != null)
            {
                Vector3 cm = definition.Footprint * 100f;
                meta = $"{definition.Category}  ·  {cm.x:0}×{cm.z:0}×{cm.y:0}cm";
            }
            var details = Label(cardRoot, meta, 16, textSecondary, new Vector2(16, -186), new Vector2(214, 28));
            return new Card { Definition = definition, Root = cardRoot.gameObject, Background = background, Button = button,
                Details = details, DefaultDetails = meta };
        }

        void PopulateIcon(RectTransform iconRoot, FurnitureDefinition definition, int order, float fallbackFontSize)
        {
            if (definition != null && definition.Icon != null)
            {
                var icon = Image(Rect("Thumbnail", iconRoot), Color.white);
                icon.sprite = definition.Icon;
                icon.preserveAspect = true;
                Fill(icon.rectTransform, 6, 6);
            }
            else
            {
                var index = Text(iconRoot, order.ToString("00"), fallbackFontSize, accent);
                Fill(index.rectTransform, 0, 0);
                index.alignment = TextAlignmentOptions.Center;
            }
        }

        TMP_InputField BuildSearchField(RectTransform parent, Vector2 position, Vector2 dimensions)
        {
            var fieldRoot = Panel("CatalogueSearch", parent, surfaceTint, false);
            Top(fieldRoot, position.x, position.y, dimensions.x, dimensions.y);
            fieldRoot.gameObject.SetActive(false);
            var background = fieldRoot.GetComponent<UnityEngine.UI.Image>();
            background.raycastTarget = true;
            var viewport = Rect("TextArea", fieldRoot);
            Fill(viewport, 10, 5);
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var placeholder = Text(viewport, "물건 이름 검색…", 18, textSecondary);
            Fill(placeholder.rectTransform, 0, 0);
            var value = Text(viewport, "", 18, textPrimary);
            Fill(value.rectTransform, 0, 0);
            value.textWrappingMode = TextWrappingModes.NoWrap;
            value.overflowMode = TextOverflowModes.Overflow;
            var input = fieldRoot.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = background;
            input.textViewport = viewport;
            input.textComponent = value;
            input.richText = false;
            input.placeholder = placeholder;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = 100;
            input.customCaretColor = true;
            input.caretColor = textPrimary;
            input.selectionColor = new Color(accent.r, accent.g, accent.b, 0.3f);
            input.onValueChanged.AddListener(query =>
            {
                if (syncingSearch) return;
                syncingSearch = true;
                searchQuery = query.Trim();
                if (sideSearchInput != null && sideSearchInput != input) sideSearchInput.text = query;
                if (modalSearchInput != null && modalSearchInput != input) modalSearchInput.text = query;
                syncingSearch = false;
                ApplyFilter();
            });
            fieldRoot.gameObject.SetActive(true);
            return input;
        }

        void ApplyFilter()
        {
            int visible = FilterCardList(cards);
            FilterCardList(modalCards);

            emptyCatalogue.gameObject.SetActive(visible == 0);
            Set(emptyCatalogue, cards.Count == 0
                ? "아직 배치할 물건이 없습니다.\n\n가구와 소품 프리팹을 가져오면\n이곳에서 선택할 수 있습니다."
                : searchQuery.Length > 0
                    ? "검색 결과가 없습니다.\n다른 이름으로 검색해 주세요."
                    : "이 분류에 등록된 물건이 없습니다.");

            if (fullEmptyCatalogue != null)
                fullEmptyCatalogue.gameObject.SetActive(visible == 0);

            Set(catalogueCount, visible + "개 항목  ·  클릭해 선택");
            Set(fullCatalogueCount, "총 " + cards.Count + "개 중 " + visible + "개 표시  ·  카드를 클릭하면 바로 배치합니다");

            if (catalogueContent != null) catalogueContent.anchoredPosition = Vector2.zero;
            if (fullCatalogueContent != null) fullCatalogueContent.anchoredPosition = Vector2.zero;

            UpdateFilterButtons(filters);
            UpdateFilterButtons(modalFilters);
        }

        int FilterCardList(List<Card> targetCards)
        {
            int visible = 0;
            foreach (var card in targetCards)
            {
                bool matchesCategory = category == "전체" || (card.Definition != null && card.Definition.Category == category);
                bool matchesSearch = searchQuery.Length == 0 || (card.Definition != null &&
                    (card.Definition.DisplayName ?? "").IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) >= 0);
                bool show = matchesCategory && matchesSearch;
                card.Root.SetActive(show);
                if (show) ++visible;
            }
            return visible;
        }

        void UpdateFilterButtons(List<UnityEngine.UI.Button> targetFilters)
        {
            foreach (var filter in targetFilters)
            {
                bool selected = filter.GetComponentInChildren<TMP_Text>().text == category;
                filter.GetComponent<UnityEngine.UI.Image>().color = selected ? selectedTint : surfaceTint;
                filter.GetComponentInChildren<TMP_Text>().color = selected ? accent : textPrimary;
            }
        }

        bool TargetsMatch()
        {
            int count = Controller != null && Controller.Targets != null ? Controller.Targets.Length : 0;
            if (targetRows.Count != count) return false;
            for (int i = 0; i < count; ++i) if (targetRows[i].Target != Controller.Targets[i]) return false;
            return true;
        }

        void RebuildTargetRows()
        {
            foreach (var row in targetRows) { row.Root.SetActive(false); Destroy(row.Root); }
            targetRows.Clear();
            if (Controller == null || Controller.Targets == null) return;
            foreach (var target in Controller.Targets)
            {
                var row = Panel("TargetRow", targetContent, surfaceTint, false);
                var layout = row.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
                layout.padding = new RectOffset(13, 13, 8, 8);
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                var background = row.GetComponent<UnityEngine.UI.Image>();
                background.raycastTarget = true;
                var button = row.gameObject.AddComponent<UnityEngine.UI.Button>();
                button.targetGraphic = background;
                StyleButton(button);
                button.interactable = CanSelectTarget(target);
                var capturedTarget = target;
                button.onClick.AddListener(() =>
                {
                    if (CanSelectTarget(capturedTarget)) Controller.SelectFurniture(capturedTarget.Furniture);
                });
                var accent = Image(Rect("State", row), line);
                accent.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
                Stretch(accent.rectTransform, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(3, 0));
                var title = Text(row, target != null && target.Furniture != null ? target.Furniture.DisplayName : "목표 연결 대기",
                    18, textPrimary);
                title.fontStyle = FontStyles.Bold;
                title.alignment = TextAlignmentOptions.TopLeft;
                targetRows.Add(new TargetRow { Target = target, Root = row.gameObject, Button = button, Name = title, Background = background, Accent = accent });
            }
        }

        bool CanSelectTarget(PlacementTarget target) => Controller != null && target != null &&
            target.IsScorable && target.Furniture.Prefab != null;

        void EnsureEventSystem()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) eventSystem = FindAnyObjectByType<EventSystem>();
            if (eventSystem == null) eventSystem = new GameObject("PlannerEventSystem", typeof(EventSystem)).GetComponent<EventSystem>();
            foreach (var other in FindObjectsByType<EventSystem>())
                if (other != eventSystem) other.enabled = false;
            foreach (var module in eventSystem.GetComponents<BaseInputModule>())
                if (!(module is InputSystemUIInputModule)) module.enabled = false;
            var input = eventSystem.GetComponent<InputSystemUIInputModule>();
            if (input == null) input = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            input.enabled = true;
            if (input.actionsAsset == null) input.AssignDefaultActions();
        }

        RectTransform Scroll(RectTransform parent, string name, Vector2 min, Vector2 max)
        {
            var scrollRoot = Rect(name, parent); Stretch(scrollRoot, Vector2.zero, Vector2.one, min, max);
            var scroll = scrollRoot.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = false; scroll.vertical = true; scroll.scrollSensitivity = 30;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            var viewport = Rect("Viewport", scrollRoot); Fill(viewport, 0, 0);
            Image(viewport, Color.white);
            viewport.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
            var surface = viewport.GetComponent<UnityEngine.UI.Image>(); surface.raycastTarget = true;
            var content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 9; layout.padding = new RectOffset(2, 2, 2, 2);
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = content;
            return content;
        }

        RectTransform GridScroll(RectTransform parent, string name, Vector2 min, Vector2 max, Vector2 cellSize, Vector2 spacing)
        {
            var scrollRoot = Rect(name, parent); Stretch(scrollRoot, Vector2.zero, Vector2.one, min, max);
            var scroll = scrollRoot.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = false; scroll.vertical = true; scroll.scrollSensitivity = 36;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            var viewport = Rect("Viewport", scrollRoot); Fill(viewport, 0, 0);
            Image(viewport, Color.white);
            viewport.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
            var surface = viewport.GetComponent<UnityEngine.UI.Image>(); surface.raycastTarget = true;
            var content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            var grid = content.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.cellSize = cellSize;
            grid.spacing = spacing;
            grid.padding = new RectOffset(2, 2, 4, 12);
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            var fitter = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = content;
            return content;
        }

        RectTransform Panel(string name, Transform parent, Color color, bool blockWorld)
        {
            var rect = Rect(name, parent); Image(rect, color);
            if (blockWorld)
            {
                var shield = Rect("InteractivePanelSurface", rect); Fill(shield, 0, 0);
                var input = shield.gameObject.AddComponent<UnityEngine.UI.RawImage>();
                input.color = new Color(1, 1, 1, 0.001f);
                input.raycastTarget = true;
            }
            return rect;
        }

        UnityEngine.UI.Button Button(Transform parent, string label, Action action, bool primary)
        {
            var rect = Rect(label, parent); var background = Image(rect, primary ? selectedTint : surfaceTint);
            background.raycastTarget = true;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = background;
            StyleButton(button);
            button.onClick.AddListener(() => action());
            var text = Text(rect, label, 18, primary ? accent : textPrimary);
            text.alignment = TextAlignmentOptions.Center; Fill(text.rectTransform, 5, 2);
            return button;
        }

        static void StyleButton(UnityEngine.UI.Button button)
        {
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1.15f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1.25f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.45f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;
        }

        TMP_Text Label(Transform parent, string value, float size, Color color, Vector2 position, Vector2 dimensions, FontStyles style = FontStyles.Normal)
        {
            var text = Text(parent, value, size, color); Top(text.rectTransform, position.x, position.y, dimensions.x, dimensions.y);
            text.fontStyle = style; return text;
        }

        TMP_Text Text(Transform parent, string value, float size, Color color)
        {
            var rect = Rect("Text", parent); var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) text.font = Font;
            text.text = value; text.fontSize = size; text.color = color; text.raycastTarget = false;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;
            return text;
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); return rect;
        }

        static UnityEngine.UI.Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false; return image;
        }

        static void Top(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
        }

        static void AnchorRight(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.one; rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
        }

        static void Stretch(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = min; rect.anchorMax = max; rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin; rect.offsetMax = offsetMax;
        }

        static void Fill(RectTransform rect, float x, float y) { Stretch(rect, Vector2.zero, Vector2.one, new Vector2(x, y), new Vector2(-x, -y)); }
        static void PreferredHeight(GameObject go, float value) { var layout = go.AddComponent<UnityEngine.UI.LayoutElement>(); layout.minHeight = value; layout.preferredHeight = value; }
        static void Set(TMP_Text text, string value) { if (text != null && text.text != value) text.text = value ?? ""; }
        static bool HasRenderer(Renderer[] items) { if (items == null) return false; foreach (var item in items) if (item != null) return true; return false; }

        [ContextMenu("코드 기본값으로 스테이지 목록 초기화")]
        private void ResetStagesToCodeDefaults()
        {
            var preservedNoandang = (Stages != null && Stages.Length > 1 && Stages[1] != null && Stages[1].Targets != null && Stages[1].Targets.Length > 0)
                ? Stages[1].Targets
                : (Controller != null ? Controller.Targets : Array.Empty<PlacementTarget>());

            Stages = new[]
            {
                new BuildingStage { StageCode = "STAGE 01", BuildingName = "노안당 서행각", Description = "노안당 서쪽에 위치한 행각 공간", FocusPoint = new Vector3(-34.26f, 1.15f, 6.83f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
                new BuildingStage { StageCode = "STAGE 02", BuildingName = "노안당", Description = "흥선대원군이 거처하던 사랑채 중심 건물", FocusPoint = new Vector3(-33.32f, 1.15f, -9.34f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
                new BuildingStage { StageCode = "STAGE 03", BuildingName = "노락당 남행각", Description = "노락당 남쪽을 감싸는 행각 공간", FocusPoint = new Vector3(-19.79f, 1.15f, -7.56f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
                new BuildingStage { StageCode = "STAGE 04", BuildingName = "노락당", Description = "운현궁의 중심 내당이자 가장 큰 안채", FocusPoint = new Vector3(-1.60f, 1.15f, -5.17f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
                new BuildingStage { StageCode = "STAGE 05", BuildingName = "노락당 북행각", Description = "노락당 북쪽에 자리한 행각 공간", FocusPoint = new Vector3(12.20f, 1.15f, -11.31f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
                new BuildingStage { StageCode = "STAGE 06", BuildingName = "이로당 동행각", Description = "이로당 동쪽에 연결된 행각 공간", FocusPoint = new Vector3(22.96f, 1.15f, -3.77f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f },
                new BuildingStage { StageCode = "STAGE 07", BuildingName = "이로당", Description = "안채 기능을 겸한 ㅁ자형 별당 건물", FocusPoint = new Vector3(32.97f, 1.15f, 1.44f), Distance = 11.00f, Yaw = 325.0f, Pitch = 60.0f }
            };
        }
    }
}
