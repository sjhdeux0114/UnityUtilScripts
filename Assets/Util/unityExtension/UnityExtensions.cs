using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class UnityExtensions
{
    // ==========================================
    // 1. 유니티 가짜 Null 해결 및 검증 (Safety)
    // ==========================================

    /// <summary> 유니티 오브젝트가 유효한지(Null이 아니고 파괴되지 않았는지) 체크 </summary>
    public static bool IsValid(this Object obj) => obj != null;

    /// <summary> 유니티 Null을 C# 진짜 Null로 변환하여 ?. 연산자를 쓸 수 있게 만듦 </summary>
    public static T GetSafe<T>(this T component) where T : Component
        => component != null ? component : null;


    // ==========================================
    // 2. 활성화 / 비활성화 관련 (Active 상태)
    // ==========================================

    /// <summary> GameObject를 안전하게 활성화/비활성화 </summary>
    public static void SetActiveSafe(this GameObject go, bool isActive)
    {
        if (go != null && go.activeSelf != isActive) go.SetActive(isActive);
    }

    /// <summary> 컴포넌트가 속한 GameObject를 안전하게 활성화/비활성화 </summary>
    public static void SetActiveSafe(this Component comp, bool isActive)
    {
        if (comp != null && comp.gameObject != null && comp.gameObject.activeSelf != isActive)
        {
            comp.gameObject.SetActive(isActive);
        }
    }


    // ==========================================
    // 3. UI 및 텍스트 관련 (UI & Text)
    // ==========================================

    /// <summary> TextMeshPro (UI/3D 공용) 텍스트를 안전하게 변경 </summary>
    public static void SetTextSafe(this TMP_Text tmp, string content)
    {
        if (tmp != null) tmp.text = content;
    }

    /// <summary> 구형 UI Text 텍스트를 안전하게 변경 </summary>
    public static void SetTextSafe(this Text txt, string content)
    {
        if (txt != null) txt.text = content;
    }

    /// <summary> Image 컴포넌트의 Sprite를 안전하게 변경 </summary>
    public static void SetSpriteSafe(this Image img, Sprite sprite)
    {
        if (img != null) img.sprite = sprite;
    }

    /// <summary> CanvasGroup의 알파값과 상호작용 여부를 한 번에 제어 (UI 팝업 켜고 끌 때 최고) </summary>
    public static void SetFadeSafe(this CanvasGroup cg, float alpha, bool interactable)
    {
        if (cg == null) return;
        cg.alpha = alpha;
        cg.interactable = interactable;
        cg.blocksRaycasts = interactable;
    }


    // ==========================================
    // 4. 오디오 관련 (Audio)
    // ==========================================

    /// <summary> AudioSource가 오디오를 재생 중이지 않을 때만 안전하게 재생 (중복 재생 방지) </summary>
    public static void PlaySafe(this AudioSource source, AudioClip clip = null)
    {
        if (source == null) return;
        if (clip != null) source.clip = clip;
        if (!source.isPlaying && source.clip != null) source.Play();
    }


    // ==========================================
    // 5. 트랜스폼 및 좌표 꿀기능 (Transform 숏컷)
    // ==========================================
    // 유니티는 transform.position.x = 10; 처럼 x값만 직접 수정이 안 되기 때문에 
    // 이 메서드들이 있으면 코드가 획기적으로 짧아집니다.

    /// <summary> Transform의 X 좌표만 변경 </summary>
    public static void SetPositionX(this Transform t, float x)
    {
        if (t != null) t.position = new Vector3(x, t.position.y, t.position.z);
    }

    /// <summary> Transform의 Y 좌표만 변경 </summary>
    public static void SetPositionY(this Transform t, float y)
    {
        if (t != null) t.position = new Vector3(t.position.x, y, t.position.z);
    }

    /// <summary> Transform의 로컬 X 좌표만 변경 </summary>
    public static void SetLocalPositionX(this Transform t, float x)
    {
        if (t != null) t.localPosition = new Vector3(x, t.localPosition.y, t.localPosition.z);
    }

    /// <summary> Transform의 모든 자식 오브젝트를 안전하게 파괴 (풀링 안 쓰는 UI 리스트 초기화 시 유용) </summary>
    public static void DestroyAllChildren(this Transform t)
    {
        if (t == null) return;
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            Object.Destroy(t.GetChild(i).gameObject);
        }
    }

    /// <summary> Graphic(Image, Text 등) 컴포넌트의 Color를 안전하게 변경 </summary>
    public static void SetColorSafe(this Graphic graphic, Color color)
    {
        if (graphic != null) graphic.color = color;
    }

    /// <summary> 컴포넌트(Image, Animator 등)의 활성화 상태를 안전하게 제어 </summary>
    public static void SetEnabledSafe(this Behaviour behaviour, bool isEnabled)
    {
        if (behaviour != null) behaviour.enabled = isEnabled;
    }

    /// <summary> Graphic 컴포넌트의 Material을 안전하게 변경 </summary>
    public static void SetMaterialSafe(this MaskableGraphic graphic, Material material)
    {
        if (graphic != null) graphic.material = material;
    }

    // ==========================================
    // 6. Transform / Vector / RectTransform 확장
    // ==========================================

    /// <summary> Transform의 Z 좌표만 변경 </summary>
    public static void SetPositionZ(this Transform t, float z)
    {
        if (t != null) t.position = new Vector3(t.position.x, t.position.y, z);
    }

    /// <summary> Transform의 로컬 Y 좌표만 변경 </summary>
    public static void SetLocalPositionY(this Transform t, float y)
    {
        if (t != null) t.localPosition = new Vector3(t.localPosition.x, y, t.localPosition.z);
    }

    /// <summary> Transform의 로컬 Z 좌표만 변경 </summary>
    public static void SetLocalPositionZ(this Transform t, float z)
    {
        if (t != null) t.localPosition = new Vector3(t.localPosition.x, t.localPosition.y, z);
    }

    /// <summary> Transform의 로컬 X 스케일만 변경 </summary>
    public static void SetLocalScaleX(this Transform t, float x)
    {
        if (t != null) t.localScale = new Vector3(x, t.localScale.y, t.localScale.z);
    }

    /// <summary> Transform의 로컬 Y 스케일만 변경 </summary>
    public static void SetLocalScaleY(this Transform t, float y)
    {
        if (t != null) t.localScale = new Vector3(t.localScale.x, y, t.localScale.z);
    }

    /// <summary> Transform의 로컬 Z 스케일만 변경 </summary>
    public static void SetLocalScaleZ(this Transform t, float z)
    {
        if (t != null) t.localScale = new Vector3(t.localScale.x, t.localScale.y, z);
    }

    /// <summary> Transform의 로컬 위치/회전/스케일을 기본값(0, Identity, 1)으로 초기화 </summary>
    public static void ResetLocal(this Transform t)
    {
        if (t == null) return;
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
    }

    /// <summary> 컴포넌트가 있으면 반환하고, 없으면 추가해서 반환 </summary>
    public static T GetOrAddComponent<T>(this GameObject go) where T : Component
    {
        if (go == null) return null;
        T comp = go.GetComponent<T>();
        return comp != null ? comp : go.AddComponent<T>();
    }

    /// <summary> 컴포넌트가 속한 GameObject에서 T를 찾거나 없으면 추가해서 반환 </summary>
    public static T GetOrAddComponent<T>(this Component comp) where T : Component
    {
        return comp != null ? comp.gameObject.GetOrAddComponent<T>() : null;
    }

    /// <summary> GameObject와 모든 자식 오브젝트의 레이어를 일괄 변경 </summary>
    public static void SetLayerRecursively(this GameObject go, int layer)
    {
        if (go == null) return;
        Transform[] children = go.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
            children[i].gameObject.layer = layer;
    }

    /// <summary> GameObject와 자식의 Renderer/Graphic 활성화 상태만 일괄 전환 (SetActive 미사용) </summary>
    public static void SetRenderersEnabled(this GameObject go, bool enabled)
    {
        if (go == null) return;
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
            renderers[i].enabled = enabled;

        Graphic[] graphics = go.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
            graphics[i].enabled = enabled;
    }

    /// <summary> Vector3의 특정 축 값만 교체한 새 벡터 반환 </summary>
    public static Vector3 WithX(this Vector3 v, float x) => new Vector3(x, v.y, v.z);
    public static Vector3 WithY(this Vector3 v, float y) => new Vector3(v.x, y, v.z);
    public static Vector3 WithZ(this Vector3 v, float z) => new Vector3(v.x, v.y, z);

    /// <summary> Y축을 0으로 만든 평면 벡터 반환 (3D 수평 거리/방향 계산용) </summary>
    public static Vector3 FlatY(this Vector3 v) => new Vector3(v.x, 0f, v.z);

    /// <summary> Vector2의 특정 축 값만 교체한 새 벡터 반환 </summary>
    public static Vector2 WithX(this Vector2 v, float x) => new Vector2(x, v.y);
    public static Vector2 WithY(this Vector2 v, float y) => new Vector2(v.x, y);

    /// <summary> RectTransform의 anchoredPosition X만 변경 </summary>
    public static void SetAnchoredPosX(this RectTransform rt, float x)
    {
        if (rt != null) rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
    }

    /// <summary> RectTransform의 anchoredPosition Y만 변경 </summary>
    public static void SetAnchoredPosY(this RectTransform rt, float y)
    {
        if (rt != null) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
    }

    /// <summary> RectTransform을 부모 영역 전체에 꽉 채우도록 스트레치 설정 </summary>
    public static void SetStretchFull(this RectTransform rt)
    {
        if (rt == null) return;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    /// <summary> 3D 월드 좌표를 해당 Canvas 기준 anchoredPosition(로컬 좌표)으로 변환 </summary>
    public static Vector2 WorldToCanvasPos(this RectTransform canvasRect, Camera worldCam, Vector3 worldPos, Camera uiCam = null)
    {
        if (canvasRect == null || worldCam == null) return Vector2.zero;
        Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(worldCam, worldPos);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, uiCam, out Vector2 localPos);
        return localPos;
    }

    // ==========================================
    // 7. Color / Alpha 확장
    // ==========================================

    /// <summary> RGB는 유지하고 알파값만 바꾼 새 Color 반환 </summary>
    public static Color WithAlpha(this Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

    /// <summary> Color를 "#RRGGBB" 또는 "#RRGGBBAA" 16진수 문자열로 변환 </summary>
    public static string ToHex(this Color c, bool includeAlpha = false)
    {
        return includeAlpha
            ? "#" + ColorUtility.ToHtmlStringRGBA(c)
            : "#" + ColorUtility.ToHtmlStringRGB(c);
    }

    /// <summary> Graphic(Image, Text, TMP 등)의 원래 RGB는 유지하고 알파만 변경 </summary>
    public static void SetAlpha(this Graphic graphic, float alpha)
    {
        if (graphic == null) return;
        Color c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }

    /// <summary> SpriteRenderer의 원래 RGB는 유지하고 알파만 변경 </summary>
    public static void SetAlpha(this SpriteRenderer sr, float alpha)
    {
        if (sr == null) return;
        Color c = sr.color;
        c.a = alpha;
        sr.color = c;
    }

    /// <summary> CanvasGroup 표시/숨김을 한 번에 전환 </summary>
    public static void SetVisible(this CanvasGroup cg, bool visible)
    {
        if (cg == null) return;
        cg.alpha = visible ? 1f : 0f;
        cg.interactable = visible;
        cg.blocksRaycasts = visible;
    }
}