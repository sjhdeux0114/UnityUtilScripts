using System;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// ObjectCaptureRig(3D / UI Canvas 공용)를 이용해 대상 오브젝트들을 블랙홀 지점으로
/// 회전하며 늘어나 빨려 들어가게 하고(SuckIn) 반대로 튀어나오게 하는(Eject) 범용 이펙트.
/// </summary>
public class ObjectBlackHoleEffect : ObjectShaderEffectBase
{
    [Serializable]
    public class BlackHolePhaseSettings : TimingPhaseBase
    {
        [Header("소용돌이 회전")]
        public float swirlStrength = 10.5f;
        public float swirlFalloff = 2.6f;
        public float swirlPower = 1.6f;

        [Header("늘어남 & 흡입/방출")]
        [Range(1.0f, 3.5f)]
        public float stretchExponent = 2.1f;
        public float pullMaxRadius = 1.35f;
        public float pullPower = 1.9f;
        public float shrinkStrength = 2.2f;

        [Header("블랙홀 중심 페이드 / 글로우")]
        [Range(0f, 0.25f)]
        public float horizonRadius = 0.055f;
        public Color horizonTint = new Color(0.55f, 0.25f, 1f, 1f);
        [Range(0f, 2f)]
        public float horizonTintStrength = 0.45f;

        public static BlackHolePhaseSettings CreateDefaultSuckIn() => new BlackHolePhaseSettings
        {
            usePerTargetTimings = true,
            perTargetTimings = new[]
            {
                new TargetTiming(0.00f, 0.65f),
                new TargetTiming(0.14f, 0.65f),
                new TargetTiming(0.28f, 0.65f),
                new TargetTiming(0.42f, 0.65f),
                new TargetTiming(0.56f, 0.65f)
            },
            order = EffectOrder.LeftToRight,
            perTargetDuration = 0.65f,
            staggerDelay = 0.14f
        };

        public static BlackHolePhaseSettings CreateDefaultEject() => new BlackHolePhaseSettings
        {
            usePerTargetTimings = true,
            perTargetTimings = new[]
            {
                new TargetTiming(0.20f, 0.55f),
                new TargetTiming(0.10f, 0.55f),
                new TargetTiming(0.00f, 0.55f),
                new TargetTiming(0.10f, 0.55f),
                new TargetTiming(0.20f, 0.55f)
            },
            order = EffectOrder.CenterOutOneByOne,
            perTargetDuration = 0.55f,
            staggerDelay = 0.10f,
            progressCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 2.2f),
                new Keyframe(0.65f, 0.88f, 0.6f, 0.6f),
                new Keyframe(1f, 1f, 0f, 0f)
            ),
            swirlStrength = -9.0f,
            swirlFalloff = 2.4f,
            swirlPower = 1.5f,
            stretchExponent = 1.9f,
            pullPower = 1.7f,
            shrinkStrength = 2.0f,
            horizonTint = new Color(1f, 0.8f, 0.35f, 1f),
            horizonTintStrength = 0.55f
        };
    }

    [Header("블랙홀 쉐이더 및 기준 지점")]
    [SerializeField] private Shader blackHoleShader;
    [SerializeField] private Transform blackHolePoint;
    [FormerlySerializedAs("useCardsCenterIfUnset")]
    [SerializeField] private bool useTargetsCenterIfUnset = true;
    [SerializeField] private Vector3 blackHoleWorldPosition;
    [SerializeField] private Vector2 fallbackViewportCenter = new Vector2(0.5f, 0.5f);

    [Header("빨려듦 (Suck In) 설정")]
    [SerializeField] private BlackHolePhaseSettings suckInSettings = BlackHolePhaseSettings.CreateDefaultSuckIn();

    [Header("튀어나옴 (Eject) 설정")]
    [SerializeField] private BlackHolePhaseSettings ejectSettings = BlackHolePhaseSettings.CreateDefaultEject();

    private static readonly int PropCenter = Shader.PropertyToID("_Center");
    private static readonly int PropSwirlStrength = Shader.PropertyToID("_SwirlStrength");
    private static readonly int PropSwirlFalloff = Shader.PropertyToID("_SwirlFalloff");
    private static readonly int PropSwirlPower = Shader.PropertyToID("_SwirlPower");
    private static readonly int PropPullMaxRadius = Shader.PropertyToID("_PullMaxRadius");
    private static readonly int PropPullPower = Shader.PropertyToID("_PullPower");
    private static readonly int PropShrinkStrength = Shader.PropertyToID("_ShrinkStrength");
    private static readonly int PropStretchExponent = Shader.PropertyToID("_StretchExponent");
    private static readonly int PropHorizonRadius = Shader.PropertyToID("_HorizonRadius");
    private static readonly int PropHorizonTint = Shader.PropertyToID("_HorizonTint");
    private static readonly int PropHorizonTintStrength = Shader.PropertyToID("_HorizonTintStrength");

    public BlackHolePhaseSettings SuckInSettings => suckInSettings;
    public BlackHolePhaseSettings EjectSettings => ejectSettings;

    public void SetBlackHoleTarget(Transform target) => blackHolePoint = target;
    public void PlayEject(Action onComplete = null, Action<int> onTargetStart = null) => PlayReturn(onComplete, onTargetStart);

    [ContextMenu("Test Play (Suck In)")]
    private void TestPlay() { if (Application.isPlaying) Play(); }

    [ContextMenu("Test Eject")]
    private void TestEject() { if (Application.isPlaying) PlayEject(); }

    [ContextMenu("Test Swap")]
    private void TestSwap() { if (Application.isPlaying) PlaySwap(null); }

    protected override Shader ResolveShader()
        => blackHoleShader != null ? blackHoleShader : Shader.Find("Util/ObjectBlackHoleSwirl");

    protected override TimingPhaseBase GetOutTimingPhase()
        => suckInSettings ?? (suckInSettings = BlackHolePhaseSettings.CreateDefaultSuckIn());

    protected override TimingPhaseBase GetInTimingPhase()
        => ejectSettings ?? (ejectSettings = BlackHolePhaseSettings.CreateDefaultEject());

    protected override void ApplyOutShaderParameters(Material mat, Camera cam)
        => ApplyParams(mat, suckInSettings ?? BlackHolePhaseSettings.CreateDefaultSuckIn());

    protected override void ApplyInShaderParameters(Material mat, Camera cam)
        => ApplyParams(mat, ejectSettings ?? BlackHolePhaseSettings.CreateDefaultEject());

    protected override void UpdateShaderPerFrame(Material mat, Camera cam, int targetIndex, bool isInPhase)
    {
        Vector2 centerUV = ResolveCenterUV(cam);
        mat.SetVector(PropCenter, new Vector4(centerUV.x, centerUV.y, 0f, 0f));
    }

    private Vector2 ResolveCenterUV(Camera cam)
    {
        if (blackHolePoint != null)
        {
            Canvas c = blackHolePoint.GetComponentInParent<Canvas>();
            if (c != null && c.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, blackHolePoint.position);
                return new Vector2(sp.x / Mathf.Max(1f, Screen.width), sp.y / Mathf.Max(1f, Screen.height));
            }
            if (cam != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(blackHolePoint.position);
                if (vp.z >= 0f) return new Vector2(vp.x, vp.y);
            }
        }

        if (useTargetsCenterIfUnset && captureRig != null)
            return captureRig.GetTargetsCenterViewportUV(cam);

        return fallbackViewportCenter;
    }

    private static void ApplyParams(Material mat, BlackHolePhaseSettings s)
    {
        mat.SetFloat(PropSwirlStrength, s.swirlStrength);
        mat.SetFloat(PropSwirlFalloff, s.swirlFalloff);
        mat.SetFloat(PropSwirlPower, s.swirlPower);
        mat.SetFloat(PropPullMaxRadius, s.pullMaxRadius);
        mat.SetFloat(PropPullPower, s.pullPower);
        mat.SetFloat(PropShrinkStrength, s.shrinkStrength);
        mat.SetFloat(PropStretchExponent, s.stretchExponent);
        mat.SetFloat(PropHorizonRadius, s.horizonRadius);
        mat.SetColor(PropHorizonTint, s.horizonTint);
        mat.SetFloat(PropHorizonTintStrength, s.horizonTintStrength);
    }
}
