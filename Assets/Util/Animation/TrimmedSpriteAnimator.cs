using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[System.Serializable]
public class TrimmedSpriteEvent
{
    [Tooltip("이벤트를 발생시킬 프레임 번호 (0부터 시작)")]
    public int frameIndex;

    [Tooltip("발생시킬 Unity 이벤트")]
    public UnityEvent onTriggerEvent;
}

[System.Serializable]
public class TrimmedSpriteState : InspectorBase
{
    [ReadOnly]
    [Tooltip("상태 식별용 이름 (TrimmedSpriteGroup 에셋의 _Name과 자동 동기화됩니다)")]
    public string stateName;

    [Required("TrimmedSpriteGroup 에셋을 지정해야 합니다.")]
    public TrimmedSpriteGroup spriteGroup;

    public SpriteGroupPlayMode playMode = SpriteGroupPlayMode.Once;
    public SpriteGroupEndAction endAction = SpriteGroupEndAction.None;
    public bool bStartRandomFrame = false;

    [HideInInspector] public bool isTransitionAction;

    [ShowIf("isTransitionAction")]
    [ValueDropdown("GetAnimationNames")]
    [Tooltip("전환할 다음 애니메이션 상태의 이름")]
    public string nextStateName;

    [ShowIf("isTransitionAction")]
    [Tooltip("전환되기 전에 대기할 지연 시간 (초)")]
    public float delayBeforeTransition = 0f;

    [Tooltip("특정 프레임에서 실행할 이벤트 목록")]
    public List<TrimmedSpriteEvent> frameEvents = new List<TrimmedSpriteEvent>();
}

[RequireComponent(typeof(Image))]
public class TrimmedSpriteAnimator : MonoBehaviour, IMeshModifier
{
    [Header("Renderer")]
    public Image uiImage;

    [Header("Animations")]
    public List<TrimmedSpriteState> animations = new List<TrimmedSpriteState>();

    [ValueDropdown("GetAnimationNames")]
    public string defaultAnimation;
    public bool playOnAwake = true;
    public bool playOnColorWhite = false;
    public bool bUnscaled = false;

    [Header("Runtime State (Debug)")]
    [ReadOnly] public string currentStateName;
    [ReadOnly] public int currentFrame;
    [ReadOnly] public bool isPlaying;
    [HideInInspector] public bool flipX = false;
    [HideInInspector] public bool flipY = false;

    private TrimmedSpriteState currentState;
    private SpriteGroupPlayMode activePlayMode = SpriteGroupPlayMode.Once;
    private TrimmedSpriteFrame currentFrameData;
    private float frameTimer;
    private bool isPingPongForward = true;
    private Coroutine transitionCoroutine;
    private Coroutine fadeOutCoroutine;
    private readonly HashSet<TrimmedSpriteEvent> triggeredEvents = new HashSet<TrimmedSpriteEvent>();
    private readonly List<UIVertex> meshVerts = new List<UIVertex>();

    public UnityAction Act_AniEnd;

    public float FadeOutTime = 0.6f;
    private Color oldColor = Color.white;
    private bool isFadeOut = false;

    private void Awake()
    {
        if (uiImage == null) uiImage = GetComponent<Image>();
    }

    private void OnEnable()
    {
        if (uiImage == null) uiImage = GetComponent<Image>();

        if (playOnAwake)
        {
            Play(defaultAnimation);
        }

        if (playOnColorWhite && uiImage != null)
        {
            uiImage.color = Color.white;
        }

        if (uiImage != null)
        {
            uiImage.SetVerticesDirty();
        }
    }

    private void OnDisable()
    {
        if (uiImage != null)
        {
            uiImage.SetVerticesDirty();
        }
    }

    private void Update()
    {
        if (!isPlaying || currentState == null || currentState.spriteGroup == null) return;

        TrimmedSpriteFrame[] frames = currentState.spriteGroup.frames;
        if (frames == null || frames.Length == 0) return;

        float dt = bUnscaled ? Time.unscaledDeltaTime : Time.deltaTime;
        frameTimer += dt;

        float fps = currentState.spriteGroup._fps > 0f ? currentState.spriteGroup._fps : 30f;
        float frameDuration = 1f / fps;

        if (frameTimer >= frameDuration)
        {
            int framesToAdvance = Mathf.FloorToInt(frameTimer / frameDuration);
            frameTimer %= frameDuration;

            AdvanceFrames(framesToAdvance, frames.Length);
        }
    }

    public void Play(int idx)
    {
        if (animations == null || idx < 0 || animations.Count <= idx) return;
        Play(animations[idx]);
    }

    public void Play(int idx, SpriteGroupPlayMode overridePlayMode)
    {
        if (animations == null || idx < 0 || animations.Count <= idx) return;
        PlayInternal(animations[idx], overridePlayMode);
    }

    /// <summary>
    /// 지정된 이름의 애니메이션 상태를 재생합니다.
    /// </summary>
    public void Play(string animName = "")
    {
        TrimmedSpriteState targetState = ResolveState(animName);
        if (targetState == null) return;
        Play(targetState);
    }

    /// <summary>
    /// 지정된 이름의 애니메이션 상태를 지정된 재생 모드(Once, Loop, Backward, PingPong)로 재생합니다.
    /// </summary>
    public void Play(string animName, SpriteGroupPlayMode overridePlayMode)
    {
        TrimmedSpriteState targetState = ResolveState(animName);
        if (targetState == null) return;
        PlayInternal(targetState, overridePlayMode);
    }

    /// <summary>
    /// 지정된 애니메이션 상태를 직접 재생합니다.
    /// </summary>
    public void Play(TrimmedSpriteState targetState)
    {
        if (targetState == null) return;
        PlayInternal(targetState, targetState.playMode);
    }

    private TrimmedSpriteState ResolveState(string animName)
    {
        if (animations == null || animations.Count == 0) return null;

        if (string.IsNullOrEmpty(animName))
        {
            return animations[0];
        }

        TrimmedSpriteState targetState = FindState(animName);
        if (targetState == null)
        {
            Debug.LogWarning($"[TrimmedSpriteAnimator] '{animName}' 상태를 찾을 수 없습니다.");
        }
        return targetState;
    }

    private void PlayInternal(TrimmedSpriteState targetState, SpriteGroupPlayMode playMode)
    {
        if (targetState == null || targetState.spriteGroup == null) return;

        ResetColor();

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }
        if (fadeOutCoroutine != null)
        {
            StopCoroutine(fadeOutCoroutine);
            fadeOutCoroutine = null;
        }

        currentState = targetState;
        activePlayMode = playMode;
        currentStateName = string.IsNullOrEmpty(currentState.stateName) ? currentState.spriteGroup._Name : currentState.stateName;

        SPRITE_DIR dir = currentState.spriteGroup._dir;
        flipX = (dir == SPRITE_DIR.FLIP_X || dir == SPRITE_DIR.FLIP_XY);
        flipY = (dir == SPRITE_DIR.FLIP_Y || dir == SPRITE_DIR.FLIP_XY);

        frameTimer = 0f;
        isPlaying = true;
        triggeredEvents.Clear();

        int frameCount = currentState.spriteGroup.FrameCount;

        if (activePlayMode == SpriteGroupPlayMode.Backward)
        {
            currentFrame = Mathf.Max(0, frameCount - 1);
        }
        else
        {
            currentFrame = 0;
            if (currentState.bStartRandomFrame && frameCount > 0)
            {
                currentFrame = Random.Range(0, frameCount);
            }
        }

        isPingPongForward = true;

        ApplyFrame();

        if (currentState.spriteGroup._snd != null)
        {
            bool isLoopSound = (activePlayMode == SpriteGroupPlayMode.Loop);
            SoundEventBus.PlayEffect(currentState.spriteGroup._snd, isLoopSound);
        }
    }

    public bool IsCurrentState(TrimmedSpriteState state)
    {
        return state != null && currentState == state;
    }

    public void Stop()
    {
        isPlaying = false;
        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }
        else
        {
            Act_AniEnd?.Invoke();
        }
    }

    public void Pause()
    {
        isPlaying = false;
    }

    public void Resume()
    {
        if (currentState != null)
        {
            isPlaying = true;
        }
    }

    /// <summary>
    /// 현재 애니메이션의 길이(초)를 반환합니다.
    /// </summary>
    public float GetLength()
    {
        TrimmedSpriteState state = currentState;
        if (state == null && animations != null && animations.Count > 0)
        {
            state = string.IsNullOrEmpty(defaultAnimation) ? animations[0] : FindState(defaultAnimation);
        }

        if (state == null || state.spriteGroup == null) return 0f;

        int count = state.spriteGroup.FrameCount;
        if (count == 0) return 0f;

        float fps = state.spriteGroup._fps > 0f ? state.spriteGroup._fps : 30f;
        return count / fps;
    }

    /// <summary>
    /// SpriteGroupAnimator 호환용 별칭입니다.
    /// </summary>
    public float GetLengh() => GetLength();

    /// <summary>
    /// 트림 전 원본 이미지 크기(sourceSize)로 Image의 RectTransform 크기를 정확히 맞춥니다.
    /// 첫 프레임 스프라이트와 트림 영역도 함께 적용해 Image.SetNativeSize()와 동일한 화면 크기를 보장합니다.
    /// </summary>
    public void SetNativeSourceSize()
    {
        if (uiImage == null) uiImage = GetComponent<Image>();
        if (uiImage == null) return;

        if (uiImage.gameObject != gameObject)
        {
            Debug.LogWarning("[TrimmedSpriteAnimator] IMeshModifier 보정이 동작하려면 TrimmedSpriteAnimator가 uiImage와 같은 GameObject에 있어야 합니다.", this);
        }

        TrimmedSpriteGroup group = currentState != null ? currentState.spriteGroup : null;
        if (group == null && animations != null && animations.Count > 0)
        {
            var state = string.IsNullOrEmpty(defaultAnimation) ? animations[0] : FindState(defaultAnimation);
            if (state != null) group = state.spriteGroup;
        }

        if (group == null) return;

        // 첫 번째 프레임이 아직 적용되지 않았거나 다른 스프라이트가 들어있으면 첫 프레임을 적용
        Vector2Int targetSourceSize = group.sourceSize;
        if (group.frames != null && group.frames.Length > 0 && group.frames[0] != null)
        {
            TrimmedSpriteFrame firstFrame = group.frames[0];
            if (firstFrame.sourceSize.x > 0 && firstFrame.sourceSize.y > 0)
            {
                targetSourceSize = firstFrame.sourceSize;
            }

            bool isCurrentSpriteInGroup = false;
            if (uiImage.sprite != null)
            {
                for (int i = 0; i < group.frames.Length; i++)
                {
                    if (group.frames[i] != null && group.frames[i].sprite == uiImage.sprite)
                    {
                        currentFrameData = group.frames[i];
                        isCurrentSpriteInGroup = true;
                        break;
                    }
                }
            }

            if (!isCurrentSpriteInGroup && firstFrame.sprite != null)
            {
                SetPreviewFrame(group, 0);
            }
        }

        if (targetSourceSize.x > 0 && targetSourceSize.y > 0)
        {
            // Unity Image.SetNativeSize()와 동일하게 pixelsPerUnit과 앵커를 반영
            float ppu = uiImage.pixelsPerUnit;
            if (ppu <= 0f) ppu = 1f;

            RectTransform rt = uiImage.rectTransform;
            rt.anchorMax = rt.anchorMin;
            rt.sizeDelta = new Vector2(targetSourceSize.x / ppu, targetSourceSize.y / ppu);
            uiImage.SetAllDirty();
        }
    }

    /// <summary>
    /// 에디터 프리뷰 등에서 특정 프레임을 즉시 적용합니다.
    /// </summary>
    public void SetPreviewFrame(TrimmedSpriteGroup group, int frameIndex)
    {
        if (uiImage == null) uiImage = GetComponent<Image>();
        if (uiImage == null || group == null || group.frames == null || frameIndex < 0 || frameIndex >= group.frames.Length)
            return;

        SPRITE_DIR dir = group._dir;
        flipX = (dir == SPRITE_DIR.FLIP_X || dir == SPRITE_DIR.FLIP_XY);
        flipY = (dir == SPRITE_DIR.FLIP_Y || dir == SPRITE_DIR.FLIP_XY);

        currentFrameData = group.frames[frameIndex];
        uiImage.sprite = currentFrameData.sprite;
        uiImage.SetVerticesDirty();
    }

    private TrimmedSpriteState FindState(string name)
    {
        foreach (var state in animations)
        {
            if (state == null || state.spriteGroup == null) continue;

            string keyName = string.IsNullOrEmpty(state.stateName) ? state.spriteGroup._Name : state.stateName;
            if (keyName.Equals(name, System.StringComparison.OrdinalIgnoreCase))
            {
                return state;
            }
        }
        return null;
    }

    private void AdvanceFrames(int count, int totalFrames)
    {
        for (int i = 0; i < count; i++)
        {
            switch (activePlayMode)
            {
                case SpriteGroupPlayMode.Once:
                    if (currentFrame < totalFrames - 1)
                    {
                        currentFrame++;
                        CheckFrameEvents();
                    }
                    else
                    {
                        ApplyFrame();
                        OnAnimationEnd();
                        return;
                    }
                    break;

                case SpriteGroupPlayMode.Backward:
                    if (currentFrame > 0)
                    {
                        currentFrame--;
                        CheckFrameEvents();
                    }
                    else
                    {
                        ApplyFrame();
                        OnAnimationEnd();
                        return;
                    }
                    break;

                case SpriteGroupPlayMode.Loop:
                    currentFrame = (currentFrame + 1) % totalFrames;
                    CheckFrameEvents();
                    break;

                case SpriteGroupPlayMode.PingPong:
                    if (isPingPongForward)
                    {
                        if (currentFrame < totalFrames - 1)
                        {
                            currentFrame++;
                        }
                        else
                        {
                            isPingPongForward = false;
                            currentFrame = Mathf.Max(0, totalFrames - 2);
                        }
                    }
                    else
                    {
                        if (currentFrame > 0)
                        {
                            currentFrame--;
                        }
                        else
                        {
                            isPingPongForward = true;
                            currentFrame = Mathf.Min(totalFrames - 1, 1);
                        }
                    }
                    CheckFrameEvents();
                    break;
            }
        }

        ApplyFrame();
    }

    private void ApplyFrame()
    {
        if (currentState == null || currentState.spriteGroup == null) return;
        TrimmedSpriteFrame[] frames = currentState.spriteGroup.frames;
        if (frames == null || currentFrame < 0 || currentFrame >= frames.Length) return;

        currentFrameData = frames[currentFrame];

        if (uiImage != null)
        {
            uiImage.sprite = currentFrameData.sprite;
            uiImage.SetVerticesDirty();
        }

        CheckFrameEvents();
    }

    private void CheckFrameEvents()
    {
        if (currentState == null || currentState.frameEvents == null) return;

        foreach (var evt in currentState.frameEvents)
        {
            if (evt == null) continue;

            if (currentFrame == evt.frameIndex)
            {
                if (!triggeredEvents.Contains(evt))
                {
                    triggeredEvents.Add(evt);
                    evt.onTriggerEvent?.Invoke();
                }
            }
            else
            {
                triggeredEvents.Remove(evt);
            }
        }
    }

    private void OnAnimationEnd()
    {
        isPlaying = false;

        switch (currentState.endAction)
        {
            case SpriteGroupEndAction.None:
                Act_AniEnd?.Invoke();
                break;

            case SpriteGroupEndAction.Transition:
                if (!string.IsNullOrEmpty(currentState.nextStateName))
                {
                    if (currentState.delayBeforeTransition > 0f)
                    {
                        transitionCoroutine = StartCoroutine(DelayedTransition(currentState.nextStateName, currentState.delayBeforeTransition));
                    }
                    else
                    {
                        Play(currentState.nextStateName);
                    }
                }
                break;

            case SpriteGroupEndAction.TransitionFadeOut:
                if (!string.IsNullOrEmpty(currentState.nextStateName))
                {
                    if (currentState.delayBeforeTransition > 0f)
                    {
                        transitionCoroutine = StartCoroutine(DelayedTransition(currentState.nextStateName, currentState.delayBeforeTransition));
                    }
                    else
                    {
                        Play(currentState.nextStateName);
                        fadeOutCoroutine = StartCoroutine(FadeOutProc());
                    }
                }
                else
                {
                    fadeOutCoroutine = StartCoroutine(FadeOutProc(true));
                }
                break;

            case SpriteGroupEndAction.HideFadeOut:
                fadeOutCoroutine = StartCoroutine(FadeOutProc(true));
                break;

            case SpriteGroupEndAction.HideObject:
                gameObject.SetActive(false);
                break;

            case SpriteGroupEndAction.DestroyObject:
                Destroy(gameObject);
                break;
        }
    }

    private IEnumerator DelayedTransition(string nextState, float delay)
    {
        if (bUnscaled)
            yield return new WaitForSecondsRealtime(delay);
        else
            yield return new WaitForSeconds(delay);

        transitionCoroutine = null;
        Play(nextState);
    }

    private void ResetColor()
    {
        if (isFadeOut)
        {
            if (uiImage != null)
                uiImage.color = oldColor;
            isFadeOut = false;
        }
    }

    private IEnumerator FadeOutProc(bool hide = false)
    {
        isFadeOut = true;
        if (uiImage != null)
            oldColor = uiImage.color;

        float time = 0f;
        while (time < FadeOutTime)
        {
            time += bUnscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(FadeOutTime > 0f ? time / FadeOutTime : 1f);
            if (uiImage != null)
            {
                uiImage.color = new Color(oldColor.r, oldColor.g, oldColor.b, oldColor.a * (1f - t));
            }
            yield return null;
        }

        fadeOutCoroutine = null;
        if (hide)
        {
            gameObject.SetActive(false);
        }
    }

    private TrimmedSpriteFrame ResolveFrameDataForMesh()
    {
        if (uiImage == null || uiImage.sprite == null) return null;

        if (currentFrameData != null && currentFrameData.sprite == uiImage.sprite)
            return currentFrameData;

        // 에디트 모드나 도메인 리로드 직후에는 현재 Image.sprite와 일치하는 프레임 데이터를 탐색
        if (animations != null)
        {
            for (int i = 0; i < animations.Count; i++)
            {
                var anim = animations[i];
                if (anim == null || anim.spriteGroup == null || anim.spriteGroup.frames == null) continue;
                var frames = anim.spriteGroup.frames;
                for (int j = 0; j < frames.Length; j++)
                {
                    if (frames[j] != null && frames[j].sprite == uiImage.sprite)
                    {
                        currentFrameData = frames[j];
                        return currentFrameData;
                    }
                }
            }
        }

        return null;
    }

    #region IMeshModifier Implementation

    public void ModifyMesh(Mesh mesh)
    {
    }

    public void ModifyMesh(VertexHelper vh)
    {
        if (!enabled) return;
        if (uiImage == null) uiImage = GetComponent<Image>();
        if (uiImage == null) return;

        int count = vh.currentVertCount;
        if (count == 0) return;

        TrimmedSpriteFrame frameData = ResolveFrameDataForMesh();
        if (frameData == null && !flipX && !flipY) return;

        meshVerts.Clear();
        vh.GetUIVertexStream(meshVerts);
        if (meshVerts.Count == 0) return;

        Rect targetRect = uiImage.rectTransform.rect;
        if (targetRect.width <= 0f || targetRect.height <= 0f) return;

        if (frameData != null && frameData.sourceSize.x > 0 && frameData.sourceSize.y > 0)
        {
            // preserveAspect가 켜져 있으면 트림 전 원본 비율(sourceSize)을 기준으로 targetRect 보정
            if (uiImage.preserveAspect)
            {
                float sourceRatio = (float)frameData.sourceSize.x / frameData.sourceSize.y;
                float rectRatio = targetRect.width / targetRect.height;

                if (sourceRatio > rectRatio)
                {
                    float newHeight = targetRect.width / sourceRatio;
                    float yOffset = (targetRect.height - newHeight) * uiImage.rectTransform.pivot.y;
                    targetRect = new Rect(targetRect.xMin, targetRect.yMin + yOffset, targetRect.width, newHeight);
                }
                else
                {
                    float newWidth = targetRect.height * sourceRatio;
                    float xOffset = (targetRect.width - newWidth) * uiImage.rectTransform.pivot.x;
                    targetRect = new Rect(targetRect.xMin + xOffset, targetRect.yMin, newWidth, targetRect.height);
                }
            }

            // 현재 생성된 버텍스들의 바운드를 구해 [0, 1] 정규화
            float vMinX = float.MaxValue, vMaxX = float.MinValue;
            float vMinY = float.MaxValue, vMaxY = float.MinValue;
            float uvMinX = float.MaxValue, uvMaxX = float.MinValue;
            float uvMinY = float.MaxValue, uvMaxY = float.MinValue;

            for (int i = 0; i < meshVerts.Count; i++)
            {
                Vector3 p = meshVerts[i].position;
                if (p.x < vMinX) vMinX = p.x;
                if (p.x > vMaxX) vMaxX = p.x;
                if (p.y < vMinY) vMinY = p.y;
                if (p.y > vMaxY) vMaxY = p.y;

                if (frameData.rotated)
                {
                    Vector4 uv = meshVerts[i].uv0;
                    if (uv.x < uvMinX) uvMinX = uv.x;
                    if (uv.x > uvMaxX) uvMaxX = uv.x;
                    if (uv.y < uvMinY) uvMinY = uv.y;
                    if (uv.y > uvMaxY) uvMaxY = uv.y;
                }
            }

            float vWidth = vMaxX - vMinX;
            float vHeight = vMaxY - vMinY;
            if (vWidth > 0.0001f && vHeight > 0.0001f)
            {
                Rect norm = frameData.GetNormalizedBounds();
                float drawXMin = targetRect.xMin + norm.xMin * targetRect.width;
                float drawXMax = targetRect.xMin + norm.xMax * targetRect.width;
                float drawYMin = targetRect.yMin + norm.yMin * targetRect.height;
                float drawYMax = targetRect.yMin + norm.yMax * targetRect.height;

                for (int i = 0; i < meshVerts.Count; i++)
                {
                    UIVertex v = meshVerts[i];
                    float u = (v.position.x - vMinX) / vWidth;
                    float vCoord = (v.position.y - vMinY) / vHeight;

                    Vector3 pos = v.position;
                    pos.x = Mathf.Lerp(drawXMin, drawXMax, u);
                    pos.y = Mathf.Lerp(drawYMin, drawYMax, vCoord);
                    v.position = pos;

                    if (frameData.rotated)
                    {
                        // 아틀라스에 90도 시계방향 회전되어 저장된 경우 UV를 반시계방향 90도 복원
                        Vector4 uv = v.uv0;
                        uv.x = Mathf.Lerp(uvMinX, uvMaxX, 1f - vCoord);
                        uv.y = Mathf.Lerp(uvMinY, uvMaxY, u);
                        v.uv0 = uv;
                    }

                    meshVerts[i] = v;
                }
            }
        }

        if (flipX || flipY)
        {
            float centerX = (targetRect.xMin + targetRect.xMax) * 0.5f;
            float centerY = (targetRect.yMin + targetRect.yMax) * 0.5f;

            for (int i = 0; i < meshVerts.Count; i++)
            {
                UIVertex v = meshVerts[i];
                Vector3 pos = v.position;

                if (flipX) pos.x = 2f * centerX - pos.x;
                if (flipY) pos.y = 2f * centerY - pos.y;

                v.position = pos;
                meshVerts[i] = v;
            }
        }

        vh.Clear();
        vh.AddUIVertexTriangleStream(meshVerts);
    }

    #endregion

#if UNITY_EDITOR
    private void Reset()
    {
        if (uiImage == null) uiImage = GetComponent<Image>();
    }

    private void OnValidate()
    {
        if (animations != null)
        {
            HashSet<string> usedNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

            foreach (var anim in animations)
            {
                if (anim == null) continue;

                anim.isTransitionAction = (anim.endAction == SpriteGroupEndAction.Transition || anim.endAction == SpriteGroupEndAction.TransitionFadeOut);

                if (anim.spriteGroup != null)
                {
                    string baseName = anim.spriteGroup._Name;
                    string uniqueName = baseName;

                    if (!string.IsNullOrEmpty(baseName) && !usedNames.Add(uniqueName))
                    {
                        string modeCandidate = $"{baseName}_{anim.playMode}";
                        if (usedNames.Add(modeCandidate))
                        {
                            uniqueName = modeCandidate;
                        }
                        else
                        {
                            int suffix = 2;
                            while (!usedNames.Add($"{modeCandidate}_{suffix}"))
                            {
                                suffix++;
                            }
                            uniqueName = $"{modeCandidate}_{suffix}";
                        }
                    }

                    if (anim.stateName != uniqueName)
                    {
                        anim.stateName = uniqueName;
                    }

                    if (anim.frameEvents != null)
                    {
                        int maxFrame = anim.spriteGroup.FrameCount - 1;
                        foreach (var evt in anim.frameEvents)
                        {
                            if (evt != null)
                            {
                                evt.frameIndex = Mathf.Clamp(evt.frameIndex, 0, Mathf.Max(0, maxFrame));
                            }
                        }
                    }
                }
                else
                {
                    anim.stateName = "";
                }
            }
        }

        if (uiImage != null)
        {
            uiImage.SetVerticesDirty();
        }
    }

    /// <summary>
    /// 인스펙터의 ValueDropdown에서 사용할 상태 이름 목록을 반환합니다.
    /// </summary>
    public List<string> GetAnimationNames()
    {
        List<string> list = new List<string>();
        if (animations == null) return list;

        foreach (var anim in animations)
        {
            if (anim == null || anim.spriteGroup == null) continue;
            string name = string.IsNullOrEmpty(anim.stateName) ? anim.spriteGroup._Name : anim.stateName;
            if (!string.IsNullOrEmpty(name) && !list.Contains(name))
            {
                list.Add(name);
            }
        }
        return list;
    }
#endif
}
