using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 데미지, "+1.5A", "CRITICAL!" 등의 플로팅 텍스트를 풀링으로 띄워주는 전역/인스턴스 스포너.
/// 씬에 배치하지 않아도 FloatingTextSpawner.Spawn(worldPos, "+100", Color.yellow) 한 줄로 자동 생성되어 동작한다.
/// </summary>
public class FloatingTextSpawner : MonoBehaviour
{
    private static FloatingTextSpawner instance;

    [Header("기본 스타일")]
    [SerializeField] private TMP_FontAsset customFont;
    [SerializeField] private float defaultFontSize = 36f;
    [SerializeField] private float riseDistance = 90f;
    [SerializeField] private float duration = 0.85f;
    [SerializeField] private float randomSpreadX = 24f;
    [SerializeField] private int sortingOrder = 600;

    private Canvas overlayCanvas;
    private readonly Queue<TextMeshProUGUI> pool = new Queue<TextMeshProUGUI>(32);

    private static FloatingTextSpawner Instance
    {
        get
        {
            if (instance == null)
            {
#if UNITY_6000_0_OR_NEWER || UNITY_2023_1_OR_NEWER
                instance = FindFirstObjectByType<FloatingTextSpawner>();
#else
                instance = FindObjectOfType<FloatingTextSpawner>();
#endif
                if (instance == null)
                {
                    GameObject go = new GameObject("[FloatingTextSpawner]");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<FloatingTextSpawner>();
                }
            }
            instance.EnsureCanvas();
            return instance;
        }
    }

    private void Awake()
    {
        if (instance == null) instance = this;
        EnsureCanvas();
    }

    /// <summary>
    /// 3D 월드 좌표 위에 플로팅 텍스트를 띄운다.
    /// </summary>
    public static void Spawn(Vector3 worldPos, string text, Color? color = null, float scale = 1f, Camera cam = null)
    {
        Camera targetCam = cam != null ? cam : Camera.main;
        Vector2 screenPos = targetCam != null
            ? (Vector2)targetCam.WorldToScreenPoint(worldPos)
            : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        SpawnAtScreen(screenPos, text, color, scale);
    }

    /// <summary>
    /// 화면 스크린 좌표(픽셀)에 플로팅 텍스트를 띄운다.
    /// </summary>
    public static void SpawnAtScreen(Vector2 screenPos, string text, Color? color = null, float scale = 1f)
    {
        Instance.SpawnInternal(screenPos, text, color ?? Color.white, scale);
    }

    private void EnsureCanvas()
    {
        if (overlayCanvas != null) return;

        GameObject canvasObj = new GameObject("FloatingText_Canvas");
        canvasObj.transform.SetParent(transform, false);
        overlayCanvas = canvasObj.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = sortingOrder;
    }

    private TextMeshProUGUI RentText()
    {
        while (pool.Count > 0)
        {
            TextMeshProUGUI cached = pool.Dequeue();
            if (cached != null) return cached;
        }

        GameObject go = new GameObject("FloatingTextItem");
        go.transform.SetParent(overlayCanvas.transform, false);

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (customFont != null) tmp.font = customFont;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.raycastTarget = false;
#if UNITY_6000_0_OR_NEWER
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
#else
        tmp.enableWordWrapping = false;
#endif
        return tmp;
    }

    private void SpawnInternal(Vector2 screenPos, string text, Color color, float scale)
    {
        TextMeshProUGUI tmp = RentText();
        tmp.gameObject.SetActive(true);
        tmp.text = text;
        tmp.fontSize = defaultFontSize;
        tmp.color = color;

        RectTransform rt = tmp.rectTransform;
        rt.position = screenPos + new Vector2(Random.Range(-randomSpreadX, randomSpreadX), 0f);
        rt.localScale = Vector3.one * scale;

        StartCoroutine(AnimateItem(tmp, rt.position, color, scale));
    }

    private IEnumerator AnimateItem(TextMeshProUGUI tmp, Vector3 startPos, Color baseColor, float baseScale)
    {
        float elapsed = 0f;
        float safeDur = Mathf.Max(0.1f, duration);

        while (elapsed < safeDur && tmp != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / safeDur);

            // 초반 톡 튀어오르는 스케일 펀치 + 부드러운 상승
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);
            float punch = 1f + Mathf.Sin(Mathf.Min(1f, t * 4f) * Mathf.PI) * 0.25f;

            tmp.rectTransform.position = startPos + Vector3.up * (riseDistance * easeOut);
            tmp.rectTransform.localScale = Vector3.one * (baseScale * punch);

            // 후반 60%~100% 구간에서 페이드아웃
            float alpha = t < 0.6f ? 1f : 1f - ((t - 0.6f) / 0.4f);
            tmp.color = baseColor.WithAlpha(alpha * baseColor.a);

            yield return null;
        }

        if (tmp != null)
        {
            tmp.gameObject.SetActive(false);
            pool.Enqueue(tmp);
        }
    }
}
