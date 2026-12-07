using UnityEngine;

/// <summary>
/// 모바일 노치(Notch) / 펀치홀 / 홈 인디케이터 영역을 피해
/// RectTransform의 앵커를 Screen.safeArea에 자동으로 맞춰주는 컴포넌트.
/// 화면 회전이나 해상도 변경 시에도 자동으로 재적용된다.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class SafeAreaFitter : MonoBehaviour
{
    [SerializeField] private bool conformX = true;
    [SerializeField] private bool conformY = true;

    private RectTransform rectTransform;
    private Rect lastSafeArea = Rect.zero;
    private Vector2Int lastScreenSize = Vector2Int.zero;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        ApplySafeArea();
    }

    private void Update()
    {
        if (Screen.safeArea != lastSafeArea ||
            Screen.width != lastScreenSize.x ||
            Screen.height != lastScreenSize.y)
        {
            ApplySafeArea();
        }
    }

    /// <summary> 현재 Screen.safeArea를 RectTransform 앵커에 즉시 적용한다. </summary>
    public void ApplySafeArea()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();

        Rect safeArea = Screen.safeArea;
        lastSafeArea = safeArea;
        lastScreenSize = new Vector2Int(Screen.width, Screen.height);

        if (Screen.width <= 0 || Screen.height <= 0) return;

        Vector2 anchorMin = safeArea.position;
        Vector2 anchorMax = safeArea.position + safeArea.size;

        anchorMin.x = conformX ? anchorMin.x / Screen.width : 0f;
        anchorMin.y = conformY ? anchorMin.y / Screen.height : 0f;
        anchorMax.x = conformX ? anchorMax.x / Screen.width : 1f;
        anchorMax.y = conformY ? anchorMax.y / Screen.height : 1f;

        rectTransform.anchorMin = anchorMin;
        rectTransform.anchorMax = anchorMax;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
    }
}
