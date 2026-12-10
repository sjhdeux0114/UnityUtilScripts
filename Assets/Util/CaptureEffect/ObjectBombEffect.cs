using System;
using UnityEngine;

/// <summary>
/// ObjectCaptureRig(3D / UI Canvas 공용)를 이용해 중심점에서 폭탄이 터지듯
/// 대상 오브젝트들이 불규칙한 조각(Voronoi)으로 산산조각 나며 날아가게 하고(Explode),
/// 반대로 조각들이 모여 재조립되게 하는(Reassemble) 범용 폭탄 파편 이펙트.
/// </summary>
public class ObjectBombEffect : ObjectShaderEffectBase
{
    public enum BombCenterMode
    {
        /// <summary>지정된 bombPoint 또는 대상 전체 중심(미지정 시 fallbackViewportCenter)을 공통 폭발 중심으로 사용</summary>
        SharedPointOrTargetsCenter,
        /// <summary>각 대상 오브젝트 자신의 화면 중심을 개별 폭발 중심으로 사용</summary>
        EachTargetCenter
    }

    [Serializable]
    public class BombPhaseSettings : TimingPhaseBase
    {
        [Header("파편 분할 (Voronoi)")]
        [Range(3f, 30f)] public float shardDensity = 12f;
        [Range(0f, 1f)] public float shardIrregularity = 0.85f;

        [Header("폭발력 & 방사형 비산")]
        public float blastPush = 0.42f;
        public float radialSpread = 1.35f;
        [Range(0.5f, 4f)] public float blastPower = 2.1f;
        [Range(0f, 1f)] public float centerBoost = 0.30f;
        [Range(0f, 0.8f)] public float shockwaveDelay = 0.22f;
        [Range(0f, 1f)] public float scatterJitter = 0.65f;
        public float gravity = 0.45f;

        [Header("조각 회전 & 3D 텀블링 / 스케일")]
        public float spinStrength = 1.4f;
        public float tumbleStrength = 1.1f;
        [Range(0f, 0.8f)] public float tumbleDimStrength = 0.30f;
        [Range(0f, 0.6f)] public float popScale = 0.16f;
        [Range(0.05f, 1.2f)] public float endScale = 0.45f;
        public float shrinkPower = 1.3f;
        [Range(0.2f, 0.98f)] public float fadeStart = 0.62f;

        [Header("균열 발광 & 폭발 화염 틴트")]
        public Color crackColor = new Color(1.0f, 0.65f, 0.2f, 1f);
        [Range(0f, 0.25f)] public float crackWidth = 0.07f;
        [Range(0f, 3f)] public float crackGlow = 1.25f;
        public Color explosionTint = new Color(1.0f, 0.45f, 0.12f, 1f);
        [Range(0f, 2f)] public float explosionTintStrength = 0.45f;

        public static BombPhaseSettings CreateDefaultExplode() => new BombPhaseSettings
        {
            usePerTargetTimings = true,
            perTargetTimings = new[]
            {
                new TargetTiming(0.06f, 0.85f),
                new TargetTiming(0.03f, 0.85f),
                new TargetTiming(0.00f, 0.85f),
                new TargetTiming(0.03f, 0.85f),
                new TargetTiming(0.06f, 0.85f)
            },
            order = EffectOrder.CenterOut,
            perTargetDuration = 0.85f,
            staggerDelay = 0.03f
        };

        public static BombPhaseSettings CreateDefaultReassemble() => new BombPhaseSettings
        {
            usePerTargetTimings = true,
            perTargetTimings = new[]
            {
                new TargetTiming(0.00f, 0.65f),
                new TargetTiming(0.05f, 0.65f),
                new TargetTiming(0.10f, 0.65f),
                new TargetTiming(0.05f, 0.65f),
                new TargetTiming(0.00f, 0.65f)
            },
            order = EffectOrder.EdgesIn,
            perTargetDuration = 0.65f,
            staggerDelay = 0.05f,
            progressCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 2.0f),
                new Keyframe(0.7f, 0.9f, 0.5f, 0.5f),
                new Keyframe(1f, 1f, 0f, 0f)
            ),
            blastPush = 0.36f,
            radialSpread = 1.15f,
            blastPower = 1.8f,
            centerBoost = 0.20f,
            shockwaveDelay = 0.15f,
            gravity = 0.25f,
            spinStrength = -1.2f,
            tumbleStrength = -0.9f,
            popScale = 0.10f,
            crackColor = new Color(1.0f, 0.85f, 0.35f, 1f),
            crackGlow = 1.0f,
            explosionTint = new Color(1.0f, 0.8f, 0.35f, 1f),
            explosionTintStrength = 0.35f
        };
    }

    [Header("폭탄 파편 쉐이더 및 폭발 중심점")]
    [SerializeField] private Shader bombShader;
    [SerializeField] private BombCenterMode centerMode = BombCenterMode.SharedPointOrTargetsCenter;
    [SerializeField] private Transform bombPoint;
    [SerializeField] private bool useTargetsCenterIfUnset = true;
    [SerializeField] private Vector2 fallbackViewportCenter = new Vector2(0.5f, 0.5f);
    [Tooltip("조각 분할 패턴의 기준 시드 (대상 인덱스마다 자동으로 서로 다른 시드가 더해집니다)")]
    [SerializeField] private float randomSeed = 1.0f;

    [Header("폭발 비산 (Explode) 설정")]
    [SerializeField] private BombPhaseSettings explodeSettings = BombPhaseSettings.CreateDefaultExplode();

    [Header("조각 재조립 (Reassemble) 설정")]
    [SerializeField] private BombPhaseSettings reassembleSettings = BombPhaseSettings.CreateDefaultReassemble();

    private static readonly int PropBombCenter = Shader.PropertyToID("_BombCenter");
    private static readonly int PropRandomSeed = Shader.PropertyToID("_RandomSeed");
    private static readonly int PropShardDensity = Shader.PropertyToID("_ShardDensity");
    private static readonly int PropShardIrregularity = Shader.PropertyToID("_ShardIrregularity");
    private static readonly int PropBlastPush = Shader.PropertyToID("_BlastPush");
    private static readonly int PropRadialSpread = Shader.PropertyToID("_RadialSpread");
    private static readonly int PropBlastPower = Shader.PropertyToID("_BlastPower");
    private static readonly int PropCenterBoost = Shader.PropertyToID("_CenterBoost");
    private static readonly int PropShockwaveDelay = Shader.PropertyToID("_ShockwaveDelay");
    private static readonly int PropScatterJitter = Shader.PropertyToID("_ScatterJitter");
    private static readonly int PropGravity = Shader.PropertyToID("_Gravity");
    private static readonly int PropSpinStrength = Shader.PropertyToID("_SpinStrength");
    private static readonly int PropTumbleStrength = Shader.PropertyToID("_TumbleStrength");
    private static readonly int PropTumbleDimStrength = Shader.PropertyToID("_TumbleDimStrength");
    private static readonly int PropPopScale = Shader.PropertyToID("_PopScale");
    private static readonly int PropEndScale = Shader.PropertyToID("_EndScale");
    private static readonly int PropShrinkPower = Shader.PropertyToID("_ShrinkPower");
    private static readonly int PropFadeStart = Shader.PropertyToID("_FadeStart");
    private static readonly int PropCrackColor = Shader.PropertyToID("_CrackColor");
    private static readonly int PropCrackWidth = Shader.PropertyToID("_CrackWidth");
    private static readonly int PropCrackGlow = Shader.PropertyToID("_CrackGlow");
    private static readonly int PropExplosionTint = Shader.PropertyToID("_ExplosionTint");
    private static readonly int PropExplosionTintStrength = Shader.PropertyToID("_ExplosionTintStrength");

    public BombPhaseSettings ExplodeSettings => explodeSettings;
    public BombPhaseSettings ReassembleSettings => reassembleSettings;

    public void SetBombTarget(Transform target) => bombPoint = target;
    public void SetCenterMode(BombCenterMode mode) => centerMode = mode;
    public void PlayReassemble(Action onComplete = null, Action<int> onTargetStart = null) => PlayReturn(onComplete, onTargetStart);

    [ContextMenu("Test Play (Explode)")]
    private void TestPlay() { if (Application.isPlaying) Play(); }

    [ContextMenu("Test Reassemble")]
    private void TestReassemble() { if (Application.isPlaying) PlayReassemble(); }

    [ContextMenu("Test Swap")]
    private void TestSwap() { if (Application.isPlaying) PlaySwap(null); }

    protected override Shader ResolveShader()
        => bombShader != null ? bombShader : Shader.Find("Util/ObjectBombShatter");

    protected override TimingPhaseBase GetOutTimingPhase()
        => explodeSettings ?? (explodeSettings = BombPhaseSettings.CreateDefaultExplode());

    protected override TimingPhaseBase GetInTimingPhase()
        => reassembleSettings ?? (reassembleSettings = BombPhaseSettings.CreateDefaultReassemble());

    protected override void ApplyOutShaderParameters(Material mat, Camera cam)
        => ApplyParams(mat, explodeSettings ?? BombPhaseSettings.CreateDefaultExplode());

    protected override void ApplyInShaderParameters(Material mat, Camera cam)
        => ApplyParams(mat, reassembleSettings ?? BombPhaseSettings.CreateDefaultReassemble());

    protected override void UpdateShaderPerFrame(Material mat, Camera cam, int targetIndex, bool isInPhase)
    {
        Vector2 centerUV = ResolveCenterUV(cam, targetIndex);
        mat.SetVector(PropBombCenter, new Vector4(centerUV.x, centerUV.y, 0f, 0f));
        mat.SetFloat(PropRandomSeed, randomSeed + targetIndex * 17.31f);
    }

    private Vector2 ResolveCenterUV(Camera cam, int targetIndex)
    {
        if (centerMode == BombCenterMode.EachTargetCenter && captureRig != null)
            return captureRig.GetTargetViewportUV(cam, targetIndex);

        if (bombPoint != null)
        {
            Canvas c = bombPoint.GetComponentInParent<Canvas>();
            if (c != null && c.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, bombPoint.position);
                return new Vector2(sp.x / Mathf.Max(1f, Screen.width), sp.y / Mathf.Max(1f, Screen.height));
            }
            Camera activeCam = (c != null && c.rootCanvas.renderMode == RenderMode.ScreenSpaceCamera && c.rootCanvas.worldCamera != null)
                ? c.rootCanvas.worldCamera
                : cam;
            if (activeCam != null)
            {
                Vector3 vp = activeCam.WorldToViewportPoint(bombPoint.position);
                if (vp.z >= 0f) return new Vector2(vp.x, vp.y);
            }
        }

        if (useTargetsCenterIfUnset && captureRig != null)
            return captureRig.GetTargetsCenterViewportUV(cam);

        return fallbackViewportCenter;
    }

    private static void ApplyParams(Material mat, BombPhaseSettings s)
    {
        mat.SetFloat(PropShardDensity, s.shardDensity);
        mat.SetFloat(PropShardIrregularity, s.shardIrregularity);
        mat.SetFloat(PropBlastPush, s.blastPush);
        mat.SetFloat(PropRadialSpread, s.radialSpread);
        mat.SetFloat(PropBlastPower, s.blastPower);
        mat.SetFloat(PropCenterBoost, s.centerBoost);
        mat.SetFloat(PropShockwaveDelay, s.shockwaveDelay);
        mat.SetFloat(PropScatterJitter, s.scatterJitter);
        mat.SetFloat(PropGravity, s.gravity);
        mat.SetFloat(PropSpinStrength, s.spinStrength);
        mat.SetFloat(PropTumbleStrength, s.tumbleStrength);
        mat.SetFloat(PropTumbleDimStrength, s.tumbleDimStrength);
        mat.SetFloat(PropPopScale, s.popScale);
        mat.SetFloat(PropEndScale, s.endScale);
        mat.SetFloat(PropShrinkPower, s.shrinkPower);
        mat.SetFloat(PropFadeStart, s.fadeStart);
        mat.SetColor(PropCrackColor, s.crackColor);
        mat.SetFloat(PropCrackWidth, s.crackWidth);
        mat.SetFloat(PropCrackGlow, s.crackGlow);
        mat.SetColor(PropExplosionTint, s.explosionTint);
        mat.SetFloat(PropExplosionTintStrength, s.explosionTintStrength);
    }
}
