using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Unhyeongung.UI
{
    /// <summary>
    /// 현재 목표 스테이지의 방향(화면 내 추적 / 화면 외곽 회전 화살표)과 거리를 배경 박스 없이 깔끔하게 표시하는 동적 HUD.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StageDirectionIndicator : MonoBehaviour
    {
        public static StageDirectionIndicator Instance { get; private set; }

        [Header("References")]
        [Tooltip("비워두면 Camera.main을 자동으로 사용합니다.")]
        public Camera TargetCamera;
        [Tooltip("거리 계산 기준 트랜스폼 (비워두면 TargetCamera 위치를 기준으로 계산)")]
        public Transform PlayerTransform;
        [Tooltip("프로젝트 한글 TMP 폰트 (NotoKorean 등)")]
        public TMP_FontAsset Font;

        [Header("Target Settings")]
        public string CurrentStageName = "노안당";
        public Transform TargetTransform;
        public Vector3 TargetWorldPosition;
        [Tooltip("건물 바닥 좌표 기준 위쪽 오프셋(m)")]
        public float VerticalOffset = 2.2f;

        [Header("Behavior & Layout")]
        [Tooltip("높이(Y) 차이를 제외한 수평 거리(m)로 표시")]
        public bool UseHorizontalDistance = true;
        [Tooltip("화면 가장자리 여백(px)")]
        public float EdgePadding = 76f;
        [Tooltip("목표 도착 판정 거리(m)")]
        public float ArrivalDistance = 4.0f;
        [Tooltip("도착 시 마커 자동 숨김 여부")]
        public bool HideWhenArrived = false;
        [Range(1f, 30f)]
        public float SmoothSpeed = 16f;

        // 텍스트 및 화살표 컬러 팔레트
        readonly Color textPrimary = new Color(0.98f, 0.99f, 1.0f, 1f);
        readonly Color textSecondary = new Color(0.88f, 0.91f, 0.93f, 1f);
        readonly Color accentMint = new Color(0.62f, 0.88f, 0.81f, 1f);
        readonly Color shadowTint = new Color(0.02f, 0.03f, 0.04f, 0.82f);

        GameObject canvasRootGo;
        Canvas hudCanvas;
        RectTransform canvasRect;
        RectTransform markerRoot;
        RectTransform arrowRect;
        Image arrowImage;
        TMP_Text stageNameText;
        TMP_Text distanceText;
        Texture2D generatedArrowTex;
        Sprite generatedArrowSprite;

        bool hasTarget;
        bool initializedPosition;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            BuildRuntimeUI();

            if (TargetTransform != null || TargetWorldPosition != Vector3.zero)
                hasTarget = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (canvasRootGo != null) Destroy(canvasRootGo);
            if (generatedArrowSprite != null) Destroy(generatedArrowSprite);
            if (generatedArrowTex != null) Destroy(generatedArrowTex);
        }

        /// <summary>
        /// 월드 좌표 기준으로 현재 스테이지 목표를 변경합니다.
        /// </summary>
        public void SetTarget(string stageName, Vector3 worldPosition)
        {
            CurrentStageName = stageName;
            TargetTransform = null;
            TargetWorldPosition = worldPosition;
            hasTarget = true;
            initializedPosition = false;
            if (markerRoot != null) markerRoot.gameObject.SetActive(true);
        }

        /// <summary>
        /// 특정 건물/오브젝트 Transform을 추적하도록 목표를 변경합니다.
        /// </summary>
        public void SetTarget(string stageName, Transform target)
        {
            CurrentStageName = stageName;
            TargetTransform = target;
            hasTarget = target != null;
            initializedPosition = false;
            if (markerRoot != null) markerRoot.gameObject.SetActive(hasTarget);
        }

        public void ClearTarget()
        {
            hasTarget = false;
            TargetTransform = null;
            if (markerRoot != null) markerRoot.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!hasTarget || markerRoot == null) return;

            Camera cam = TargetCamera != null ? TargetCamera : Camera.main;
            if (cam == null) return;

            Vector3 basePos = TargetTransform != null ? TargetTransform.position : TargetWorldPosition;
            Vector3 worldTarget = basePos + Vector3.up * VerticalOffset;

            // 1. 거리 계산
            Vector3 originPos = PlayerTransform != null ? PlayerTransform.position : cam.transform.position;
            float distance = UseHorizontalDistance
                ? Vector2.Distance(new Vector2(originPos.x, originPos.z), new Vector2(basePos.x, basePos.z))
                : Vector3.Distance(originPos, basePos);

            bool arrived = distance <= ArrivalDistance;
            if (HideWhenArrived && arrived)
            {
                if (markerRoot.gameObject.activeSelf) markerRoot.gameObject.SetActive(false);
                return;
            }
            if (!markerRoot.gameObject.activeSelf) markerRoot.gameObject.SetActive(true);

            // 2. 카메라 로컬 좌표로 전방/후방 판별 및 화면 투영
            Vector3 localPos = cam.transform.InverseTransformPoint(worldTarget);
            bool isBehind = localPos.z < 0f;

            float screenW = Screen.width;
            float screenH = Screen.height;
            Vector2 screenCenter = new Vector2(screenW * 0.5f, screenH * 0.5f);

            Vector2 targetScreenPos;
            bool isOnScreen = false;

            if (!isBehind)
            {
                Vector3 projected = cam.WorldToScreenPoint(worldTarget);
                targetScreenPos = new Vector2(projected.x, projected.y);

                isOnScreen = targetScreenPos.x >= EdgePadding &&
                             targetScreenPos.x <= screenW - EdgePadding &&
                             targetScreenPos.y >= EdgePadding &&
                             targetScreenPos.y <= screenH - EdgePadding;
            }
            else
            {
                Vector2 rearDir = new Vector2(localPos.x, localPos.y);
                if (rearDir.sqrMagnitude < 0.0001f) rearDir = Vector2.down;
                targetScreenPos = screenCenter + rearDir.normalized * Mathf.Max(screenW, screenH);
            }

            // 3. 화면 외곽 클램핑 및 화살표 회전 각도 계산
            Vector2 finalScreenPos;
            float arrowAngleDeg;

            if (isOnScreen)
            {
                finalScreenPos = targetScreenPos;
                arrowAngleDeg = 180f;
            }
            else
            {
                Vector2 dirFromCenter = (targetScreenPos - screenCenter).normalized;
                if (dirFromCenter.sqrMagnitude < 0.0001f) dirFromCenter = Vector2.down;

                float halfW = Mathf.Max(40f, screenW * 0.5f - EdgePadding);
                float halfH = Mathf.Max(40f, screenH * 0.5f - EdgePadding);

                float scaleX = Mathf.Abs(dirFromCenter.x) > 0.0001f ? halfW / Mathf.Abs(dirFromCenter.x) : float.MaxValue;
                float scaleY = Mathf.Abs(dirFromCenter.y) > 0.0001f ? halfH / Mathf.Abs(dirFromCenter.y) : float.MaxValue;
                float scale = Mathf.Min(scaleX, scaleY);

                finalScreenPos = screenCenter + dirFromCenter * scale;
                arrowAngleDeg = Mathf.Atan2(dirFromCenter.y, dirFromCenter.x) * Mathf.Rad2Deg - 90f;
            }

            // 4. 스크린 좌표 -> Canvas 로컬 좌표 변환 및 부드러운 보간
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, finalScreenPos, null, out Vector2 localCanvasPos))
            {
                if (!initializedPosition)
                {
                    markerRoot.anchoredPosition = localCanvasPos;
                    initializedPosition = true;
                }
                else
                {
                    markerRoot.anchoredPosition = Vector2.Lerp(markerRoot.anchoredPosition, localCanvasPos, Time.deltaTime * SmoothSpeed);
                }
            }

            // 5. 화살표 방향 및 텍스트 갱신
            arrowRect.localRotation = Quaternion.Euler(0f, 0f, arrowAngleDeg);
            arrowImage.color = arrived ? accentMint : (isOnScreen ? textPrimary : accentMint);

            string displayName = string.IsNullOrWhiteSpace(CurrentStageName) ? "목표 지점" : CurrentStageName;
            if (stageNameText.text != displayName)
                stageNameText.text = displayName;

            string distLabel = arrived ? "도착 완료" : $"{Mathf.RoundToInt(distance)}m";
            if (distanceText.text != distLabel)
                distanceText.text = distLabel;

            distanceText.color = arrived ? accentMint : textSecondary;
        }

        void BuildRuntimeUI()
        {
            canvasRootGo = new GameObject("StageWayfinderCanvas");
            canvasRect = canvasRootGo.AddComponent<RectTransform>();

            hudCanvas = canvasRootGo.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 15;
            hudCanvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 |
                                                  AdditionalCanvasShaderChannels.Normal |
                                                  AdditionalCanvasShaderChannels.Tangent;

            var scaler = canvasRootGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // 마커 루트 컨테이너 (배경 사각형 없이 투명)
            var markerGo = new GameObject("StageMarker", typeof(RectTransform));
            markerGo.transform.SetParent(canvasRect, false);
            markerRoot = markerGo.GetComponent<RectTransform>();
            markerRoot.sizeDelta = new Vector2(220f, 84f);

            // 방향 회전 화살표
            var arrowGo = new GameObject("DirectionArrow", typeof(RectTransform));
            arrowGo.transform.SetParent(markerRoot, false);
            arrowRect = arrowGo.GetComponent<RectTransform>();
            arrowRect.anchorMin = arrowRect.anchorMax = new Vector2(0.5f, 1f);
            arrowRect.pivot = new Vector2(0.5f, 0.5f);
            arrowRect.anchoredPosition = new Vector2(0f, -12f);
            arrowRect.sizeDelta = new Vector2(22f, 22f);

            arrowImage = arrowGo.AddComponent<Image>();
            arrowImage.sprite = CreateProceduralArrowSprite();
            arrowImage.color = accentMint;
            arrowImage.raycastTarget = false;

            var arrowShadow = arrowGo.AddComponent<Shadow>();
            arrowShadow.effectColor = shadowTint;
            arrowShadow.effectDistance = new Vector2(0f, -1.5f);

            // 투명 텍스트 컨테이너 (배경 Image 및 Outline 없음)
            var textGroupGo = new GameObject("InfoLabels", typeof(RectTransform));
            textGroupGo.transform.SetParent(markerRoot, false);
            var textGroupRect = textGroupGo.GetComponent<RectTransform>();
            textGroupRect.anchorMin = textGroupRect.anchorMax = new Vector2(0.5f, 0f);
            textGroupRect.pivot = new Vector2(0.5f, 0f);
            textGroupRect.anchoredPosition = new Vector2(0f, 0f);
            textGroupRect.sizeDelta = new Vector2(220f, 54f);

            string initialName = string.IsNullOrWhiteSpace(CurrentStageName) ? "목표 지점" : CurrentStageName;
            stageNameText = CreateLabel(textGroupRect, "StageNameLabel", initialName, 17f, textPrimary, FontStyles.Bold, new Vector2(0f, 13f), new Vector2(220f, 26f));
            distanceText = CreateLabel(textGroupRect, "DistanceLabel", "0m", 15f, textSecondary, FontStyles.Bold, new Vector2(0f, -10f), new Vector2(220f, 22f));
        }

        TMP_Text CreateLabel(RectTransform parent, string objName, string defaultText, float size, Color color, FontStyles style, Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);

            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = sizeDelta;

            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (Font != null)
            {
                tmp.font = Font;
                if (Font.material != null)
                    tmp.fontSharedMaterial = Font.material;
            }

            tmp.text = defaultText;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;

            // 배경 박스 없이도 잘 보이도록 짙은 외곽선 적용
            var mat = tmp.fontMaterial;
            if (mat != null)
            {
                mat.EnableKeyword("OUTLINE_ON");
                mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.16f);
                mat.SetColor(ShaderUtilities.ID_OutlineColor, shadowTint);
            }

            return tmp;
        }

        Sprite CreateProceduralArrowSprite()
        {
            const int size = 64;
            generatedArrowTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x - (size - 1) * 0.5f) / ((size - 1) * 0.5f));

                    float outerEdge = (1f - ny) * 0.85f;
                    float innerCutout = (0.36f - ny) * 0.95f;

                    if (ny >= 0.12f && nx <= outerEdge && nx >= innerCutout)
                    {
                        float aaOuter = Mathf.Clamp01((outerEdge - nx) * 28f);
                        float aaInner = ny < 0.36f ? Mathf.Clamp01((nx - innerCutout) * 28f) : 1f;
                        generatedArrowTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Min(aaOuter, aaInner)));
                    }
                    else
                    {
                        generatedArrowTex.SetPixel(x, y, clear);
                    }
                }
            }

            generatedArrowTex.Apply();
            generatedArrowSprite = Sprite.Create(generatedArrowTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return generatedArrowSprite;
        }
    }
}