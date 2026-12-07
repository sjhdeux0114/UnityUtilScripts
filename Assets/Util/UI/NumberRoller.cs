using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 점수, 크레딧, 배당금 등의 숫자가 부드럽게 카운트업/다운되는 롤링 연출 컴포넌트.
/// TMP_Text(UGUI/3D), uGUI Text, ImageNumber를 모두 자동 감지해 지원한다.
/// </summary>
public class NumberRoller : MonoBehaviour
{
    [Header("대상 텍스트 (비워두면 같은 오브젝트에서 자동 탐색)")]
    [SerializeField] private TMP_Text tmpText;
    [SerializeField] private Text uiText;
    [SerializeField] private ImageNumber imageNumber;

    [Header("롤링 설정")]
    [SerializeField] private float defaultDuration = 0.65f;
    [SerializeField] private ZoomEaseType easeType = ZoomEaseType.EaseOutCubic;
    [SerializeField] private AnimationCurve customCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private bool useUnscaledTime = false;

    [Header("표시 포맷 (TMP / Text 전용)")]
    [SerializeField] private bool useCommaFormat = true;
    [SerializeField] private string prefix = "";
    [SerializeField] private string suffix = "";

    [Header("틱 사운드 (선택)")]
    [SerializeField] private SndClass tickSound = null;
    [SerializeField] private float tickSoundInterval = 0.06f;

    private long currentValue;
    private long targetValue;
    private Coroutine rollCoroutine;
    private Action onCompleteCallback;

    public long CurrentValue => currentValue;
    public long TargetValue => targetValue;
    public bool IsRolling => rollCoroutine != null;

    private void Awake()
    {
        EnsureTargets();
    }

    private void OnValidate()
    {
        if (easeType != ZoomEaseType.Custom)
            customCurve = ZoomOn.BuildEaseCurve(easeType);
    }

    private void EnsureTargets()
    {
        if (tmpText == null) tmpText = GetComponent<TMP_Text>();
        if (uiText == null) uiText = GetComponent<Text>();
        if (imageNumber == null) imageNumber = GetComponent<ImageNumber>();
    }

    /// <summary>
    /// 애니메이션 없이 즉시 숫자를 표시한다.
    /// </summary>
    public void SetImmediate(long value)
    {
        EnsureTargets();
        StopRolling();
        currentValue = value;
        targetValue = value;
        ApplyDisplay(value);
    }

    /// <summary>
    /// 현재 표시 중인 값에서 target까지 롤링 애니메이션을 재생한다.
    /// </summary>
    public void RollTo(long target, float duration = -1f, Action onComplete = null)
    {
        RollFromTo(currentValue, target, duration, onComplete);
    }

    /// <summary>
    /// from에서 to까지 숫자를 롤링 애니메이션으로 표시한다.
    /// </summary>
    public void RollFromTo(long from, long to, float duration = -1f, Action onComplete = null)
    {
        EnsureTargets();
        StopRolling();

        currentValue = from;
        targetValue = to;
        onCompleteCallback = onComplete;

        float safeDuration = duration >= 0f ? duration : defaultDuration;
        if (safeDuration <= 0.001f || from == to || !gameObject.activeInHierarchy)
        {
            currentValue = to;
            ApplyDisplay(to);
            Action cb = onCompleteCallback;
            onCompleteCallback = null;
            cb?.Invoke();
            return;
        }

        rollCoroutine = StartCoroutine(RollRoutine(from, to, safeDuration));
    }

    /// <summary>
    /// 진행 중인 롤링을 즉시 목표값으로 스킵하고 완료 콜백을 호출한다.
    /// </summary>
    public void SkipToEnd()
    {
        if (!IsRolling) return;
        StopRolling();
        currentValue = targetValue;
        ApplyDisplay(targetValue);

        Action cb = onCompleteCallback;
        onCompleteCallback = null;
        cb?.Invoke();
    }

    /// <summary>
    /// 진행 중인 롤링을 현재 값에서 중단한다.
    /// </summary>
    public void StopRolling()
    {
        if (rollCoroutine != null)
        {
            StopCoroutine(rollCoroutine);
            rollCoroutine = null;
        }
    }

    private IEnumerator RollRoutine(long from, long to, float duration)
    {
        AnimationCurve curve = easeType != ZoomEaseType.Custom
            ? ZoomOn.BuildEaseCurve(easeType)
            : (customCurve != null && customCurve.keys.Length > 0 ? customCurve : AnimationCurve.Linear(0f, 0f, 1f, 1f));

        float elapsed = 0f;
        float soundTimer = 0f;
        long lastDisplayed = from;
        ApplyDisplay(from);

        while (elapsed < duration)
        {
            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            elapsed += dt;
            soundTimer += dt;

            float t = Mathf.Clamp01(elapsed / duration);
            float eval = curve.Evaluate(t);
            long value = from + (long)Math.Round((to - from) * (double)eval);

            if (value != lastDisplayed)
            {
                currentValue = value;
                lastDisplayed = value;
                ApplyDisplay(value);

                if (tickSound != null && tickSound.Clip != null && soundTimer >= tickSoundInterval)
                {
                    soundTimer = 0f;
                    if (SoundManager.Instance != null)
                        SoundManager.Instance.Play_Effect(tickSound);
                }
            }

            yield return null;
        }

        currentValue = to;
        ApplyDisplay(to);
        rollCoroutine = null;

        Action cb = onCompleteCallback;
        onCompleteCallback = null;
        cb?.Invoke();
    }

    private void ApplyDisplay(long value)
    {
        if (imageNumber != null)
        {
            int clamped = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, value));
            imageNumber.Set_Number(clamped);
            imageNumber._Number_Update();
        }

        if (tmpText != null || uiText != null)
        {
            string body = useCommaFormat ? value.ToString("N0") : value.ToString();
            string formatted = string.Concat(prefix, body, suffix);
            if (tmpText != null) tmpText.text = formatted;
            if (uiText != null) uiText.text = formatted;
        }
    }

    private void OnDisable()
    {
        StopRolling();
    }
}
