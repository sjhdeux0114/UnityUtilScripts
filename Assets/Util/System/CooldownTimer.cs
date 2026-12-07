using System;
using UnityEngine;

/// <summary>
/// 스킬 쿨타임, 스폰 주기, 버프 지속시간 등에 사용하는 Zero-GC 경량 struct 타이머.
/// 사용 예:
///   private CooldownTimer attackCd = new CooldownTimer(1.5f);
///   void Update() { if (attackCd.Tick(Time.deltaTime)) { Attack(); attackCd.Reset(); } }
/// </summary>
[Serializable]
public struct CooldownTimer
{
    [SerializeField] private float duration;
    [SerializeField] private float elapsed;

    public float Duration
    {
        get => duration;
        set => duration = Mathf.Max(0f, value);
    }

    public float Elapsed => elapsed;

    /// <summary> 남은 시간(초) </summary>
    public float Remaining => Mathf.Max(0f, duration - elapsed);

    /// <summary> 진행도 (0 = 시작, 1 = 완료). UI Image.fillAmount에 바로 사용 가능 </summary>
    public float Progress => duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);

    /// <summary> 남은 비율 (1 = 시작, 0 = 완료). 쿨타임 가림막 UI에 바로 사용 가능 </summary>
    public float RemainingRatio => 1f - Progress;

    /// <summary> 타이머가 완료(준비)되었는지 여부 </summary>
    public bool IsReady => elapsed >= duration;

    /// <param name="duration">쿨타임/주기 시간(초)</param>
    /// <param name="startReady">true면 생성 직후 바로 준비(IsReady == true) 상태</param>
    public CooldownTimer(float duration, bool startReady = false)
    {
        this.duration = Mathf.Max(0f, duration);
        this.elapsed = startReady ? this.duration : 0f;
    }

    /// <summary>
    /// 시간을 deltaTime만큼 진행시키고, 완료(IsReady) 상태이면 true를 반환한다.
    /// </summary>
    public bool Tick(float deltaTime)
    {
        if (elapsed < duration)
            elapsed = Mathf.Min(duration, elapsed + Mathf.Max(0f, deltaTime));
        return IsReady;
    }

    /// <summary>
    /// 주기적 반복용: 완료되면 자동으로 타이머를 리셋(잔여 시간 유지)하고 true를 반환한다.
    /// </summary>
    public bool TickAndAutoReset(float deltaTime)
    {
        if (duration <= 0f) return true;
        elapsed += Mathf.Max(0f, deltaTime);
        if (elapsed >= duration)
        {
            elapsed -= duration;
            return true;
        }
        return false;
    }

    /// <summary> 타이머를 0부터 다시 시작한다. </summary>
    public void Reset() => elapsed = 0f;

    /// <summary> 새 지속 시간으로 변경하면서 0부터 다시 시작한다. </summary>
    public void Reset(float newDuration)
    {
        duration = Mathf.Max(0f, newDuration);
        elapsed = 0f;
    }

    /// <summary> 타이머를 즉시 완료(IsReady = true) 상태로 만든다. </summary>
    public void FinishImmediately() => elapsed = duration;
}
