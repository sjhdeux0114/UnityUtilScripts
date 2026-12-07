using System.Collections;
using UnityEngine;

/// <summary>
/// 타격/크리티컬/당첨 순간에 Time.timeScale을 짧게 멈추거나 느리게 해 타격감을 살리는 히트스톱 유틸.
/// 씬에 미리 배치하지 않아도 HitStop.Trigger(0.06f) 한 줄로 자동 생성되어 동작한다.
/// </summary>
public class HitStop : MonoBehaviour
{
    private static HitStop instance;
    private Coroutine activeRoutine;
    private float savedTimeScale = 1f;
    private bool isStopped;

    private static HitStop Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject go = new GameObject("[HitStop]");
                go.hideFlags = HideFlags.HideAndDontSave;
                DontDestroyOnLoad(go);
                instance = go.AddComponent<HitStop>();
            }
            return instance;
        }
    }

    public static bool IsActive => instance != null && instance.isStopped;

    /// <summary>
    /// 실시간 duration초 동안 Time.timeScale을 targetTimeScale(기본 0.02)로 낮춘 뒤 원래 배속으로 복구한다.
    /// </summary>
    public static void Trigger(float duration = 0.06f, float targetTimeScale = 0.02f)
    {
        if (duration <= 0f) return;
        Instance.StartHitStop(duration, Mathf.Clamp(targetTimeScale, 0f, 1f));
    }

    /// <summary>
    /// 진행 중인 히트스톱을 즉시 해제하고 원래 Time.timeScale로 복구한다.
    /// </summary>
    public static void Cancel()
    {
        if (instance != null)
            instance.RestoreTimeScale();
    }

    private void StartHitStop(float duration, float targetScale)
    {
        if (!isStopped)
            savedTimeScale = Time.timeScale;

        if (activeRoutine != null)
            StopCoroutine(activeRoutine);

        activeRoutine = StartCoroutine(HitStopRoutine(duration, targetScale));
    }

    private IEnumerator HitStopRoutine(float duration, float targetScale)
    {
        isStopped = true;
        Time.timeScale = targetScale;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        RestoreTimeScale();
    }

    private void RestoreTimeScale()
    {
        if (activeRoutine != null)
        {
            StopCoroutine(activeRoutine);
            activeRoutine = null;
        }

        if (isStopped)
        {
            Time.timeScale = savedTimeScale;
            isStopped = false;
        }
    }

    private void OnDisable() => RestoreTimeScale();
    private void OnDestroy() => RestoreTimeScale();
}
