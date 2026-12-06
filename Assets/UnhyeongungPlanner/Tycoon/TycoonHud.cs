using TMPro;
using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonHud
    {
        private readonly Canvas canvas;
        private readonly TMP_Text status;
        private readonly TMP_Text controls;
        private readonly TMP_Text summary;
        private readonly TMP_Text delivery;
        private readonly TMP_Text preparation;
        private readonly TMP_Text reticle;
        private readonly TMP_Text prompt;
        private readonly RectTransform promptBackdrop;
        private readonly RectTransform taskPanel;
        private readonly TycoonDirectionArrow taskArrow;
        private readonly TMP_Text taskDistance;
        private string lastTaskName;
        private int lastTaskMeters = -1;
        private int lastDay, lastSeconds = -1;
        private TycoonDayController.DayPhase lastPhase;

        public TycoonHud(Transform parent, TMP_FontAsset font)
        {
            var canvasRoot = new GameObject("Tycoon HUD", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            canvasRoot.transform.SetParent(parent, false);
            canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasRoot.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;

            status = Label(canvasRoot.transform, "Day State", font, new Vector2(.5f, 1f), new Vector2(0f, -27f), 20f);
            summary = Label(canvasRoot.transform, "Operation Summary", font, new Vector2(.5f, 1f), new Vector2(0f, -54f), 16f);
            delivery = Label(canvasRoot.transform, "Delivery", font, new Vector2(.5f, 1f), new Vector2(0f, -80f), 16f);
            delivery.color = new Color(.99f, .84f, .50f);
            preparation = Label(canvasRoot.transform, "Morning Briefing", font, new Vector2(.5f, 1f), new Vector2(0f, -80f), 16f);
            controls = Label(canvasRoot.transform, "Controls", font, new Vector2(.5f, 0f), new Vector2(0f, 22f), 15f);
            reticle = Label(canvasRoot.transform, "Aim", font, new Vector2(.5f, .5f), Vector2.zero, 23f);
            reticle.text = "+";
            prompt = Label(canvasRoot.transform, "Interaction", font, new Vector2(.5f, .5f), new Vector2(0f, -36f), 18f);
            var backdrop = new GameObject("Interaction Backdrop", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            promptBackdrop = backdrop.GetComponent<RectTransform>();
            promptBackdrop.SetParent(canvasRoot.transform, false);
            promptBackdrop.SetSiblingIndex(prompt.transform.GetSiblingIndex());
            promptBackdrop.anchorMin = promptBackdrop.anchorMax = new Vector2(.5f, .5f);
            promptBackdrop.anchoredPosition = prompt.rectTransform.anchoredPosition;
            var plate = backdrop.GetComponent<UnityEngine.UI.Image>();
            plate.color = new Color(.06f, .07f, .09f, .73f);
            plate.raycastTarget = false;
            backdrop.SetActive(false);

            var guidance = new GameObject("Cleanup Guidance", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            taskPanel = (RectTransform)guidance.transform;
            taskPanel.SetParent(canvasRoot.transform, false);
            taskPanel.anchorMin = taskPanel.anchorMax = new Vector2(.5f, 0f);
            taskPanel.anchoredPosition = new Vector2(0f, 66f);
            taskPanel.sizeDelta = new Vector2(220f, 36f);
            var background = guidance.GetComponent<UnityEngine.UI.Image>();
            background.color = new Color(.06f, .10f, .09f, .84f);
            background.raycastTarget = false;
            var arrow = new GameObject("Direction", typeof(RectTransform), typeof(TycoonDirectionArrow));
            taskArrow = arrow.GetComponent<TycoonDirectionArrow>();
            taskArrow.rectTransform.SetParent(taskPanel, false);
            taskArrow.rectTransform.sizeDelta = new Vector2(20f, 20f);
            taskArrow.rectTransform.anchoredPosition = new Vector2(-87f, 0f);
            taskArrow.color = new Color(.99f, .84f, .50f);
            taskArrow.raycastTarget = false;
            taskDistance = Label(taskPanel, "Task Distance", font, new Vector2(.5f, .5f), new Vector2(17f, 0f), 16f);
            taskDistance.rectTransform.sizeDelta = new Vector2(176f, 34f);
            taskDistance.alignment = TextAlignmentOptions.MidlineLeft;
            guidance.SetActive(false);
        }

        public void ShowTaskDirection(string label, Vector2 relativePosition)
        {
            bool visible = label != null;
            if (taskPanel.gameObject.activeSelf != visible) taskPanel.gameObject.SetActive(visible);
            if (!visible) return;

            bool atFeet = relativePosition.sqrMagnitude <= .25f;
            taskArrow.enabled = !atFeet;
            if (!atFeet)
            {
                float bearing = Mathf.Atan2(relativePosition.x, relativePosition.y) * Mathf.Rad2Deg;
                taskArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -bearing);
            }
            int meters = atFeet ? 0 : Mathf.CeilToInt(relativePosition.magnitude);
            if (lastTaskName == label && lastTaskMeters == meters) return;
            lastTaskName = label;
            lastTaskMeters = meters;
            taskDistance.text = atFeet ? $"{label}  ·  발밑" : $"{label}  ·  {meters} m";
        }

        public void Show(int day, TycoonDayController.DayPhase phase, int seconds, bool placement, bool locked, bool modal, string overview, string deliveryStatus, string briefing, string action, bool snowy)
        {
            if (canvas.enabled == modal) canvas.enabled = !modal;
            if (modal) return;
            if (day != lastDay || phase != lastPhase || seconds != lastSeconds)
            {
                lastDay = day;
                lastPhase = phase;
                lastSeconds = seconds;
                var label = phase switch
                {
                    TycoonDayController.DayPhase.BeforeOpening => "개장 전",
                    TycoonDayController.DayPhase.Open => $"개장 중  {seconds / 60:00}:{seconds % 60:00}",
                    TycoonDayController.DayPhase.Closing => "폐장 · 퇴장 중",
                    _ => "폐장 후"
                };
                status.text = $"{day}일차  ·  {label}";
                var line = delivery.rectTransform;
                line.anchoredPosition = new Vector2(0f, phase == TycoonDayController.DayPhase.BeforeOpening ? -106f : -80f);
            }

            summary.text = overview;
            preparation.text = phase == TycoonDayController.DayPhase.BeforeOpening ? briefing : string.Empty;
            delivery.text = placement ? string.Empty : deliveryStatus ?? string.Empty;
            const string walking = "WASD 이동  ·  Shift 달리기  ·  Space 점프  ·  마우스 시점  ·  Esc 커서 놓기";
            controls.text = placement ? "Esc / Tab  1인칭으로 돌아가기  ·  WASD  부감 이동"
                : phase == TycoonDayController.DayPhase.BeforeOpening ? walking + "  ·  B  현장 상점  ·  Tab  가구 배치"
                : phase == TycoonDayController.DayPhase.AfterClosing ? walking + "  ·  B  오늘의 정산  ·  Tab  가구 배치"
                : phase == TycoonDayController.DayPhase.Closing ? walking + "  ·  R  퇴장 생략하고 정산"
                : walking + "  ·  정문에서 F  입장 처리";
            reticle.enabled = !placement && locked;
            var hint = placement ? string.Empty : locked ? action ?? string.Empty : "클릭  1인칭 조작 다시 시작";
            bool changed = prompt.text != hint;
            if (changed) prompt.text = hint;
            bool contrast = snowy && hint.Length > 0;
            if (contrast && (changed || !promptBackdrop.gameObject.activeSelf))
                promptBackdrop.sizeDelta = new Vector2(prompt.GetPreferredValues(hint).x + 28f, 30f);
            if (promptBackdrop.gameObject.activeSelf != contrast) promptBackdrop.gameObject.SetActive(contrast);
        }

        private static TMP_Text Label(Transform parent, string name, TMP_FontAsset font, Vector2 anchor, Vector2 position, float size)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(UnityEngine.UI.Shadow));
            item.transform.SetParent(parent, false);
            var rect = (RectTransform)item.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = new Vector2(780f, 35f);
            rect.anchoredPosition = position;
            var text = item.GetComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            var shadow = item.GetComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, .9f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }
    }
}
