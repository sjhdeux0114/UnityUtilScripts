using UnityEngine;

/// <summary>
/// Perlin Noise + 지수 감쇠 기반의 범용 2D/3D 카메라 쉐이크 컴포넌트.
/// 한 줄 호출 예: CameraShake.ShakeMain(0.5f, 0.3f);
/// </summary>
public class CameraShake : MonoBehaviour
{
    [Header("기본 쉐이크 설정")]
    [Tooltip("2D 모드면 Z 이동 없이 X/Y 이동과 Z 회전만 적용합니다.")]
    [SerializeField] private bool is2D = false;
    [Tooltip("위치 흔들림 최대 강도")]
    [SerializeField] private Vector3 maxPositionOffset = new Vector3(0.4f, 0.4f, 0.15f);
    [Tooltip("회전 흔들림 최대 각도(도)")]
    [SerializeField] private Vector3 maxRotationAngles = new Vector3(1.5f, 1.5f, 3.0f);
    [Tooltip("노이즈 진동 주파수")]
    [SerializeField] private float frequency = 25f;
    [Tooltip("Time.timeScale = 0 일 때도 흔들림 적용")]
    [SerializeField] private bool useUnscaledTime = true;

    private Vector3 originalLocalPos;
    private Quaternion originalLocalRot;
    private bool hasOrigin;

    private float shakeDuration;
    private float shakeElapsed;
    private float shakeIntensity;
    private float seedX, seedY, seedZ;
    private bool isShaking;

    public bool IsShaking => isShaking;

    /// <summary>
    /// Camera.main에 CameraShake를 자동 탐색/부착해 즉시 쉐이크를 실행한다.
    /// </summary>
    public static void ShakeMain(float intensity = 0.5f, float duration = 0.25f)
    {
        Camera mainCam = Camera.main;
        if (mainCam == null) return;

        CameraShake shaker = mainCam.GetComponent<CameraShake>();
        if (shaker == null)
            shaker = mainCam.gameObject.AddComponent<CameraShake>();

        shaker.Shake(intensity, duration);
    }

    /// <summary>
    /// 지정 강도(0~1+ 권장)와 시간(초) 동안 카메라를 흔든다.
    /// 이미 흔들리는 중 더 강한 요청이 들어오면 자연스럽게 갱신된다.
    /// </summary>
    public void Shake(float intensity = 0.5f, float duration = 0.25f)
    {
        if (duration <= 0f || intensity <= 0f) return;

        if (!isShaking)
        {
            originalLocalPos = transform.localPosition;
            originalLocalRot = transform.localRotation;
            hasOrigin = true;
            seedX = Random.Range(0f, 100f);
            seedY = Random.Range(100f, 200f);
            seedZ = Random.Range(200f, 300f);
        }

        shakeIntensity = Mathf.Max(shakeIntensity, intensity);
        shakeDuration = Mathf.Max(shakeDuration - shakeElapsed, duration);
        shakeElapsed = 0f;
        isShaking = true;
    }

    /// <summary>
    /// 흔들림을 즉시 중단하고 원래 로컬 위치/회전으로 복구한다.
    /// </summary>
    public void StopShake()
    {
        if (!isShaking) return;
        isShaking = false;
        shakeIntensity = 0f;
        shakeDuration = 0f;
        shakeElapsed = 0f;

        if (hasOrigin)
        {
            transform.localPosition = originalLocalPos;
            transform.localRotation = originalLocalRot;
        }
    }

    private void LateUpdate()
    {
        if (!isShaking) return;

        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        shakeElapsed += dt;

        if (shakeElapsed >= shakeDuration)
        {
            StopShake();
            return;
        }

        float t = Mathf.Clamp01(shakeElapsed / shakeDuration);
        float damper = (1f - t) * (1f - t) * shakeIntensity;
        float time = (useUnscaledTime ? Time.unscaledTime : Time.time) * frequency;

        float nx = (Mathf.PerlinNoise(seedX, time) * 2f) - 1f;
        float ny = (Mathf.PerlinNoise(seedY, time) * 2f) - 1f;
        float nz = (Mathf.PerlinNoise(seedZ, time) * 2f) - 1f;

        Vector3 posOffset = new Vector3(
            nx * maxPositionOffset.x,
            ny * maxPositionOffset.y,
            is2D ? 0f : nz * maxPositionOffset.z
        ) * damper;

        Vector3 rotOffset = new Vector3(
            is2D ? 0f : ny * maxRotationAngles.x,
            is2D ? 0f : nx * maxRotationAngles.y,
            nz * maxRotationAngles.z
        ) * damper;

        transform.localPosition = originalLocalPos + posOffset;
        transform.localRotation = originalLocalRot * Quaternion.Euler(rotOffset);
    }

    private void OnDisable()
    {
        StopShake();
    }

    [ContextMenu("Test Shake")]
    private void TestShake()
    {
        if (!Application.isPlaying) return;
        Shake(0.6f, 0.35f);
    }
}
