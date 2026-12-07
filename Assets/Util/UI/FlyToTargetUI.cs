using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 보상 획득 시 코인/보석/아이템 UI 아이콘 여러 개가 시작 지점에서 팡 퍼졌다가
/// 목표 HUD(RectTransform)로 부드러운 베지어 곡선을 그리며 날아가 쏙 들어가는 연출 컴포넌트.
/// </summary>
public class FlyToTargetUI : MonoBehaviour
{
    [Header("기본 설정")]
    [SerializeField] private Sprite defaultIcon;
    [SerializeField] private Vector2 iconSize = new Vector2(56f, 56f);
    [SerializeField] private float spreadRadius = 110f;
    [SerializeField] private float spreadDuration = 0.22f;
    [SerializeField] private float flyDuration = 0.55f;
    [SerializeField] private float staggerDelay = 0.04f;
    [SerializeField] private float targetPunchScale = 0.18f;
    [SerializeField] private int sortingOrder = 650;
    [SerializeField] private SndClass arriveSound = null;

    private Canvas overlayCanvas;
    private readonly Queue<Image> pool = new Queue<Image>(32);

    private void Awake()
    {
        EnsureCanvas();
    }

    private void EnsureCanvas()
    {
        if (overlayCanvas != null) return;
        GameObject canvasObj = new GameObject("FlyToTarget_Canvas");
        canvasObj.transform.SetParent(transform, false);
        overlayCanvas = canvasObj.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = sortingOrder;
    }

    /// <summary>
    /// 3D 월드 좌표에서 출발해 목표 UI(targetRect)로 count개의 아이콘을 날린다.
    /// </summary>
    public void PlayFromWorld(
        Vector3 worldStartPos,
        RectTransform targetRect,
        int count = 8,
        Sprite icon = null,
        Action onEachArrive = null,
        Action onAllComplete = null,
        Camera worldCam = null)
    {
        Camera cam = worldCam != null ? worldCam : Camera.main;
        Vector2 screenStart = cam != null
            ? (Vector2)cam.WorldToScreenPoint(worldStartPos)
            : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        PlayFromScreen(screenStart, targetRect, count, icon, onEachArrive, onAllComplete);
    }

    /// <summary>
    /// 화면 스크린 좌표(픽셀)에서 출발해 목표 UI(targetRect)로 count개의 아이콘을 날린다.
    /// </summary>
    public void PlayFromScreen(
        Vector2 screenStartPos,
        RectTransform targetRect,
        int count = 8,
        Sprite icon = null,
        Action onEachArrive = null,
        Action onAllComplete = null)
    {
        if (targetRect == null || count <= 0)
        {
            onAllComplete?.Invoke();
            return;
        }

        EnsureCanvas();
        StartCoroutine(SpawnBatchRoutine(screenStartPos, targetRect, count, icon != null ? icon : defaultIcon, onEachArrive, onAllComplete));
    }

    private IEnumerator SpawnBatchRoutine(
        Vector2 startPos,
        RectTransform targetRect,
        int count,
        Sprite sprite,
        Action onEachArrive,
        Action onAllComplete)
    {
        int remaining = count;
        Vector3 targetOrigScale = targetRect.localScale;
        Coroutine punchCo = null;

        for (int i = 0; i < count; i++)
        {
            Image img = RentImage();
            img.sprite = sprite;
            img.color = Color.white;
            img.rectTransform.sizeDelta = iconSize;
            img.rectTransform.position = startPos;
            img.rectTransform.localScale = Vector3.one;
            img.gameObject.SetActive(true);

            Vector2 spreadOffset = UnityEngine.Random.insideUnitCircle * spreadRadius;
            float delay = i * staggerDelay;

            StartCoroutine(FlySingleRoutine(img, startPos, startPos + spreadOffset, targetRect, delay, () =>
            {
                if (arriveSound != null && arriveSound.Clip != null && SoundManager.Instance != null)
                    SoundManager.Instance.Play_Effect(arriveSound);

                if (targetRect != null)
                {
                    if (punchCo != null) StopCoroutine(punchCo);
                    punchCo = StartCoroutine(PunchTarget(targetRect, targetOrigScale));
                }

                onEachArrive?.Invoke();
                remaining--;
            }));
        }

        while (remaining > 0)
            yield return null;

        onAllComplete?.Invoke();
    }

    private IEnumerator FlySingleRoutine(Image img, Vector2 startPos, Vector2 spreadPos, RectTransform targetRect, float delay, Action onArrive)
    {
        // 1단계: 사방으로 팡 퍼지기
        float elapsed = 0f;
        float safeSpread = Mathf.Max(0.01f, spreadDuration);
        while (elapsed < safeSpread && img != null)
        {
            elapsed += Time.deltaTime;
            float t = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / safeSpread), 3f);
            img.rectTransform.position = Vector2.Lerp(startPos, spreadPos, t);
            img.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.05f, t);
            yield return null;
        }

        if (delay > 0f)
            yield return WaitCache.Seconds(delay);

        // 2단계: 2차 베지어 곡선으로 목표 HUD를 향해 가속 비행
        Vector2 endPos = GetTargetScreenPos(targetRect);
        Vector2 mid = (spreadPos + endPos) * 0.5f;
        Vector2 perp = Vector2.Perpendicular((endPos - spreadPos).normalized);
        Vector2 controlPoint = mid + perp * UnityEngine.Random.Range(-120f, 120f);

        elapsed = 0f;
        float safeFly = Mathf.Max(0.05f, flyDuration);
        while (elapsed < safeFly && img != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / safeFly);
            float ease = t * t; // 도착할수록 빨려 들어가듯 가속

            endPos = GetTargetScreenPos(targetRect);
            Vector2 p0 = Vector2.Lerp(spreadPos, controlPoint, ease);
            Vector2 p1 = Vector2.Lerp(controlPoint, endPos, ease);
            img.rectTransform.position = Vector2.Lerp(p0, p1, ease);
            img.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.0f, 0.55f, ease);
            yield return null;
        }

        if (img != null)
        {
            img.gameObject.SetActive(false);
            pool.Enqueue(img);
        }

        onArrive?.Invoke();
    }

    private IEnumerator PunchTarget(RectTransform target, Vector3 origScale)
    {
        float elapsed = 0f;
        const float dur = 0.14f;
        while (elapsed < dur && target != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float punch = 1f + Mathf.Sin(t * Mathf.PI) * targetPunchScale;
            target.localScale = origScale * punch;
            yield return null;
        }
        if (target != null) target.localScale = origScale;
    }

    private static Vector2 GetTargetScreenPos(RectTransform rt)
    {
        if (rt == null) return Vector2.zero;
        Canvas c = rt.GetComponentInParent<Canvas>();
        if (c != null && c.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay && c.rootCanvas.worldCamera != null)
            return RectTransformUtility.WorldToScreenPoint(c.rootCanvas.worldCamera, rt.position);
        return rt.position;
    }

    private Image RentImage()
    {
        while (pool.Count > 0)
        {
            Image cached = pool.Dequeue();
            if (cached != null) return cached;
        }

        GameObject go = new GameObject("FlyIcon");
        go.transform.SetParent(overlayCanvas.transform, false);
        Image img = go.AddComponent<Image>();
        img.raycastTarget = false;
        return img;
    }
}
