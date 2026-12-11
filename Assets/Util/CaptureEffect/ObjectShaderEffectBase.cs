using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// ObjectCaptureRig를 공유하여 대상 오브젝트(3D/UI 공용)별 캡처 → 쉐이더 연출(Out/In/Swap)을 공통 실행하는 추상 베이스.
/// </summary>
public abstract class ObjectShaderEffectBase : MonoBehaviour
{
    public enum EffectOrder
    {
        LeftToRight,
        RightToLeft,
        CenterOut,
        EdgesIn,
        CenterOutOneByOne,
        EdgesInOneByOne,
        Random
    }

    [Serializable]
    public struct TargetTiming
    {
        [Tooltip("출발 전 대기 시간(초) — 페이즈 시작 시점 기준")]
        public float startDelay;
        [Tooltip("연출 지속 시간(초). 0 이하이면 기본 Per Target Duration 사용")]
        public float duration;
        [Tooltip("도착(완료) 시 쿵 박힘/떨림 및 효과음 재생 여부")]
        public bool Complete_Bomb;
        public SndClass sndBomb;

        public TargetTiming(float startDelay, float duration, bool bomb = false, SndClass sndBomb = null)
        {
            this.startDelay = startDelay;
            this.duration = duration;
            this.Complete_Bomb = bomb;
            this.sndBomb = sndBomb;
        }
    }

    [Serializable]
    public class TimingPhaseBase
    {
        [Header("개별 타이밍")]
        [FormerlySerializedAs("usePerCardTimings")]
        public bool usePerTargetTimings = true;
        [FormerlySerializedAs("perCardTimings")]
        public TargetTiming[] perTargetTimings;

        [Header("공통 순서 및 기본 타이밍 (폴백)")]
        public EffectOrder order = EffectOrder.LeftToRight;
        [FormerlySerializedAs("perCardDuration")]
        public float perTargetDuration = 0.65f;
        public float staggerDelay = 0.14f;
        public AnimationCurve progressCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    }

    [Header("공유 캡처 리그 (3D / UI Canvas 공용)")]
    [SerializeField] protected ObjectCaptureRig captureRig;

    [Header("Swap 중간 대기 시간")]
    [SerializeField] protected float holdBetweenPhases = 0.15f;
    public float HoldBetweenPhases { get => holdBetweenPhases; set => holdBetweenPhases = Mathf.Max(0f, value); }

    protected static readonly int PropProgress = Shader.PropertyToID("_Progress");
    protected static readonly int PropAspect = Shader.PropertyToID("_Aspect");
    protected static readonly int PropRecoverAlpha = Shader.PropertyToID("_RecoverAlphaFromColor");

    private Material[] runtimeMaterials;
    private Coroutine runningCoroutine;

    public bool IsPlaying => runningCoroutine != null;
    public ObjectCaptureRig CaptureRig => captureRig;

    protected virtual void Reset()
    {
        if (captureRig == null) captureRig = GetComponent<ObjectCaptureRig>();
    }

    protected virtual void Awake()
    {
        if (captureRig == null) captureRig = GetComponent<ObjectCaptureRig>();
    }

    public void SetCaptureRig(ObjectCaptureRig rig) => captureRig = rig;

    public void Play(Action onComplete = null, Action<int> onTargetStart = null)
    {
        if (!PrepareRun(out Camera cam)) { onComplete?.Invoke(); return; }
        captureRig.RestoreAllTargetsVisuals();
        captureRig.SetOverlayCanvasActive(true);
        runningCoroutine = StartCoroutine(OutOnlyRoutine(cam, onComplete, onTargetStart));
    }

    public void PlayReturn(Action onComplete = null, Action<int> onTargetStart = null)
    {
        if (!PrepareRun(out Camera cam)) { onComplete?.Invoke(); return; }
        captureRig.SetOverlayCanvasActive(true);
        runningCoroutine = StartCoroutine(InOnlyRoutine(cam, onComplete, onTargetStart));
    }

    public void PlaySwap(
        Action onSwapTargets,
        Action onComplete = null,
        Action<int> onOutTargetStart = null,
        Action<int> onInTargetStart = null)
    {
        if (!PrepareRun(out Camera cam)) { onSwapTargets?.Invoke(); onComplete?.Invoke(); return; }
        captureRig.RestoreAllTargetsVisuals();
        captureRig.SetOverlayCanvasActive(true);
        runningCoroutine = StartCoroutine(SwapRoutine(cam, onSwapTargets, onComplete, onOutTargetStart, onInTargetStart));
    }

    [ContextMenu("Restore Targets")]
    public void RestoreTargets()
    {
        CancelInternal();
        if (captureRig != null) captureRig.RestoreAll();
    }

    internal void CancelInternal()
    {
        if (runningCoroutine != null)
        {
            StopCoroutine(runningCoroutine);
            runningCoroutine = null;
        }
        if (captureRig != null) captureRig.ReleaseOwner(this);
    }

    protected abstract Shader ResolveShader();
    protected abstract TimingPhaseBase GetOutTimingPhase();
    protected abstract TimingPhaseBase GetInTimingPhase();
    protected abstract void ApplyOutShaderParameters(Material mat, Camera cam);
    protected abstract void ApplyInShaderParameters(Material mat, Camera cam);
    protected abstract void UpdateShaderPerFrame(Material mat, Camera cam, int targetIndex, bool isInPhase);

    protected bool PrepareRun(out Camera cam)
    {
        cam = null;
        if (captureRig == null)
        {
            captureRig = GetComponent<ObjectCaptureRig>();
            if (captureRig == null)
            {
#if UNITY_6000_0_OR_NEWER || UNITY_2023_1_OR_NEWER
                captureRig = FindFirstObjectByType<ObjectCaptureRig>();
#else
                captureRig = FindObjectOfType<ObjectCaptureRig>();
#endif
            }
        }

        if (captureRig == null)
        {
            Debug.LogError($"[{GetType().Name}] ObjectCaptureRig가 연결되어 있지 않습니다.", this);
            return false;
        }

        CancelInternal();
        if (!captureRig.TryAcquire(this, out cam)) return false;
        return EnsureMaterials(captureRig.TargetCount);
    }

    private bool EnsureMaterials(int count)
    {
        Shader shader = ResolveShader();
        if (shader == null)
        {
            Debug.LogError($"[{GetType().Name}] 쉐이더를 찾을 수 없습니다. Inspector의 Shader 슬롯을 연결해 주세요.", this);
            return false;
        }

        if (runtimeMaterials != null && runtimeMaterials.Length == count)
        {
            bool valid = true;
            for (int i = 0; i < count; i++)
            {
                if (runtimeMaterials[i] == null || runtimeMaterials[i].shader != shader) { valid = false; break; }
            }
            if (valid) return true;
        }

        ReleaseMaterials();
        runtimeMaterials = new Material[count];
        for (int i = 0; i < count; i++)
            runtimeMaterials[i] = new Material(shader);
        return true;
    }

    private void ReleaseMaterials()
    {
        if (runtimeMaterials == null) return;
        for (int i = 0; i < runtimeMaterials.Length; i++)
        {
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }
        runtimeMaterials = null;
    }

    private void ApplyCommonShaderProperties(Material mat, Camera cam)
    {
        float w = cam != null ? cam.pixelWidth : Screen.width;
        float h = cam != null ? cam.pixelHeight : Screen.height;
        mat.SetFloat(PropAspect, w / Mathf.Max(1f, h));
        mat.SetFloat(PropRecoverAlpha, captureRig.RecoverAlphaFromColor);
    }

    private IEnumerator OutOnlyRoutine(Camera cam, Action onComplete, Action<int> onTargetStart)
    {
        yield return OutPhaseRoutine(cam, onTargetStart);
        captureRig.SetOverlayCanvasActive(false);
        captureRig.ReleaseOwner(this);
        runningCoroutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator InOnlyRoutine(Camera cam, Action onComplete, Action<int> onTargetStart)
    {
        captureRig.RestoreAllTargetsVisuals();
        captureRig.HideAllTargetsVisuals();
        yield return null;

        yield return InPhaseRoutine(cam, onTargetStart);
        captureRig.SetOverlayCanvasActive(false);
        captureRig.ReleaseOwner(this);
        runningCoroutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator SwapRoutine(
        Camera cam,
        Action onSwapTargets,
        Action onComplete,
        Action<int> onOutTargetStart,
        Action<int> onInTargetStart)
    {
        yield return OutPhaseRoutine(cam, onOutTargetStart);

        if (holdBetweenPhases > 0f)
            yield return WaitCache.Seconds(holdBetweenPhases);

        captureRig.RestoreAllTargetsVisuals();
        onSwapTargets?.Invoke();
        captureRig.HideAllTargetsVisuals();
        yield return null;

        yield return InPhaseRoutine(cam, onInTargetStart);

        captureRig.SetOverlayCanvasActive(false);
        captureRig.ReleaseOwner(this);
        runningCoroutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator OutPhaseRoutine(Camera cam, Action<int> onTargetStart)
    {
        TimingPhaseBase phase = GetOutTimingPhase();
        GameObject[] targets = captureRig.Targets;
        int count = targets.Length;

        ResolveTimings(count, phase, out float[] startDelays, out float[] durations, out float totalTime);
        bool[] started = new bool[count];
        bool[] finished = new bool[count];

        float elapsed = 0f;
        while (elapsed < totalTime)
        {
            for (int i = 0; i < count; i++)
            {
                if (targets[i] == null || finished[i]) continue;
                float localTime = elapsed - startDelays[i];
                if (localTime < 0f) continue;

                if (!started[i])
                {
                    started[i] = true;
                    captureRig.CaptureSingleTarget(cam, i);

                    Material mat = runtimeMaterials[i];
                    ApplyCommonShaderProperties(mat, cam);
                    ApplyOutShaderParameters(mat, cam);
                    UpdateShaderPerFrame(mat, cam, i, isInPhase: false);
                    mat.SetFloat(PropProgress, 0f);

                    captureRig.ShowOverlay(i, mat);
                    captureRig.HideSingleTargetVisuals(i);
                    onTargetStart?.Invoke(i);
                }

                float normalized = Mathf.Clamp01(localTime / durations[i]);
                float progress = Mathf.Clamp01(phase.progressCurve.Evaluate(normalized));
                UpdateShaderPerFrame(runtimeMaterials[i], cam, i, isInPhase: false);
                runtimeMaterials[i].SetFloat(PropProgress, progress);

                if (normalized >= 1f)
                {
                    finished[i] = true;
                    captureRig.HideOverlay(i);
                    if (TryGetBombTiming(phase, i, out TargetTiming bombTiming))
                        captureRig.PlayBombSoundOnly(bombTiming.sndBomb);
                }
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        captureRig.HideAllOverlays();
    }

    private IEnumerator InPhaseRoutine(Camera cam, Action<int> onTargetStart)
    {
        TimingPhaseBase phase = GetInTimingPhase();
        GameObject[] targets = captureRig.Targets;
        int count = targets.Length;

        captureRig.RestoreAllTargetsVisuals();
        for (int i = 0; i < count; i++)
        {
            if (targets[i] == null) continue;
            captureRig.CaptureSingleTarget(cam, i);
            captureRig.HideSingleTargetVisuals(i);
            captureRig.HideOverlay(i);
        }

        ResolveTimings(count, phase, out float[] startDelays, out float[] durations, out float totalTime);
        bool[] started = new bool[count];
        bool[] finished = new bool[count];

        float elapsed = 0f;
        while (elapsed < totalTime)
        {
            for (int i = 0; i < count; i++)
            {
                if (targets[i] == null || finished[i]) continue;
                float localTime = elapsed - startDelays[i];
                if (localTime < 0f) continue;

                if (!started[i])
                {
                    started[i] = true;
                    Material mat = runtimeMaterials[i];
                    ApplyCommonShaderProperties(mat, cam);
                    ApplyInShaderParameters(mat, cam);
                    UpdateShaderPerFrame(mat, cam, i, isInPhase: true);
                    mat.SetFloat(PropProgress, 1f);

                    captureRig.ShowOverlay(i, mat);
                    onTargetStart?.Invoke(i);
                }

                float normalized = Mathf.Clamp01(localTime / durations[i]);
                float returnEval = Mathf.Clamp01(phase.progressCurve.Evaluate(normalized));
                UpdateShaderPerFrame(runtimeMaterials[i], cam, i, isInPhase: true);
                runtimeMaterials[i].SetFloat(PropProgress, 1f - returnEval);

                if (normalized >= 1f)
                {
                    finished[i] = true;
                    captureRig.HideOverlay(i);
                    captureRig.RestoreSingleTargetVisuals(i);
                    if (TryGetBombTiming(phase, i, out TargetTiming bombTiming))
                        captureRig.TriggerCompleteBomb(i, bombTiming.sndBomb, cam);
                }
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        for (int i = 0; i < count; i++)
        {
            captureRig.HideOverlay(i);
            if (!finished[i])
            {
                captureRig.RestoreSingleTargetVisuals(i);
                if (TryGetBombTiming(phase, i, out TargetTiming bombTiming))
                    captureRig.TriggerCompleteBomb(i, bombTiming.sndBomb, cam);
            }
        }

        while (captureRig.HasActiveBombImpacts)
            yield return null;
    }

    private static bool TryGetBombTiming(TimingPhaseBase phase, int index, out TargetTiming timing)
    {
        timing = default;
        if (phase == null || !phase.usePerTargetTimings || phase.perTargetTimings == null) return false;
        if (index < 0 || index >= phase.perTargetTimings.Length) return false;
        timing = phase.perTargetTimings[index];
        return timing.Complete_Bomb;
    }

    private static float[] BuildStartDelays(int count, EffectOrder orderMode, float stepDelay)
    {
        float[] delays = new float[count];
        float step = Mathf.Max(0f, stepDelay);
        float center = (count - 1) * 0.5f;

        switch (orderMode)
        {
            case EffectOrder.LeftToRight:
                for (int i = 0; i < count; i++) delays[i] = i * step;
                break;
            case EffectOrder.RightToLeft:
                for (int i = 0; i < count; i++) delays[i] = (count - 1 - i) * step;
                break;
            case EffectOrder.CenterOut:
                for (int i = 0; i < count; i++) delays[i] = Mathf.Abs(i - center) * step;
                break;
            case EffectOrder.EdgesIn:
                for (int i = 0; i < count; i++) delays[i] = (center - Mathf.Abs(i - center)) * step;
                break;
            case EffectOrder.CenterOutOneByOne:
            {
                int[] ord = new int[count];
                for (int i = 0; i < count; i++) ord[i] = i;
                Array.Sort(ord, (a, b) =>
                {
                    int cmp = Mathf.Abs(a - center).CompareTo(Mathf.Abs(b - center));
                    return cmp != 0 ? cmp : a.CompareTo(b);
                });
                for (int r = 0; r < count; r++) delays[ord[r]] = r * step;
                break;
            }
            case EffectOrder.EdgesInOneByOne:
            {
                int[] ord = new int[count];
                for (int i = 0; i < count; i++) ord[i] = i;
                Array.Sort(ord, (a, b) =>
                {
                    int cmp = Mathf.Abs(b - center).CompareTo(Mathf.Abs(a - center));
                    return cmp != 0 ? cmp : a.CompareTo(b);
                });
                for (int r = 0; r < count; r++) delays[ord[r]] = r * step;
                break;
            }
            case EffectOrder.Random:
            {
                int[] ord = new int[count];
                for (int i = 0; i < count; i++) ord[i] = i;
                ord.Shuffle();
                for (int r = 0; r < count; r++) delays[ord[r]] = r * step;
                break;
            }
        }
        return delays;
    }

    private static void ResolveTimings(int count, TimingPhaseBase phase, out float[] startDelays, out float[] durations, out float totalTime)
    {
        float[] fallbackDelays = BuildStartDelays(count, phase.order, phase.staggerDelay);
        float fallbackDur = Mathf.Max(0.01f, phase.perTargetDuration);

        startDelays = new float[count];
        durations = new float[count];
        totalTime = 0f;

        bool hasCustom = phase.usePerTargetTimings && phase.perTargetTimings != null && phase.perTargetTimings.Length > 0;
        for (int i = 0; i < count; i++)
        {
            if (hasCustom && i < phase.perTargetTimings.Length)
            {
                TargetTiming t = phase.perTargetTimings[i];
                startDelays[i] = Mathf.Max(0f, t.startDelay);
                durations[i] = t.duration > 0f ? Mathf.Max(0.01f, t.duration) : fallbackDur;
            }
            else
            {
                startDelays[i] = fallbackDelays[i];
                durations[i] = fallbackDur;
            }

            float end = startDelays[i] + durations[i];
            if (end > totalTime) totalTime = end;
        }
    }

    protected virtual void OnDestroy()
    {
        CancelInternal();
        ReleaseMaterials();
    }
}
