using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// UI 버튼에 붙이면 눌렀을 때 쫀득하게 줄어들고 떼면 탄성 있게 복구되며,
/// 지정한 클릭 사운드(SndClass)를 자동 재생하는 피드백 컴포넌트.
/// </summary>
public class ButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [Header("스케일 피드백")]
    [SerializeField] private float pressedScale = 0.92f;
    [SerializeField] private float pressDuration = 0.06f;
    [SerializeField] private float releaseDuration = 0.14f;

    [Header("클릭 사운드 (선택)")]
    [SerializeField] private SndClass clickSound = null;

    private Vector3 originalScale = Vector3.one;
    private bool initialized;
    private bool isPressed;
    private Selectable selectable;
    private Coroutine scaleCoroutine;

    private void Awake()
    {
        EnsureInit();
    }

    private void EnsureInit()
    {
        if (initialized) return;
        initialized = true;
        originalScale = transform.localScale;
        selectable = GetComponent<Selectable>();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        EnsureInit();
        if (selectable != null && !selectable.interactable) return;

        isPressed = true;
        if (clickSound != null && clickSound.Clip != null && SoundManager.Instance != null)
            SoundManager.Instance.Play_Effect(clickSound);

        AnimateScale(originalScale * pressedScale, pressDuration, overshoot: false);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!isPressed) return;
        isPressed = false;
        AnimateScale(originalScale, releaseDuration, overshoot: true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!isPressed) return;
        isPressed = false;
        AnimateScale(originalScale, releaseDuration, overshoot: false);
    }

    private void AnimateScale(Vector3 target, float duration, bool overshoot)
    {
        if (!gameObject.activeInHierarchy) return;
        if (scaleCoroutine != null) StopCoroutine(scaleCoroutine);
        scaleCoroutine = StartCoroutine(ScaleRoutine(transform.localScale, target, Mathf.Max(0.01f, duration), overshoot));
    }

    private IEnumerator ScaleRoutine(Vector3 from, Vector3 to, float duration, bool overshoot)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eval = overshoot ? EvaluateOutBack(t) : (1f - (1f - t) * (1f - t));
            transform.localScale = Vector3.LerpUnclamped(from, to, eval);
            yield return null;
        }
        transform.localScale = to;
        scaleCoroutine = null;
    }

    private static float EvaluateOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }

    private void OnDisable()
    {
        if (scaleCoroutine != null)
        {
            StopCoroutine(scaleCoroutine);
            scaleCoroutine = null;
        }
        isPressed = false;
        if (initialized)
            transform.localScale = originalScale;
    }
}
