using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// 3D 오브젝트뿐만 아니라 UI Canvas(ScreenSpaceOverlay / ScreenSpaceCamera / WorldSpace)의 Image·텍스트까지
/// 대상 오브젝트 1개씩 투명 배경 RenderTexture로 단독 캡처하고,
/// 여러 쉐이더 이펙트(BlackHole, Tornado 등)가 리소스·숨김/복구·도착 임팩트를 공유하도록 관리하는 범용 캡처 리그.
/// </summary>
public class ObjectCaptureRig : MonoBehaviour
{
    [Header("공유 대상 오브젝트 및 카메라")]
    [Tooltip("캡처 후 숨길 대상 오브젝트들 (3D 오브젝트 또는 Canvas 아래 UI Image 모두 지원)")]
    [FormerlySerializedAs("cards")]
    [SerializeField] private GameObject[] targets;
    [Tooltip("비워두면 대상 레이어를 비추는 카메라를 자동으로 탐색합니다. (ScreenSpaceOverlay UI는 카메라 없이도 자동 캡처)")]
    [SerializeField] private Camera sourceCamera;

    [Header("공유 캡처 및 오버레이 설정")]
    [Tooltip("오브젝트 1개씩 단독 캡처할 때 임시로 사용할 빈 레이어 번호 (기본 31)")]
    [Range(0, 31)]
    [SerializeField] private int captureLayer = 31;
    [Tooltip("캡처 해상도 배율 (1 = 화면 원본 해상도)")]
    [Range(0.25f, 1f)]
    [SerializeField] private float captureResolutionScale = 1f;
    [Tooltip("오버레이 Canvas의 Sorting Order")]
    [SerializeField] private int overlaySortOrder = 500;
    [Tooltip("불투명 3D 쉐이더가 RenderTexture 알파를 0으로 출력할 때 RGB로 알파 자동 복구")]
    [Range(0f, 1f)]
    [SerializeField] private float recoverAlphaFromColor = 1f;

    [Header("공유 도착 임팩트 (Complete_Bomb = true 시)")]
    [SerializeField] private float bombDuration = 0.32f;
    [SerializeField] private float bombShakeAmplitude = 0.25f;
    [SerializeField] private float bombShakeFrequency = 18f;
    [SerializeField] private float bombShakeDamping = 6f;
    [SerializeField] private float bombScalePunch = 0.18f;
    [SerializeField] private float bombDepthKick = 0.2f;

    private Camera captureCamera;
    private Canvas overlayCanvas;
    private RenderTexture[] captureRTs;
    private RawImage[] overlayImages;

    private List<(Renderer renderer, bool wasEnabled)>[] hiddenRenderersPerTarget;
    private List<(Graphic graphic, bool wasEnabled)>[] hiddenGraphicsPerTarget;
    private bool[] targetHiddenFlags;

    private ObjectShaderEffectBase activeOwner;
    private readonly Dictionary<Transform, (Coroutine coroutine, Vector3 orgPos, Vector3 orgScale)> activeBombImpacts
        = new Dictionary<Transform, (Coroutine, Vector3, Vector3)>();

    public GameObject[] Targets => targets;
    public int TargetCount => targets != null ? targets.Length : 0;
    public float RecoverAlphaFromColor => recoverAlphaFromColor;
    public bool HasActiveBombImpacts => activeBombImpacts.Count > 0;

    public void SetTargets(GameObject[] newTargets)
    {
        RestoreAll();
        targets = newTargets;
    }

    public void SetSourceCamera(Camera cam)
    {
        sourceCamera = cam;
    }

    /// <summary>
    /// 대상 오브젝트(3D 또는 UI RectTransform)의 현재 화면 Viewport UV(0~1)를 반환한다.
    /// </summary>
    public Vector2 GetTargetViewportUV(Camera cam, int index)
    {
        if (targets == null || index < 0 || index >= targets.Length || targets[index] == null)
            return new Vector2(0.5f, 0.5f);

        GameObject go = targets[index];
        Canvas rootCanvas = GetRootCanvas(go);
        if (rootCanvas != null && rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, go.transform.position);
            return new Vector2(sp.x / Mathf.Max(1f, Screen.width), sp.y / Mathf.Max(1f, Screen.height));
        }

        Camera activeCam = (rootCanvas != null && rootCanvas.renderMode == RenderMode.ScreenSpaceCamera && rootCanvas.worldCamera != null)
            ? rootCanvas.worldCamera
            : cam;

        if (activeCam != null)
        {
            Vector3 vp = activeCam.WorldToViewportPoint(go.transform.position);
            if (vp.z >= 0f)
                return new Vector2(vp.x, vp.y);
        }

        return new Vector2(0.5f, 0.5f);
    }

    /// <summary>
    /// 대상들의 평균 화면 Viewport UV(0~1)를 반환한다. (3D/UI 모두 지원)
    /// </summary>
    public Vector2 GetTargetsCenterViewportUV(Camera cam)
    {
        if (targets == null || targets.Length == 0)
            return new Vector2(0.5f, 0.5f);

        Vector2 sum = Vector2.zero;
        int valid = 0;
        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] == null) continue;
            sum += GetTargetViewportUV(cam, i);
            valid++;
        }
        return valid > 0 ? sum / valid : new Vector2(0.5f, 0.5f);
    }

    public Vector3 GetTargetsWorldCenter()
    {
        if (targets == null || targets.Length == 0)
            return Vector3.zero;

        Vector3 sum = Vector3.zero;
        int valid = 0;
        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] == null) continue;
            sum += targets[i].transform.position;
            valid++;
        }
        return valid > 0 ? sum / valid : Vector3.zero;
    }

    public bool TryAcquire(ObjectShaderEffectBase owner, out Camera cam)
    {
        cam = null;
        if (targets == null || targets.Length == 0)
        {
            Debug.LogWarning("[ObjectCaptureRig] targets 배열이 비어 있습니다.", this);
            return false;
        }

        if (activeOwner != null && activeOwner != owner)
            activeOwner.CancelInternal();
        activeOwner = owner;

        cam = ResolveSourceCamera();
        EnsureCaptureResources(cam, targets.Length);
        return true;
    }

    public void ReleaseOwner(ObjectShaderEffectBase owner)
    {
        if (activeOwner == owner)
            activeOwner = null;
    }

    public void SetOverlayCanvasActive(bool active)
    {
        if (overlayCanvas != null)
            overlayCanvas.gameObject.SetActive(active);
    }

    public void ShowOverlay(int index, Material mat)
    {
        if (overlayImages == null || index < 0 || index >= overlayImages.Length) return;
        RawImage raw = overlayImages[index];
        if (raw == null) return;

        raw.texture = captureRTs[index];
        raw.material = mat;
        raw.color = Color.white;
        raw.gameObject.SetActive(true);
    }

    public void HideOverlay(int index)
    {
        if (overlayImages == null || index < 0 || index >= overlayImages.Length) return;
        if (overlayImages[index] != null)
            overlayImages[index].gameObject.SetActive(false);
    }

    public void HideAllOverlays()
    {
        if (overlayImages == null) return;
        for (int i = 0; i < overlayImages.Length; i++)
        {
            if (overlayImages[i] != null)
                overlayImages[i].gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// 대상 1개만 투명 배경 RenderTexture에 단독 캡처한다.
    /// 3D 오브젝트, WorldSpace Canvas, ScreenSpaceCamera Canvas, ScreenSpaceOverlay Canvas 모두 자동 대응.
    /// </summary>
    public void CaptureSingleTarget(Camera cam, int index)
    {
        if (targets == null || index < 0 || index >= targets.Length) return;
        GameObject target = targets[index];
        if (target == null) return;

        Canvas rootCanvas = GetRootCanvas(target);
        bool isScreenSpaceUI = rootCanvas != null &&
            (rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ||
             rootCanvas.renderMode == RenderMode.ScreenSpaceCamera);

        // ScreenSpace Overlay/Camera UI인 경우, 동기 1회 Render 동안만 임시로 ScreenSpaceCamera + captureCamera로 전환
        RenderMode origRenderMode = default;
        Camera origWorldCam = null;
        float origPlaneDist = 100f;

        if (isScreenSpaceUI)
        {
            origRenderMode = rootCanvas.renderMode;
            origWorldCam = rootCanvas.worldCamera;
            origPlaneDist = rootCanvas.planeDistance;

            if (origRenderMode == RenderMode.ScreenSpaceCamera && origWorldCam != null)
            {
                captureCamera.CopyFrom(origWorldCam);
            }
            else
            {
                captureCamera.transform.position = Vector3.zero;
                captureCamera.transform.rotation = Quaternion.identity;
                captureCamera.orthographic = true;
                captureCamera.orthographicSize = 5f;
                captureCamera.nearClipPlane = 0.1f;
                captureCamera.farClipPlane = 100f;
            }
        }
        else if (cam != null)
        {
            captureCamera.CopyFrom(cam);
        }

        captureCamera.enabled = false;
        captureCamera.rect = new Rect(0f, 0f, 1f, 1f);
        captureCamera.clearFlags = CameraClearFlags.SolidColor;
        captureCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        captureCamera.cullingMask = 1 << captureLayer;
        captureCamera.targetTexture = captureRTs[index];
        captureCamera.allowHDR = false;
        captureCamera.allowMSAA = false;

        var originalLayers = new List<(GameObject go, int layer)>(32);
        var disabledOtherGraphics = new List<Graphic>(32);
        int origCanvasLayer = 0;

        try
        {
            if (rootCanvas != null)
            {
                // 중요: Unity uGUI Canvas는 자식 Image의 레이어가 아니라 Canvas 자체의 레이어로 컬링된다!
                origCanvasLayer = rootCanvas.gameObject.layer;
                rootCanvas.gameObject.layer = captureLayer;

                // 같은 Canvas 안의 다른 UI(다른 카드/버튼 등)는 이 1회 Render 동안만 숨겨 대상 1개만 단독 캡처
                Graphic[] allCanvasGraphics = rootCanvas.GetComponentsInChildren<Graphic>(false);
                for (int g = 0; g < allCanvasGraphics.Length; g++)
                {
                    Graphic gr = allCanvasGraphics[g];
                    if (gr == null || !gr.enabled) continue;
                    if (gr.transform.IsChildOf(target.transform)) continue;
                    gr.enabled = false;
                    disabledOtherGraphics.Add(gr);
                }

                if (isScreenSpaceUI)
                {
                    rootCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                    rootCanvas.worldCamera = captureCamera;
                    if (origRenderMode == RenderMode.ScreenSpaceOverlay)
                        rootCanvas.planeDistance = 10f;
                }

                Canvas.ForceUpdateCanvases();
            }

            Transform[] children = target.GetComponentsInChildren<Transform>(true);
            for (int c = 0; c < children.Length; c++)
            {
                GameObject go = children[c].gameObject;
                originalLayers.Add((go, go.layer));
                go.layer = captureLayer;
            }

            captureCamera.Render();
        }
        finally
        {
            for (int i = 0; i < disabledOtherGraphics.Count; i++)
            {
                if (disabledOtherGraphics[i] != null)
                    disabledOtherGraphics[i].enabled = true;
            }

            for (int i = 0; i < originalLayers.Count; i++)
            {
                if (originalLayers[i].go != null)
                    originalLayers[i].go.layer = originalLayers[i].layer;
            }

            if (rootCanvas != null)
            {
                rootCanvas.gameObject.layer = origCanvasLayer;
                if (isScreenSpaceUI)
                {
                    rootCanvas.renderMode = origRenderMode;
                    rootCanvas.worldCamera = origWorldCam;
                    rootCanvas.planeDistance = origPlaneDist;
                }
                Canvas.ForceUpdateCanvases();
            }

            captureCamera.targetTexture = null;
        }
    }

    public void HideSingleTargetVisuals(int index)
    {
        if (targetHiddenFlags == null || index < 0 || index >= targetHiddenFlags.Length) return;
        if (targetHiddenFlags[index]) return;

        GameObject target = targets[index];
        if (target == null) return;

        var rendList = hiddenRenderersPerTarget[index];
        rendList.Clear();
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        for (int r = 0; r < renderers.Length; r++)
        {
            rendList.Add((renderers[r], renderers[r].enabled));
            renderers[r].enabled = false;
        }

        var graphicList = hiddenGraphicsPerTarget[index];
        graphicList.Clear();
        Graphic[] graphics = target.GetComponentsInChildren<Graphic>(true);
        for (int g = 0; g < graphics.Length; g++)
        {
            graphicList.Add((graphics[g], graphics[g].enabled));
            graphics[g].enabled = false;
        }

        targetHiddenFlags[index] = true;
    }

    public void HideAllTargetsVisuals()
    {
        if (targets == null) return;
        for (int i = 0; i < targets.Length; i++)
            HideSingleTargetVisuals(i);
    }

    public void RestoreSingleTargetVisuals(int index)
    {
        if (targetHiddenFlags == null || index < 0 || index >= targetHiddenFlags.Length) return;
        if (!targetHiddenFlags[index]) return;

        if (hiddenRenderersPerTarget != null && hiddenRenderersPerTarget[index] != null)
        {
            var list = hiddenRenderersPerTarget[index];
            for (int r = 0; r < list.Count; r++)
            {
                if (list[r].renderer != null)
                    list[r].renderer.enabled = list[r].wasEnabled;
            }
            list.Clear();
        }

        if (hiddenGraphicsPerTarget != null && hiddenGraphicsPerTarget[index] != null)
        {
            var list = hiddenGraphicsPerTarget[index];
            for (int g = 0; g < list.Count; g++)
            {
                if (list[g].graphic != null)
                    list[g].graphic.enabled = list[g].wasEnabled;
            }
            list.Clear();
        }

        targetHiddenFlags[index] = false;
    }

    public void RestoreAllTargetsVisuals()
    {
        if (targetHiddenFlags == null) return;
        for (int i = 0; i < targetHiddenFlags.Length; i++)
            RestoreSingleTargetVisuals(i);
    }

    public void PlayBombSoundOnly(SndClass sndBomb)
    {
        if (sndBomb != null && sndBomb.Clip != null && SoundManager.Instance != null)
            SoundManager.Instance.Play_Effect(sndBomb);
    }

    public void TriggerCompleteBomb(int index, SndClass sndBomb, Camera cam)
    {
        PlayBombSoundOnly(sndBomb);

        if (targets == null || index < 0 || index >= targets.Length || targets[index] == null)
            return;

        Transform target = targets[index].transform;
        if (activeBombImpacts.TryGetValue(target, out var existing))
        {
            if (existing.coroutine != null) StopCoroutine(existing.coroutine);
            target.position = existing.orgPos;
            target.localScale = existing.orgScale;
            activeBombImpacts.Remove(target);
        }

        bool isOverlayUI = GetRootCanvas(targets[index])?.renderMode == RenderMode.ScreenSpaceOverlay;
        Vector3 orgPos = target.position;
        Vector3 orgScale = target.localScale;
        Coroutine co = StartCoroutine(BombImpactRoutine(target, orgPos, orgScale, cam, isOverlayUI));
        activeBombImpacts[target] = (co, orgPos, orgScale);
    }

    public void StopAllBombImpacts()
    {
        if (activeBombImpacts.Count == 0) return;

        foreach (var kv in activeBombImpacts)
        {
            if (kv.Value.coroutine != null) StopCoroutine(kv.Value.coroutine);
            if (kv.Key != null)
            {
                kv.Key.position = kv.Value.orgPos;
                kv.Key.localScale = kv.Value.orgScale;
            }
        }
        activeBombImpacts.Clear();
    }

    [ContextMenu("Restore Targets")]
    public void RestoreAll()
    {
        if (activeOwner != null)
        {
            var owner = activeOwner;
            activeOwner = null;
            owner.CancelInternal();
        }

        StopAllBombImpacts();
        HideAllOverlays();
        SetOverlayCanvasActive(false);
        RestoreAllTargetsVisuals();
    }

    private static Canvas GetRootCanvas(GameObject go)
    {
        if (go == null) return null;
        Canvas c = go.GetComponentInParent<Canvas>();
        return c != null ? c.rootCanvas : null;
    }

    private Camera ResolveSourceCamera()
    {
        if (sourceCamera != null) return sourceCamera;

        int layerMask = 0;
        if (targets != null)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] == null) continue;
                Renderer r = targets[i].GetComponentInChildren<Renderer>(true);
                int layer = r != null ? r.gameObject.layer : targets[i].layer;
                layerMask |= (1 << layer);
                break;
            }
        }

        Camera mainCam = Camera.main;
        if (mainCam != null && mainCam.isActiveAndEnabled &&
            (layerMask == 0 || (mainCam.cullingMask & layerMask) != 0))
            return mainCam;

        Camera bestCam = null;
        float bestDepth = float.NegativeInfinity;
        Camera[] allCams = Camera.allCameras;
        for (int i = 0; i < allCams.Length; i++)
        {
            Camera c = allCams[i];
            if (c == null || c == captureCamera || !c.isActiveAndEnabled || c.targetTexture != null) continue;
            if (layerMask != 0 && (c.cullingMask & layerMask) == 0) continue;
            if (c.depth >= bestDepth)
            {
                bestDepth = c.depth;
                bestCam = c;
            }
        }

        return bestCam != null ? bestCam : mainCam;
    }

    private void EnsureCaptureResources(Camera cam, int count)
    {
        int baseW = cam != null ? cam.pixelWidth : Screen.width;
        int baseH = cam != null ? cam.pixelHeight : Screen.height;
        int width = Mathf.Max(1, Mathf.RoundToInt(baseW * captureResolutionScale));
        int height = Mathf.Max(1, Mathf.RoundToInt(baseH * captureResolutionScale));

        if (captureCamera == null)
        {
            GameObject camObj = new GameObject("ObjectCaptureRig_CaptureCamera");
            camObj.hideFlags = HideFlags.HideAndDontSave;
            captureCamera = camObj.AddComponent<Camera>();
            captureCamera.enabled = false;
        }

        if (overlayCanvas == null)
        {
            GameObject canvasObj = new GameObject("ObjectCaptureRig_OverlayCanvas");
            overlayCanvas = canvasObj.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = overlaySortOrder;
            canvasObj.SetActive(false);
        }
        else
        {
            overlayCanvas.sortingOrder = overlaySortOrder;
        }

        bool needRebuild =
            captureRTs == null || captureRTs.Length != count ||
            overlayImages == null || overlayImages.Length != count;

        if (needRebuild)
        {
            ReleaseSlots();
            captureRTs = new RenderTexture[count];
            overlayImages = new RawImage[count];
            hiddenRenderersPerTarget = new List<(Renderer, bool)>[count];
            hiddenGraphicsPerTarget = new List<(Graphic, bool)>[count];
            targetHiddenFlags = new bool[count];

            for (int i = 0; i < count; i++)
            {
                GameObject imgObj = new GameObject($"ObjectCaptureRig_RawImage_{i}");
                imgObj.transform.SetParent(overlayCanvas.transform, false);

                RawImage raw = imgObj.AddComponent<RawImage>();
                raw.raycastTarget = false;
                raw.color = Color.white;
                raw.rectTransform.SetStretchFull();

                imgObj.SetActive(false);
                overlayImages[i] = raw;
                hiddenRenderersPerTarget[i] = new List<(Renderer, bool)>(16);
                hiddenGraphicsPerTarget[i] = new List<(Graphic, bool)>(8);
            }
        }

        for (int i = 0; i < count; i++)
        {
            if (captureRTs[i] == null || captureRTs[i].width != width || captureRTs[i].height != height)
            {
                if (captureRTs[i] != null)
                {
                    captureRTs[i].Release();
                    Destroy(captureRTs[i]);
                }

                captureRTs[i] = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
                {
                    name = $"ObjectCaptureRig_RT_{i}",
                    antiAliasing = 1,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                captureRTs[i].Create();
            }

            overlayImages[i].texture = captureRTs[i];
            overlayImages[i].gameObject.SetActive(false);
        }
    }

    private System.Collections.IEnumerator BombImpactRoutine(Transform target, Vector3 orgPos, Vector3 orgScale, Camera cam, bool isOverlayUI)
    {
        float safeDuration = Mathf.Max(0.02f, bombDuration);
        Vector3 upDir = (!isOverlayUI && cam != null) ? cam.transform.up : Vector3.up;
        Vector3 forwardDir = (!isOverlayUI && cam != null) ? cam.transform.forward : Vector3.zero;

        float elapsed = 0f;
        while (elapsed < safeDuration && target != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);

            float punchEnv = Mathf.Sin(Mathf.Min(1f, t * 4.5f) * Mathf.PI) * (1f - t);
            float scaleMul = 1f + bombScalePunch * punchEnv;
            float depthOffset = bombDepthKick * punchEnv;

            float damp = Mathf.Exp(-t * bombShakeDamping) * (1f - t);
            float verticalShake = Mathf.Sin(elapsed * bombShakeFrequency * Mathf.PI * 2f) * bombShakeAmplitude * damp;

            target.position = orgPos + upDir * verticalShake + forwardDir * depthOffset;
            target.localScale = orgScale * scaleMul;

            yield return null;
        }

        if (target != null)
        {
            target.position = orgPos;
            target.localScale = orgScale;
            activeBombImpacts.Remove(target);
        }
    }

    private void ReleaseSlots()
    {
        if (captureRTs != null)
        {
            for (int i = 0; i < captureRTs.Length; i++)
            {
                if (captureRTs[i] != null)
                {
                    captureRTs[i].Release();
                    Destroy(captureRTs[i]);
                }
            }
            captureRTs = null;
        }

        if (overlayImages != null)
        {
            for (int i = 0; i < overlayImages.Length; i++)
            {
                if (overlayImages[i] != null)
                    Destroy(overlayImages[i].gameObject);
            }
            overlayImages = null;
        }
    }

    private void OnDestroy()
    {
        RestoreAll();
        ReleaseSlots();
        if (captureCamera != null) Destroy(captureCamera.gameObject);
        if (overlayCanvas != null) Destroy(overlayCanvas.gameObject);
    }
}
