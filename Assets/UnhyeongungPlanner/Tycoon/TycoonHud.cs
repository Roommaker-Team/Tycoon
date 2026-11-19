using TMPro;
using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonHud
    {
        private readonly TMP_Text status;
        private readonly TMP_Text controls;
        private readonly TMP_Text summary;
        private readonly TMP_Text delivery;
        private readonly TMP_Text reticle;
        private readonly TMP_Text prompt;
        private int lastDay, lastSeconds = -1;
        private TycoonDayController.DayPhase lastPhase;

        public TycoonHud(Transform parent, TMP_FontAsset font)
        {
            var canvasRoot = new GameObject("Tycoon HUD", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            canvasRoot.transform.SetParent(parent, false);
            var canvas = canvasRoot.GetComponent<Canvas>();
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
            controls = Label(canvasRoot.transform, "Controls", font, new Vector2(.5f, 0f), new Vector2(0f, 22f), 15f);
            reticle = Label(canvasRoot.transform, "Aim", font, new Vector2(.5f, .5f), Vector2.zero, 23f);
            reticle.text = "+";
            prompt = Label(canvasRoot.transform, "Interaction", font, new Vector2(.5f, .5f), new Vector2(0f, -36f), 18f);
        }

        public void Show(int day, TycoonDayController.DayPhase phase, int seconds, bool placement, bool locked, bool modal, string overview, string deliveryStatus, string action)
        {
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
            }

            summary.text = overview;
            delivery.text = modal || placement ? string.Empty : deliveryStatus ?? string.Empty;
            const string walking = "WASD  이동  ·  Space  점프  ·  마우스  시점  ·  Esc  커서 놓기";
            controls.text = modal ? string.Empty : placement ? "Tab  1인칭으로 돌아가기  ·  WASD  부감 이동"
                : phase == TycoonDayController.DayPhase.BeforeOpening ? walking + "  ·  B  현장 상점  ·  Tab  가구 배치"
                : phase == TycoonDayController.DayPhase.AfterClosing ? walking + "  ·  B  오늘의 정산  ·  Tab  가구 배치"
                : walking + "  ·  정문에서 F  입장 처리";
            reticle.enabled = !modal && !placement && locked;
            prompt.text = modal || placement ? string.Empty : locked ? action ?? string.Empty : "클릭  1인칭 조작 다시 시작";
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
