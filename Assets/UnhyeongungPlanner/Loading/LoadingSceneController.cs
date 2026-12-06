
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class LoadingSceneController : MonoBehaviour
{
    [Header("Loading Settings")]
    [SerializeField] private string targetScene = "UnhyeongungPlanner";

    [Header("UI Settings")]
    [SerializeField] private Canvas canvas;
    [SerializeField] private TMP_FontAsset titleFont;
    [SerializeField] private TMP_FontAsset bodyFont;

    [Header("Preview")]
    [SerializeField] private bool previewOnly = false;

    private Image progressFill;
    private Image shine;
    private RectTransform shineRect;
    private RectTransform fillRect;

    private TextMeshProUGUI percentText;
    private TextMeshProUGUI statusText;

    private float displayedProgress = 0f;

    private readonly Color gold =
        new Color32(218, 184, 112, 255);

    private readonly Color cream =
        new Color32(255, 239, 207, 255);

    private readonly Color darkGold =
        new Color32(125, 94, 43, 255);

    private const float BarWidth = 1200f;
    private const float BarHeight = 30f;

    private void Start()
    {
        if (canvas == null)
            canvas = FindAnyObjectByType<Canvas>();

        if (canvas == null)
        {
            Debug.LogError("Loading Canvas not found.");
            return;
        }

        BuildLoadingUI();

        if (previewOnly)
        {
            SetProgress(0.72f);
            return;
        }

        StartCoroutine(LoadGame());
    }

    private void Update()
    {
        if (shineRect == null)
            return;

        float width = BarWidth * displayedProgress;

        float position = Mathf.Repeat(
            Time.unscaledTime * 550f,
            width + 240f
        ) - 120f;

        shineRect.anchoredPosition =
            new Vector2(position, 0f);
    }

    private void BuildLoadingUI()
    {
        RectTransform root = CreateRect(
            "GeneratedLoadingUI",
            canvas.transform,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero
        );

        root.SetAsLastSibling();

        // 배경 명암 조절
        CreateImage(
            "DarkOverlay",
            root,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero,
            new Color(0f, 0f, 0f, 0.27f)
        );

        // 황금색 이중 테두리
        CreateFrame(root, 32f, 2f, gold);
        CreateFrame(root, 44f, 1f, darkGold);

        // 네 모서리 전통 문양
        CreateCorner(root, new Vector2(0f, 0f), 1f, 1f);
        CreateCorner(root, new Vector2(1f, 0f), -1f, 1f);
        CreateCorner(root, new Vector2(0f, 1f), 1f, -1f);
        CreateCorner(root, new Vector2(1f, 1f), -1f, -1f);

        // 상단 장식
        CreateText(
            "TitleDecoration",
            root,
            "◆",
            new Vector2(0.5f, 0.85f),
            Vector2.zero,
            new Vector2(300f, 65f),
            45f,
            gold,
            bodyFont
        );

        // 메인 타이틀
        TextMeshProUGUI title = CreateText(
            "Title",
            root,
            "운현궁",
            new Vector2(0.5f, 0.73f),
            Vector2.zero,
            new Vector2(1000f, 200f),
            145f,
            cream,
            titleFont
        );

        title.fontStyle = FontStyles.Bold;

        // 부제목
        TextMeshProUGUI subtitle = CreateText(
            "Subtitle",
            root,
            "관리인의 하루",
            new Vector2(0.5f, 0.61f),
            Vector2.zero,
            new Vector2(900f, 80f),
            43f,
            gold,
            bodyFont
        );

        subtitle.characterSpacing = 12f;

        // 부제목 양옆 장식
        CreateImage(
            "SubtitleLineLeft",
            root,
            new Vector2(0.5f, 0.61f),
            new Vector2(0.5f, 0.61f),
            new Vector2(-330f, 0f),
            new Vector2(170f, 2f),
            gold
        );

        CreateImage(
            "SubtitleLineRight",
            root,
            new Vector2(0.5f, 0.61f),
            new Vector2(0.5f, 0.61f),
            new Vector2(330f, 0f),
            new Vector2(170f, 2f),
            gold
        );

        // 하단 로딩 안내
        statusText = CreateText(
            "LoadingStatus",
            root,
            "운현궁의 공간을 불러오는 중...",
            new Vector2(0.5f, 0.225f),
            Vector2.zero,
            new Vector2(1400f, 60f),
            32f,
            cream,
            bodyFont
        );

        // 로딩 바 외곽선
        Image border = CreateImage(
            "ProgressBorder",
            root,
            new Vector2(0.5f, 0.16f),
            new Vector2(0.5f, 0.16f),
            Vector2.zero,
            new Vector2(BarWidth + 12f, BarHeight + 12f),
            gold
        );

        // 로딩 바 내부 배경
        Image track = CreateImage(
            "ProgressTrack",
            border.transform,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(BarWidth, BarHeight),
            new Color32(29, 23, 17, 255)
        );

        // 실제 진행률 영역
        progressFill = CreateImage(
            "ProgressFill",
            track.transform,
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            new Vector2(0f, BarHeight),
            Color.white
        );

        fillRect = progressFill.rectTransform;
        fillRect.pivot = new Vector2(0f, 0.5f);
        fillRect.anchoredPosition = Vector2.zero;

        progressFill.sprite = CreateGoldSprite();

        // 광택이 진행률 영역 밖으로 나오지 않도록 제한
        progressFill.gameObject.AddComponent<RectMask2D>();

        // 움직이는 광택
        shine = CreateImage(
            "MovingShine",
            progressFill.transform,
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            new Vector2(120f, BarHeight),
            Color.white
        );

        shine.sprite = CreateShineSprite();
        shineRect = shine.rectTransform;

        // 로딩 바 좌우 전통 문양
        CreateLattice(
            root,
            new Vector2(0.5f, 0.16f),
            new Vector2(-660f, 0f)
        );

        CreateLattice(
            root,
            new Vector2(0.5f, 0.16f),
            new Vector2(660f, 0f)
        );

        // 진행률 숫자
        percentText = CreateText(
            "ProgressPercent",
            root,
            "0%",
            new Vector2(0.5f, 0.095f),
            Vector2.zero,
            new Vector2(500f, 65f),
            45f,
            gold,
            bodyFont
        );

        SetProgress(0f);
    }

    private IEnumerator LoadGame()
    {
        SetProgress(0f);

        // 로딩 화면을 먼저 렌더링
        yield return null;
        yield return new WaitForEndOfFrame();

        if (!Application.CanStreamedLevelBeLoaded(targetScene))
        {
            statusText.text = "게임 씬을 찾을 수 없습니다.";
            Debug.LogError("Scene not registered: " + targetScene);
            yield break;
        }

        AsyncOperation operation =
            SceneManager.LoadSceneAsync(targetScene);

        if (operation == null)
            yield break;

        operation.allowSceneActivation = false;

        while (operation.progress < 0.9f)
        {
            float actualProgress =
                Mathf.Clamp01(operation.progress / 0.9f);

            SetProgress(actualProgress);

            yield return null;
        }

        SetProgress(1f);
        statusText.text = "로딩 완료";

        // 100% 화면을 한 프레임 이상 표시
        yield return null;
        yield return new WaitForEndOfFrame();

        operation.allowSceneActivation = true;
    }

    private void SetProgress(float value)
    {
        displayedProgress = Mathf.Clamp01(value);

        if (fillRect != null)
        {
            fillRect.sizeDelta = new Vector2(
                BarWidth * displayedProgress,
                BarHeight
            );
        }

        if (percentText != null)
        {
            percentText.text =
                Mathf.FloorToInt(displayedProgress * 100f) + "%";
        }
    }

    private RectTransform CreateRect(
        string objectName,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 position,
        Vector2 size)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform)
        );

        obj.transform.SetParent(parent, false);

        RectTransform rect =
            obj.GetComponent<RectTransform>();

        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        return rect;
    }

    private Image CreateImage(
        string objectName,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 position,
        Vector2 size,
        Color color)
    {
        RectTransform rect = CreateRect(
            objectName,
            parent,
            anchorMin,
            anchorMax,
            position,
            size
        );

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;

        return image;
    }

    private TextMeshProUGUI CreateText(
        string objectName,
        Transform parent,
        string content,
        Vector2 anchor,
        Vector2 position,
        Vector2 size,
        float fontSize,
        Color color,
        TMP_FontAsset font)
    {
        RectTransform rect = CreateRect(
            objectName,
            parent,
            anchor,
            anchor,
            position,
            size
        );

        TextMeshProUGUI text =
            rect.gameObject.AddComponent<TextMeshProUGUI>();

        if (font != null)
            text.font = font;

        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;

        Shadow shadow = rect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -2f);

        return text;
    }

    private void CreateFrame(
        Transform parent,
        float inset,
        float thickness,
        Color color)
    {
        CreateImage(
            "FrameTop", parent,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0f, -inset),
            new Vector2(-inset * 2f, thickness),
            color
        );

        CreateImage(
            "FrameBottom", parent,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, inset),
            new Vector2(-inset * 2f, thickness),
            color
        );

        CreateImage(
            "FrameLeft", parent,
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(inset, 0f),
            new Vector2(thickness, -inset * 2f),
            color
        );

        CreateImage(
            "FrameRight", parent,
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(-inset, 0f),
            new Vector2(thickness, -inset * 2f),
            color
        );
    }

    private void CreateCorner(
        Transform parent,
        Vector2 anchor,
        float directionX,
        float directionY)
    {
        for (int i = 0; i < 4; i++)
        {
            float offset = 32f + i * 13f;
            float length = 120f - i * 24f;

            CreateImage(
                "CornerHorizontal",
                parent,
                anchor,
                anchor,
                new Vector2(
                    directionX * (offset + length / 2f),
                    directionY * offset
                ),
                new Vector2(length, 3f),
                gold
            );

            CreateImage(
                "CornerVertical",
                parent,
                anchor,
                anchor,
                new Vector2(
                    directionX * offset,
                    directionY * (offset + length / 2f)
                ),
                new Vector2(3f, length),
                gold
            );
        }
    }

    private void CreateLattice(
        Transform parent,
        Vector2 anchor,
        Vector2 position)
    {
        Image frame = CreateImage(
            "TraditionalLattice",
            parent,
            anchor,
            anchor,
            position,
            new Vector2(78f, 78f),
            gold
        );

        Image inside = CreateImage(
            "LatticeInside",
            frame.transform,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(70f, 70f),
            new Color32(34, 26, 17, 255)
        );

        for (int i = -1; i <= 1; i++)
        {
            CreateImage(
                "LatticeVertical",
                inside.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(i * 20f, 0f),
                new Vector2(3f, 70f),
                gold
            );

            CreateImage(
                "LatticeHorizontal",
                inside.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, i * 20f),
                new Vector2(70f, 3f),
                gold
            );
        }

        Image diamond = CreateImage(
            "LatticeDiamond",
            inside.transform,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(22f, 22f),
            gold
        );

        diamond.rectTransform.localRotation =
            Quaternion.Euler(0f, 0f, 45f);
    }

    private Sprite CreateGoldSprite()
    {
        Texture2D texture = new Texture2D(
            4, 64, TextureFormat.RGBA32, false
        );

        Color bottom = new Color32(135, 87, 24, 255);
        Color middle = new Color32(232, 181, 79, 255);
        Color highlight = new Color32(255, 241, 178, 255);
        Color top = new Color32(178, 126, 44, 255);

        for (int y = 0; y < 64; y++)
        {
            float t = y / 63f;
            Color color;

            if (t < 0.35f)
                color = Color.Lerp(bottom, middle, t / 0.35f);
            else if (t < 0.7f)
                color = Color.Lerp(
                    middle, highlight, (t - 0.35f) / 0.35f
                );
            else
                color = Color.Lerp(
                    highlight, top, (t - 0.7f) / 0.3f
                );

            for (int x = 0; x < 4; x++)
                texture.SetPixel(x, y, color);
        }

        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.Apply();

        return Sprite.Create(
            texture,
            new Rect(0, 0, 4, 64),
            new Vector2(0.5f, 0.5f)
        );
    }

    private Sprite CreateShineSprite()
    {
        Texture2D texture = new Texture2D(
            128, 32, TextureFormat.RGBA32, false
        );

        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 128; x++)
            {
                float t = x / 127f;

                float alpha = Mathf.Pow(
                    Mathf.Sin(t * Mathf.PI), 4f
                ) * 0.8f;

                texture.SetPixel(
                    x, y,
                    new Color(1f, 1f, 0.85f, alpha)
                );
            }
        }

        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.Apply();

        return Sprite.Create(
            texture,
            new Rect(0, 0, 128, 32),
            new Vector2(0.5f, 0.5f)
        );
    }
}
