using System;
using UnityEngine;

/// <summary>
/// ObjectCaptureRig(3D / UI Canvas 공용)를 이용해 대상 오브젝트들이 화면 중앙 토네이도 축을 쳐다보며
/// 3D 나선 공전으로 위로 상승하면서 점점 작아져 사라지는 범용 토네이도 이펙트.
/// </summary>
public class ObjectTornadoEffect : ObjectShaderEffectBase
{
    [Serializable]
    public class TornadoPhaseSettings : TimingPhaseBase
    {
        [Header("나선 공전")]
        public float orbitTurns = 2.2f;
        public float orbitPower = 1.35f;
        [Range(0f, 0.3f)] public float minOrbitRadius = 0.10f;
        [Range(0f, 0.35f)] public float topOrbitRadius = 0.05f;
        public float funnelPower = 1.2f;
        [Range(0f, 0.5f)] public float orbitVerticalTilt = 0.16f;

        [Header("상승 & 축소")]
        public float risePower = 1.45f;
        [Range(0.01f, 1.0f)] public float endScale = 0.08f;
        public float shrinkPower = 1.25f;

        [Header("중앙 주시 3D 회전 & 입체감")]
        [Range(-60f, 60f)] public float bankAngle = 18f;
        [Range(0f, 0.45f)] public float depthPerspective = 0.22f;
        [Range(0f, 1.0f)] public float perspectiveSkew = 0.45f;
        [Range(0f, 0.7f)] public float backDimStrength = 0.25f;

        [Header("바람 틴트")]
        public Color vortexTint = new Color(0.6f, 0.9f, 1f, 1f);
        [Range(0f, 1.5f)] public float vortexTintStrength = 0.25f;

        public static TornadoPhaseSettings CreateDefaultSweepUp() => new TornadoPhaseSettings
        {
            usePerTargetTimings = true,
            perTargetTimings = new[]
            {
                new TargetTiming(0.20f, 0.85f),
                new TargetTiming(0.10f, 0.85f),
                new TargetTiming(0.00f, 0.85f),
                new TargetTiming(0.10f, 0.85f),
                new TargetTiming(0.20f, 0.85f)
            },
            order = EffectOrder.CenterOut,
            perTargetDuration = 0.85f,
            staggerDelay = 0.10f
        };

        public static TornadoPhaseSettings CreateDefaultDropDown() => new TornadoPhaseSettings
        {
            usePerTargetTimings = true,
            perTargetTimings = new[]
            {
                new TargetTiming(0.00f, 0.65f),
                new TargetTiming(0.08f, 0.65f),
                new TargetTiming(0.16f, 0.65f),
                new TargetTiming(0.24f, 0.65f),
                new TargetTiming(0.32f, 0.65f)
            },
            order = EffectOrder.LeftToRight,
            perTargetDuration = 0.65f,
            staggerDelay = 0.08f,
            progressCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 2.0f),
                new Keyframe(0.7f, 0.9f, 0.5f, 0.5f),
                new Keyframe(1f, 1f, 0f, 0f)
            ),
            orbitTurns = -1.8f,
            orbitPower = 1.25f,
            orbitVerticalTilt = 0.14f,
            risePower = 1.35f,
            shrinkPower = 1.2f,
            bankAngle = -15f,
            depthPerspective = 0.20f,
            perspectiveSkew = 0.40f,
            backDimStrength = 0.20f,
            vortexTint = new Color(1f, 0.85f, 0.45f, 1f)
        };
    }

    [Header("토네이도 쉐이더 및 중심축/상단 지점")]
    [SerializeField] private Shader tornadoShader;
    [SerializeField] private Transform vortexCenterPoint;
    [SerializeField] private Vector2 vortexViewportCenter = new Vector2(0.5f, 0.5f);
    [SerializeField] private Transform topExitPoint;
    [SerializeField] private float topExitViewportY = 1.15f;

    [Header("상단 상승 회전 (Sweep Up) 설정")]
    [SerializeField] private TornadoPhaseSettings sweepUpSettings = TornadoPhaseSettings.CreateDefaultSweepUp();

    [Header("상단 하강 복귀 (Drop Down) 설정")]
    [SerializeField] private TornadoPhaseSettings dropDownSettings = TornadoPhaseSettings.CreateDefaultDropDown();

    private static readonly int PropCardOriginUV = Shader.PropertyToID("_CardOriginUV");
    private static readonly int PropVortexCenter = Shader.PropertyToID("_VortexCenter");
    private static readonly int PropTopY = Shader.PropertyToID("_TopY");
    private static readonly int PropOrbitTurns = Shader.PropertyToID("_OrbitTurns");
    private static readonly int PropOrbitPower = Shader.PropertyToID("_OrbitPower");
    private static readonly int PropMinOrbitRadius = Shader.PropertyToID("_MinOrbitRadius");
    private static readonly int PropTopOrbitRadius = Shader.PropertyToID("_TopOrbitRadius");
    private static readonly int PropFunnelPower = Shader.PropertyToID("_FunnelPower");
    private static readonly int PropOrbitVerticalTilt = Shader.PropertyToID("_OrbitVerticalTilt");
    private static readonly int PropRisePower = Shader.PropertyToID("_RisePower");
    private static readonly int PropEndScale = Shader.PropertyToID("_EndScale");
    private static readonly int PropShrinkPower = Shader.PropertyToID("_ShrinkPower");
    private static readonly int PropBankAngle = Shader.PropertyToID("_BankAngle");
    private static readonly int PropDepthPerspective = Shader.PropertyToID("_DepthPerspective");
    private static readonly int PropPerspectiveSkew = Shader.PropertyToID("_PerspectiveSkew");
    private static readonly int PropBackDimStrength = Shader.PropertyToID("_BackDimStrength");
    private static readonly int PropVortexTint = Shader.PropertyToID("_VortexTint");
    private static readonly int PropVortexTintStrength = Shader.PropertyToID("_VortexTintStrength");

    public TornadoPhaseSettings SweepUpSettings => sweepUpSettings;
    public TornadoPhaseSettings DropDownSettings => dropDownSettings;

    public void PlayDropDown(Action onComplete = null, Action<int> onTargetStart = null) => PlayReturn(onComplete, onTargetStart);

    [ContextMenu("Test Play (Sweep Up)")]
    private void TestPlay() { if (Application.isPlaying) Play(); }

    [ContextMenu("Test Drop Down")]
    private void TestDropDown() { if (Application.isPlaying) PlayDropDown(); }

    [ContextMenu("Test Swap")]
    private void TestSwap() { if (Application.isPlaying) PlaySwap(null); }

    protected override Shader ResolveShader()
        => tornadoShader != null ? tornadoShader : Shader.Find("Util/ObjectTornadoSweep");

    protected override TimingPhaseBase GetOutTimingPhase()
        => sweepUpSettings ?? (sweepUpSettings = TornadoPhaseSettings.CreateDefaultSweepUp());

    protected override TimingPhaseBase GetInTimingPhase()
        => dropDownSettings ?? (dropDownSettings = TornadoPhaseSettings.CreateDefaultDropDown());

    protected override void ApplyOutShaderParameters(Material mat, Camera cam)
        => ApplyParams(mat, sweepUpSettings ?? TornadoPhaseSettings.CreateDefaultSweepUp());

    protected override void ApplyInShaderParameters(Material mat, Camera cam)
        => ApplyParams(mat, dropDownSettings ?? TornadoPhaseSettings.CreateDefaultDropDown());

    protected override void UpdateShaderPerFrame(Material mat, Camera cam, int targetIndex, bool isInPhase)
    {
        Vector2 originUV = captureRig != null ? captureRig.GetTargetViewportUV(cam, targetIndex) : new Vector2(0.5f, 0.5f);
        Vector2 centerUV = vortexViewportCenter;
        if (vortexCenterPoint != null && cam != null)
        {
            Vector3 vp = cam.WorldToViewportPoint(vortexCenterPoint.position);
            if (vp.z >= 0f) centerUV = new Vector2(vp.x, vp.y);
        }

        float topY = topExitViewportY;
        if (topExitPoint != null && cam != null)
        {
            Vector3 vp = cam.WorldToViewportPoint(topExitPoint.position);
            if (vp.z >= 0f) topY = vp.y;
        }

        mat.SetVector(PropCardOriginUV, new Vector4(originUV.x, originUV.y, 0f, 0f));
        mat.SetVector(PropVortexCenter, new Vector4(centerUV.x, centerUV.y, 0f, 0f));
        mat.SetFloat(PropTopY, topY);
    }

    private static void ApplyParams(Material mat, TornadoPhaseSettings s)
    {
        mat.SetFloat(PropOrbitTurns, s.orbitTurns);
        mat.SetFloat(PropOrbitPower, s.orbitPower);
        mat.SetFloat(PropMinOrbitRadius, s.minOrbitRadius);
        mat.SetFloat(PropTopOrbitRadius, s.topOrbitRadius);
        mat.SetFloat(PropFunnelPower, s.funnelPower);
        mat.SetFloat(PropOrbitVerticalTilt, s.orbitVerticalTilt);
        mat.SetFloat(PropRisePower, s.risePower);
        mat.SetFloat(PropEndScale, s.endScale);
        mat.SetFloat(PropShrinkPower, s.shrinkPower);
        mat.SetFloat(PropBankAngle, s.bankAngle);
        mat.SetFloat(PropDepthPerspective, s.depthPerspective);
        mat.SetFloat(PropPerspectiveSkew, s.perspectiveSkew);
        mat.SetFloat(PropBackDimStrength, s.backDimStrength);
        mat.SetColor(PropVortexTint, s.vortexTint);
        mat.SetFloat(PropVortexTintStrength, s.vortexTintStrength);
    }
}
