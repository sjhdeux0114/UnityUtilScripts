using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 하단에 짧은 알림 문구("골드가 부족합니다", "저장 완료" 등)를 띄웠다 자동으로 사라지게 하는 전역 토스트.
/// 씬에 배치하지 않아도 ToastMessage.Show("저장되었습니다") 한 줄로 자동 생성되어 동작한다.
/// </summary>
public class ToastMessage : MonoBehaviour
{
    private static ToastMessage instance;

    [Header("스타일 설정")]
    [SerializeField] private TMP_FontAsset customFont;
    [SerializeField] private float fontSize = 30f;
    [SerializeField] private Color backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.88f);
    [SerializeField] private Color textColor = Color.white;
    [SerializeField] private float bottomMargin = 110f;
    [SerializeField] private int sortingOrder = 30000;

    private Canvas overlayCanvas;
    private CanvasGroup panelGroup;
    private RectTransform panelRect;
    private TextMeshProUGUI messageText;
    private Text legacyMessageText;
    private Coroutine showCoroutine;

    private static Font fallbackLegacyFont;

    /// <summary>
    /// TMP 한글 폰트 에셋이 없을 때 일반 TTF Font(uGUI Text)로 토스트를 표시하도록 설정한다.
    /// </summary>
    public static void SetFallbackFont(Font font)
    {
        fallbackLegacyFont = font;
        if (instance != null && instance.legacyMessageText != null && font != null)
            instance.legacyMessageText.font = font;
    }

    private static ToastMessage Instance
    {
        get
        {
            if (instance == null)
            {
#if UNITY_6000_0_OR_NEWER || UNITY_2023_1_OR_NEWER
                instance = FindFirstObjectByType<ToastMessage>();
#else
                instance = FindObjectOfType<ToastMessage>();
#endif
                if (instance == null)
                {
                    GameObject go = new GameObject("[ToastMessage]");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<ToastMessage>();
                }
            }
            instance.EnsureUI();
            return instance;
        }
    }

    private void Awake()
    {
        if (instance == null) instance = this;
        EnsureUI();
    }

    /// <summary>
    /// 토스트 알림을 duration초 동안 표시한다.
    /// </summary>
    public static void Show(string message, float duration = 1.8f)
    {
        if (string.IsNullOrEmpty(message)) return;
        Instance.ShowInternal(message, Mathf.Max(0.3f, duration));
    }

    private void EnsureUI()
    {
        if (overlayCanvas != null) return;

        GameObject canvasObj = new GameObject("Toast_Canvas");
        canvasObj.transform.SetParent(transform, false);
        overlayCanvas = canvasObj.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panelObj = new GameObject("ToastPanel");
        panelObj.transform.SetParent(canvasObj.transform, false);

        Image bg = panelObj.AddComponent<Image>();
        bg.color = backgroundColor;
        bg.raycastTarget = false;

        panelGroup = panelObj.AddComponent<CanvasGroup>();
        panelGroup.blocksRaycasts = false;
        panelGroup.interactable = false;

        HorizontalLayoutGroup layout = panelObj.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(36, 36, 16, 16);
        layout.childAlignment = TextAnchor.MiddleCenter;

        ContentSizeFitter fitter = panelObj.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0f);
        panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = new Vector2(0f, bottomMargin);

        GameObject textObj = new GameObject("ToastText");
        textObj.transform.SetParent(panelObj.transform, false);
        if (fallbackLegacyFont != null && customFont == null)
        {
            legacyMessageText = textObj.AddComponent<Text>();
            legacyMessageText.font = fallbackLegacyFont;
            legacyMessageText.fontSize = Mathf.RoundToInt(fontSize);
            legacyMessageText.color = textColor;
            legacyMessageText.alignment = TextAnchor.MiddleCenter;
            legacyMessageText.raycastTarget = false;
            legacyMessageText.supportRichText = true;
        }
        else
        {
            messageText = textObj.AddComponent<TextMeshProUGUI>();
            if (customFont != null) messageText.font = customFont;
            messageText.fontSize = fontSize;
            messageText.color = textColor;
            messageText.alignment = TextAlignmentOptions.Center;
            messageText.raycastTarget = false;
        }

        panelObj.SetActive(false);
    }

    private void ShowInternal(string message, float duration)
    {
        if (showCoroutine != null) StopCoroutine(showCoroutine);
        showCoroutine = StartCoroutine(ShowRoutine(message, duration));
    }

    private IEnumerator ShowRoutine(string message, float holdDuration)
    {
        if (legacyMessageText != null) legacyMessageText.text = message;
        if (messageText != null) messageText.text = message;
        panelRect.gameObject.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);

        // 페이드인 + 아래에서 살짝 올라옴
        float elapsed = 0f;
        const float fadeIn = 0.18f;
        while (elapsed < fadeIn)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeIn);
            panelGroup.alpha = t;
            panelRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(bottomMargin - 24f, bottomMargin, t));
            yield return null;
        }
        panelGroup.alpha = 1f;
        panelRect.anchoredPosition = new Vector2(0f, bottomMargin);

        // 유지
        elapsed = 0f;
        while (elapsed < holdDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        // 페이드아웃
        elapsed = 0f;
        const float fadeOut = 0.25f;
        while (elapsed < fadeOut)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeOut);
            panelGroup.alpha = 1f - t;
            yield return null;
        }

        panelRect.gameObject.SetActive(false);
        showCoroutine = null;
    }
}
