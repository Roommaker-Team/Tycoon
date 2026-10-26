using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Unhyeongung.Placement
{
    /// <summary>Runtime uGUI shell. Assign the imported Korean TMP font and scene services before Start.</summary>
    [DisallowMultipleComponent]
    public sealed class RoomPlannerUI : MonoBehaviour
    {
        public TMP_FontAsset Font;
        public PlacementController Controller;
        public BuildingVisibility Visibility;
        public OrbitCameraController Orbit;
        [TextArea] public string SourceStatus = "공개 전시 자료를 참고한 게임용 배치입니다.";

        // Keep transparency on backgrounds only so labels remain legible over the scene.
        readonly Color panelTint = new Color(0.018f, 0.022f, 0.026f, 0.62f);
        readonly Color surfaceTint = new Color(0.10f, 0.11f, 0.12f, 0.42f);
        readonly Color textPrimary = new Color(0.96f, 0.97f, 0.98f, 1f);
        readonly Color textSecondary = new Color(0.76f, 0.79f, 0.81f, 1f);
        readonly Color accent = new Color(0.62f, 0.85f, 0.79f, 1f);
        readonly Color line = new Color(1f, 1f, 1f, 0.16f);
        readonly Color selectedTint = new Color(0.18f, 0.34f, 0.30f, 0.58f);

        RectTransform root, catalogueContent, targetContent;
        TMP_Text catalogueCount, emptyCatalogue, completionText, progressDetail;
        TMP_Text statusText, selectionText, sourceText, roofText, wallText, targetToggleText;
        UnityEngine.UI.Image progressFill;
        UnityEngine.UI.Button roofButton, wallButton, rotateLeft, rotateRight, confirm, cancel, delete;
        PlacementController boundController;
        BuildingVisibility boundVisibility;
        readonly List<Card> cards = new List<Card>();
        readonly List<TargetRow> targetRows = new List<TargetRow>();
        readonly List<UnityEngine.UI.Button> filters = new List<UnityEngine.UI.Button>();
        string category = "전체";
        string searchQuery = "";
        bool built;

        sealed class Card
        {
            public FurnitureDefinition Definition;
            public GameObject Root;
            public UnityEngine.UI.Image Background;
            public UnityEngine.UI.Button Button;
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
            BuildUI();
            RebuildCatalogue();
            RebuildTargetRows();
            BindServices();
            Refresh();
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

            var header = Rect("HeaderButtons", root);
            Stretch(header, new Vector2(0, 1), Vector2.one, new Vector2(0, -88), Vector2.zero);
            var roof = Button(header, "지붕 표시", () => { if (Visibility != null) Visibility.SetRoofVisible(!Visibility.RoofVisible); }, false);
            AnchorRight(roof.GetComponent<RectTransform>(), -430, -24, 120, 40);
            roofButton = roof; roofText = roof.GetComponentInChildren<TMP_Text>();
            var wall = Button(header, "벽 표시", () => { if (Visibility != null) Visibility.SetWallsVisible(!Visibility.WallsVisible); }, false);
            AnchorRight(wall.GetComponent<RectTransform>(), -300, -24, 120, 40);
            wallButton = wall; wallText = wall.GetComponentInChildren<TMP_Text>();
            var targets = Button(header, "목표 표시", () => { if (Controller != null) { Controller.ShowTargets = !Controller.ShowTargets; Refresh(); } }, false);
            AnchorRight(targets.GetComponent<RectTransform>(), -170, -24, 120, 40);
            targetToggleText = targets.GetComponentInChildren<TMP_Text>();
            var reset = Button(header, "시점 초기화", () => { if (Orbit != null) Orbit.ResetView(); }, true);
            AnchorRight(reset.GetComponent<RectTransform>(), -28, -24, 132, 40);

            var left = Panel("CataloguePanel", root, panelTint, true);
            Stretch(left, new Vector2(0, 0), new Vector2(0, 1), new Vector2(24, 222), new Vector2(304, -24));
            Label(left, "배치할 물건", 24, textPrimary, new Vector2(20, -15), new Vector2(240, 46), FontStyles.Bold);
            catalogueCount = Label(left, "", 18, textSecondary, new Vector2(20, -61), new Vector2(240, 34));
            string[] names = { "전체", "가구", "소품" };
            for (int i = 0; i < names.Length; ++i)
            {
                string name = names[i];
                var filter = Button(left, name, () => { category = name; ApplyFilter(); }, false);
                Top(filter.GetComponent<RectTransform>(), 20 + i * 80, -105, 72, 40);
                filters.Add(filter);
            }
            BuildSearchField(left);
            catalogueContent = Scroll(left, "Catalogue", new Vector2(14, 18), new Vector2(-14, -214));
            emptyCatalogue = Text(catalogueContent, "아직 배치할 물건이 없습니다.\n\n가구와 소품 프리팹을 가져오면\n이곳에서 선택할 수 있습니다.", 19, textSecondary);
            PreferredHeight(emptyCatalogue.gameObject, 270);
            emptyCatalogue.alignment = TextAlignmentOptions.TopLeft;
            emptyCatalogue.margin = new Vector4(10, 16, 10, 0);

            var right = Panel("ProgressPanel", root, panelTint, true);
            Stretch(right, new Vector2(1, 0), Vector2.one, new Vector2(-264, 222), new Vector2(-24, -112));
            Label(right, "배치 완성도", 22, textPrimary, new Vector2(20, -15), new Vector2(200, 44), FontStyles.Bold);
            completionText = Label(right, "—", 49, accent, new Vector2(20, -56), new Vector2(200, 98), FontStyles.Bold);
            var track = Panel("ProgressTrack", right, line, false);
            Top(track, 20, -160, 200, 6);
            progressFill = Image(Rect("ProgressFill", track), accent);
            Stretch(progressFill.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            progressFill.type = UnityEngine.UI.Image.Type.Simple;
            progressDetail = Label(right, "목표 배치 검토 중", 18, textSecondary, new Vector2(20, -178), new Vector2(200, 36));
            Label(right, "목표 목록", 19, textPrimary, new Vector2(20, -220), new Vector2(200, 36), FontStyles.Bold);
            targetContent = Scroll(right, "Targets", new Vector2(14, 18), new Vector2(-14, -270));

            var footer = Panel("PlacementDock", root, panelTint, true);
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
            built = true;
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
            int approved = Controller != null ? Controller.ApprovedTargetCount : 0;
            int complete = Controller != null ? Controller.CompletedTargets : 0;
            Set(completionText, approved > 0 ? Mathf.RoundToInt(Controller.Completion * 100f) + "%" : "—");
            Set(progressDetail, approved > 0 ? "완료 가구 " + complete + " / " + approved + "개" : "배치 목표 설정 대기");
            progressFill.rectTransform.anchorMax = new Vector2(approved > 0 ? Mathf.Clamp01(Controller.Completion) : 0f, 1f);
            foreach (var row in targetRows)
            {
                bool scorable = row.Target != null && row.Target.IsScorable;
                bool done = scorable && Controller != null && Controller.IsCompleted(row.Target);
                row.Button.interactable = CanSelectTarget(row.Target);
                row.Background.color = done ? selectedTint : surfaceTint;
                row.Name.color = done ? accent : textPrimary;
                row.Accent.color = done ? accent : line;
            }
            foreach (var card in cards)
            {
                bool selected = Controller != null && Controller.SelectedDefinition == card.Definition;
                card.Background.color = selected ? selectedTint : surfaceTint;
                card.Button.interactable = card.Definition != null && card.Definition.Prefab != null;
            }
            roofButton.interactable = Visibility != null && HasRenderer(Visibility.RoofRenderers);
            wallButton.interactable = Visibility != null && HasRenderer(Visibility.WallRenderers);
            Set(roofText, !roofButton.interactable ? "지붕 대기" : Visibility.RoofVisible ? "지붕 숨기기" : "지붕 표시");
            Set(wallText, !wallButton.interactable ? "벽 대기" : Visibility.WallsVisible ? "벽 숨기기" : "벽 표시");
            Set(targetToggleText, Controller != null && Controller.ShowTargets ? "목표 숨기기" : "목표 표시");
        }

        bool CatalogueMatches()
        {
            int count = Controller != null && Controller.Catalogue != null ? Controller.Catalogue.Length : 0;
            if (count != cards.Count) return false;
            for (int i = 0; i < count; ++i) if (cards[i].Definition != Controller.Catalogue[i]) return false;
            return true;
        }

        void RebuildCatalogue()
        {
            foreach (var card in cards) { card.Root.SetActive(false); Destroy(card.Root); }
            cards.Clear();
            if (Controller != null && Controller.Catalogue != null)
                foreach (var definition in Controller.Catalogue)
                {
                    var cardRoot = Panel("FurnitureCard", catalogueContent, surfaceTint, false);
                    PreferredHeight(cardRoot.gameObject, 108);
                    var button = cardRoot.gameObject.AddComponent<UnityEngine.UI.Button>();
                    var background = cardRoot.GetComponent<UnityEngine.UI.Image>();
                    background.raycastTarget = true; // Interactive card button.
                    button.targetGraphic = background;
                    StyleButton(button);
                    var captured = definition;
                    button.onClick.AddListener(() => { if (Controller != null) Controller.SelectFurniture(captured); });
                    var iconRoot = Panel("Icon", cardRoot, panelTint, false);
                    Top(iconRoot, 10, -22, 60, 60);
                    if (definition != null && definition.Icon != null)
                    {
                        var icon = Image(Rect("Thumbnail", iconRoot), Color.white);
                        icon.sprite = definition.Icon; icon.preserveAspect = true;
                        Fill(icon.rectTransform, 4, 4);
                    }
                    else
                    {
                        var index = Text(iconRoot, (cards.Count + 1).ToString("00"), 22, accent);
                        Fill(index.rectTransform, 0, 0); index.alignment = TextAlignmentOptions.Center;
                    }
                    var title = Label(cardRoot, definition != null ? definition.DisplayName : "연결되지 않은 항목", 19, textPrimary,
                        new Vector2(82, -8), new Vector2(150, 64), FontStyles.Bold);
                    title.alignment = TextAlignmentOptions.TopLeft;
                    Label(cardRoot, definition != null && definition.Prefab != null ? definition.Category : "프리팹 연결 대기",
                        18, textSecondary, new Vector2(82, -74), new Vector2(150, 31));
                    cards.Add(new Card { Definition = definition, Root = cardRoot.gameObject, Background = background, Button = button });
                }
            ApplyFilter();
        }

        void BuildSearchField(RectTransform parent)
        {
            var fieldRoot = Panel("CatalogueSearch", parent, surfaceTint, false);
            Top(fieldRoot, 20, -157, 240, 42);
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
            // Disable rich text on the input itself so IME composition does not inject <u> tags.
            // This also synchronizes the text component's rich-text setting.
            input.richText = false;
            input.placeholder = placeholder;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = 100;
            input.customCaretColor = true;
            input.caretColor = textPrimary;
            input.selectionColor = new Color(accent.r, accent.g, accent.b, 0.3f);
            input.onValueChanged.AddListener(query =>
            {
                searchQuery = query.Trim();
                ApplyFilter();
            });
            fieldRoot.gameObject.SetActive(true);
        }

        void ApplyFilter()
        {
            int visible = 0;
            foreach (var card in cards)
            {
                bool matchesCategory = category == "전체" || (card.Definition != null && card.Definition.Category == category);
                bool matchesSearch = searchQuery.Length == 0 || (card.Definition != null &&
                    (card.Definition.DisplayName ?? "").IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) >= 0);
                bool show = matchesCategory && matchesSearch;
                card.Root.SetActive(show);
                if (show) ++visible;
            }
            emptyCatalogue.gameObject.SetActive(visible == 0);
            Set(emptyCatalogue, cards.Count == 0 ? "아직 배치할 물건이 없습니다.\n\n가구와 소품 프리팹을 가져오면\n이곳에서 선택할 수 있습니다." : searchQuery.Length > 0 ? "검색 결과가 없습니다.\n다른 이름으로 검색해 주세요." : "이 분류에 등록된 물건이 없습니다.");
            Set(catalogueCount, visible + "개 항목  ·  클릭해 선택");
            // A narrowed result must be visible even if the previous list was scrolled down.
            catalogueContent.anchoredPosition = Vector2.zero;
            foreach (var filter in filters)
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
            // This transparent interactive surface captures scrolling even between cards.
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

        RectTransform Panel(string name, Transform parent, Color color, bool blockWorld)
        {
            var rect = Rect(name, parent); Image(rect, color);
            if (blockWorld)
            {
                var shield = Rect("InteractivePanelSurface", rect); Fill(shield, 0, 0);
                var input = shield.gameObject.AddComponent<UnityEngine.UI.RawImage>();
                input.color = new Color(1, 1, 1, 0.001f);
                input.raycastTarget = true; // Intentional input catcher, not decorative artwork.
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
            // uGUI multiplies these state colors with the translucent background tint.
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
    }
}
