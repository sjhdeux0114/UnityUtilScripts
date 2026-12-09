using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public delegate void EndEvent();

/// <summary>
/// Scale / Alpha AnimationCurve를 자동 생성하기 위한 이징 프리셋.
/// Custom(0)이면 Inspector에서 직접 편집한 AnimationCurve를 그대로 유지한다(기존 씬 하위 호환).
/// </summary>
public enum ZoomEaseType
{
    Custom = 0,       // 사용자 직접 편집 커브 유지
    Linear,           // 일정 속도 (0 -> 1)
    EaseInQuad,       // 천천히 시작 -> 가속
    EaseOutQuad,      // 빠르게 시작 -> 부드럽게 감속
    EaseInOutQuad,    // 부드러운 S자 가감속
    EaseInCubic,      // 강한 가속
    EaseOutCubic,     // 강한 감속
    EaseInOutCubic,   // 강한 S자 가감속
    EaseOutBack,      // 목표보다 살짝 커졌다가 톡 안착 (팝업/카드 등장 추천)
    EaseInBack,       // 살짝 움츠렸다가 가속
    EaseOutElastic,       // 탄성 있게 통통 튕기며 안착 (0 -> 1)
    EaseOutElasticHold,   // 크게 부풀어 유지되다가 후반에 탄성 바운스가 여러 번 남는 연출 (0 -> 1)
    EaseOutBounce,        // 공처럼 튕기며 안착 (0 -> 1)
    Punch,                // 0 -> 1 -> 0 한 번 커졌다가 되돌아오는 강조 연출

    // --- 고정 상수 ---
    ConstantOne,          // 1.0 -> 1.0 고정
    ConstantZero,         // 0.0 -> 0.0 고정

    // --- 1.0 -> 0.0 감소 (퇴장 / 페이드아웃 / 축소) ---
    ShrinkLinear,         // 1 -> 0 일정 속도 감소
    ShrinkEaseInQuad,     // 1 -> 0 천천히 줄다가 빠르게 사라짐
    ShrinkEaseOutQuad,    // 1 -> 0 빠르게 줄다가 부드럽게 사라짐
    ShrinkEaseInOutQuad,  // 1 -> 0 부드러운 S자 감소
    ShrinkEaseInCubic,    // 1 -> 0 강한 가속으로 훅 사라짐
    ShrinkEaseOutCubic,   // 1 -> 0 빠르게 줄다가 천천히 사라짐
    ShrinkEaseInBack,     // 1 -> 살짝 커졌다가(반동) -> 0으로 쏙 사라짐
    ShrinkEaseOutBounce   // 1 -> 0 튕기며 사라짐
}

/// <summary>
/// ZoomOn
/// - 곡선(Curve/alpha) 또는 이징 프리셋(ZoomEaseType)에 따라 Scale/Color/Move/Rotate를 애니메이션.
/// - EnsureInit()로 어느 시점에 메서드를 호출해도 안전하게 1회 초기화를 보장.
/// - RecaptureOrigin()으로 런타임 트랜스폼 변경 후 새 원점을 갱신할 수 있음.
/// - useUnscaledTime 옵션으로 Time.timeScale = 0 환경에서도 UI 연출 정상 재생.
/// </summary>
public class ZoomOn : MonoBehaviour
{
    // ====== Inspector Fields ======

    [Header("Timeline & Curves")]
    [Tooltip("애니메이션 총 시간(초)")]
    public float OnTime = 0.5f;

    [Tooltip("Scale 커브 자동 프리셋 (Custom이 아닌 값을 고르면 아래 Curve 그래프가 자동 적용됨)")]
    public ZoomEaseType scaleEase = ZoomEaseType.Custom;

    [Tooltip("Scale 변화 곡선 (x:0~1 시간, y:스케일)")]
    public AnimationCurve Curve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f));

    [Tooltip("Alpha 커브 자동 프리셋 (Custom이 아닌 값을 고르면 아래 alpha 그래프가 자동 적용됨)")]
    public ZoomEaseType alphaEase = ZoomEaseType.Custom;

    [Tooltip("Alpha 변화 곡선 (x:0~1 시간, y:알파)")]
    public AnimationCurve alpha = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f));

    [Header("Transform Offsets (Local)")]
    [Tooltip("로컬 기준 이동량")]
    public Vector3 MovePower;

    [Tooltip("로컬 기준 회전량(도)")]
    public Vector3 RotatePower;

    [Header("Play & Loop")]
    [Tooltip("오브젝트 활성화 시 자동 재생")]
    public bool bStart = false;

    [Tooltip("애니메이션 종료 후 다시 처음부터 반복")]
    public bool bLoop = false;

    [Tooltip("현재 재생 중 플래그(런타임 상태 표시)")]
    public bool bOn = false;

    [Header("Auto Backward (Ping-Pong)")]
    [Tooltip("체크하면 정방향 Play 완료 후 Auto Backward Delay 뒤에 자동으로 역재생하고 bBackward를 false로 초기화")]
    public bool bAutoBackward = false;

    [Tooltip("정방향 완료 후 역재생 시작까지 대기 시간(초)")]
    public float autoBackwardDelay = 0.5f;

    [Header("Action & Events")]
    [Tooltip("Play 호출 시 비교되는 액션 이름")]
    public string _ActionName = "Zoom";

    [Tooltip("애니메이션 종료 시 호출되는 이벤트")]
    public EndEvent _Event;

    [Header("Delays")]
    [Tooltip("시작 지연(초)")]
    public float delay = 0;

    [Tooltip("이동(Move) 시작 지연(초)")]
    public float Movedelay = 0;

    [Tooltip("지연 동안 강제 투명 처리")]
    public bool b_delayHide = false;

    [Header("Audio")]
    [Tooltip("시작 시 재생할 사운드")]
    public SndClass OnSound = null;

    [Tooltip("종료 시 재생할 사운드")]
    public SndClass OffSound = null;

    [Header("Start/Hide Options")]
    [Tooltip("시작 시 Scale 0으로 숨김")]
    public bool b_Start_Hide = false;

    [Tooltip("끝나면 GameObject 비활성화")]
    public bool b_AutoHide = false;

    [Tooltip("끝나면 Renderer들만 비활성화(Image/Text/SpriteRenderer/TMP)")]
    public bool b_AutoHideImg = false;

    [Header("Positioning & Update")]
    [Tooltip("시작 시 원점 복원 및 목적지 계산 사용(localPosition 기반)")]
    public bool b_SavePos = true;

    [Tooltip("Time.timeScale = 0 (일시정지/슬로우모션) 중에도 실시간으로 애니메이션 재생")]
    public bool useUnscaledTime = false;

    [Tooltip("Unity Update 대신 내부 60fps 코루틴으로 업데이트")]
    public bool b_None_Timer = false;

    [Header("Effect Toggles")]
    [Tooltip("색/알파 애니메이션 비활성화")]
    public bool bNoColor = false;

    [Tooltip("애니메이션 종료 후 숨김까지 지연(초)")]
    public float HideDelay;

    [Tooltip("역재생(시간은 순방향, p만 반전)")]
    public bool bBackward = false;

    [Tooltip("스케일 애니메이션 비활성화")]
    public bool bDontSize = false;

    [Tooltip("회전 루프(초당 RotatePower 누적 회전)")]
    public bool bRotateLoop = false;

    [Header("Color (Runtime)")]
    [Tooltip("현재 색상(런타임 상태)")]
    public Color col = Color.white;

    // ====== Internal State ======
    public Vector3 Org_Pos;                         // 시작 localPosition (초기화 시 저장)
    public Vector3 Org_Rot;                         // 시작 localEulerAngles (초기화 시 저장)
    private Vector3 TargetPos;                      // 목적지 localPosition = Org_Pos + MovePower
    private Vector3 TargetRot;                      // 목적지 localEulerAngles = Org_Rot
    public Vector3 OrgScale = Vector3.one;

    private float LastTime;                         // 진행 시간 누적
    private Text text_t = null;                     // uGUI Text
    private TextMeshProUGUI _text_m_t = null;       // TextMeshPro UGUI
    private Image image_t = null;                   // uGUI Image
    private SpriteRenderer SprRender = null;        // SpriteRenderer

    public bool bSub;
    public List<Image> SubImage = new List<Image>();

    private float delayTime = 0;                    // 내부용 지연 타이머
    private bool bStop = false;                     // Stop()으로 종료 예약 플래그
    private bool b_Loop = false;                    // b_None_Timer일 때 내부 루프 플래그
    private bool bInit = false;                     // _Init 1회 보장
    private bool playedOnSound = false;             // delay 종료 시 OnSound 1회 재생 보장
    private bool isActivatingFromPlay = false;      // Play() 내부 SetActive(true)로 인한 OnEnable 중복 Play 방지
    private Coroutine noneTimerCoroutine = null;    // b_None_Timer 코루틴 중복 방지
    private bool isPendingAutoBackward = false;     // 정방향 종료 시 역재생으로 이어갈지 여부
    private bool isWaitingAutoBackward = false;     // 정방향 종료 후 역재생 대기 카운트다운 중 여부
    private float autoBackwardTimer = 0f;           // 역재생 시작까지 남은 대기 시간
    private bool resetBackwardOnComplete = false;   // 역재생 종료 후 bBackward = false 초기화 여부
    private float activeAutoBackwardDelay = 0f;     // 이번 재생에 적용할 역재생 대기 시간
    private Action oneShotComplete = null;          // PlayAndBackward 1회성 완료 콜백

    public bool IsPlaying => bOn;

    // ====== Unity Lifecycle ======

    private void OnValidate()
    {
        // Inspector에서 Ease 프리셋을 선택하면 즉시 Curve / alpha 그래프에 반영
        ApplyEasePresetsIfNeeded();
    }

    private void Awake()
    {
        EnsureInit();
    }

    private void OnEnable()
    {
        EnsureInit();

        SubImage.Clear();
        if (bSub)
            GetSubData();

        // Play()가 SetActive(true)를 호출해 진입한 경우에는 중복 Play()를 막는다.
        if (bStart && !isActivatingFromPlay)
            Play();
    }

    private void OnDisable()
    {
        // 비활성화 시 잔여 상태와 코루틴을 깔끔히 정리해 재활성화 시 튐 현상 방지
        StopNoneTimerCoroutine();
        CancelAutoBackwardWait();
        if (resetBackwardOnComplete)
        {
            bBackward = false;
            resetBackwardOnComplete = false;
        }
        isPendingAutoBackward = false;
        oneShotComplete = null;
        b_Loop = false;
        bOn = false;
        bStop = false;
        delayTime = 0f;
        LastTime = 0f;
        playedOnSound = false;
    }

    private void Start() { }

    // ====== Initialization & Origin ======

    /// <summary>
    /// 어느 시점에 어떤 메서드가 호출되더라도 초기화가 정확히 1회 보장되도록 한다.
    /// </summary>
    public void EnsureInit()
    {
        if (!bInit)
        {
            bInit = true;
            _Init();
        }
    }

    /// <summary>
    /// 내부 초기화: 렌더러 참조/초기 색/이징 프리셋/원점 저장
    /// </summary>
    public void _Init()
    {
        bInit = true;

        // 호환되는 렌더러 탐색 (Text -> Image -> SpriteRenderer 순 + TMP)
        text_t = GetComponent<Text>();
        if (!text_t)
        {
            image_t = GetComponent<Image>();
            if (!image_t)
                SprRender = GetComponent<SpriteRenderer>();
        }
        _text_m_t = GetComponent<TextMeshProUGUI>();

        // 초기 색 저장
        if (text_t) col = text_t.color;
        if (image_t) col = image_t.color;
        if (SprRender) col = SprRender.color;
        if (_text_m_t) col = _text_m_t.color;

        // 이징 프리셋이 설정되어 있으면 커브 자동 생성
        ApplyEasePresetsIfNeeded();

        // 시작 원점/회전/스케일 및 목적지 저장
        RecaptureOriginInternal();
    }

    /// <summary>
    /// 런타임에 코드로 위치/회전/스케일을 변경한 뒤 현재 트랜스폼을 새 원점으로 갱신한다.
    /// </summary>
    [ContextMenu("Recapture Origin")]
    public void RecaptureOrigin()
    {
        EnsureInit();
        RecaptureOriginInternal();
    }

    private void RecaptureOriginInternal()
    {
        Org_Pos = transform.localPosition - MovePower;
        Org_Rot = transform.localEulerAngles;
        OrgScale = transform.localScale;
        TargetPos = Org_Pos + MovePower;
        TargetRot = Org_Rot;
    }

    /// <summary>
    /// 코드에서 Scale 이징 프리셋을 변경하고 즉시 Curve에 반영한다.
    /// </summary>
    public void SetScaleEase(ZoomEaseType ease)
    {
        scaleEase = ease;
        if (scaleEase != ZoomEaseType.Custom)
            Curve = BuildEaseCurve(scaleEase);
    }

    /// <summary>
    /// 코드에서 Alpha 이징 프리셋을 변경하고 즉시 alpha 커브에 반영한다.
    /// </summary>
    public void SetAlphaEase(ZoomEaseType ease)
    {
        alphaEase = ease;
        if (alphaEase != ZoomEaseType.Custom)
            alpha = BuildEaseCurve(alphaEase);
    }

    private void ApplyEasePresetsIfNeeded()
    {
        if (scaleEase != ZoomEaseType.Custom)
            Curve = BuildEaseCurve(scaleEase);

        if (alphaEase != ZoomEaseType.Custom)
            alpha = BuildEaseCurve(alphaEase);
    }

    /// <summary>외부에서 색을 즉시 교체(렌더러 우선순위 동일)</summary>
    public void SetColor(Color c)
    {
        EnsureInit();
        col = c;
        if (text_t) { text_t.color = c; col = text_t.color; }
        if (image_t) { image_t.color = c; col = image_t.color; }
        if (SprRender) { SprRender.color = c; col = SprRender.color; }
        if (_text_m_t) { _text_m_t.color = c; col = _text_m_t.color; }
    }

    private void GetSubData()
    {
        SubImage = transform.GetComponentsInChildren<Image>(true).ToList();
    }

    // ====== Playback Controls ======

    /// <summary>
    /// 즉시 종료 예약: 다음 _Update에서 종료 처리되도록 플래그 설정
    /// </summary>
    public void Stop()
    {
        StopNoneTimerCoroutine();
        CancelAutoBackwardWait();
        isPendingAutoBackward = false;
        if (resetBackwardOnComplete)
        {
            bBackward = false;
            resetBackwardOnComplete = false;
        }
        oneShotComplete = null;
        b_Loop = false;
        if (bOn)
        {
            float safeOnTime = OnTime > 0f ? OnTime : 1f;
            LastTime = Mathf.Max(0f, safeOnTime - 0.01f);
            bStop = true;
        }
    }

    /// <summary>정방향 재생 시작 (bBackward = false 명시)</summary>
    public void PlayForward(string _Name = "Zoom")
    {
        bBackward = false;
        Play(_Name);
    }

    /// <summary>역재생 시작 (bBackward = true 명시, 첫 프레임 튐 없이 p=1에서 시작)</summary>
    public void PlayBackward(string _Name = "Zoom")
    {
        CancelAutoBackwardWait();
        isPendingAutoBackward = false;
        bBackward = true;
        Play(_Name);
    }

    /// <summary>
    /// 정방향 Play 완료 후 holdSeconds초 뒤에 자동으로 역재생(Backward)하고,
    /// 역재생이 끝나면 bBackward를 false로 초기화한다.
    /// </summary>
    public void PlayAndBackward(float holdSeconds, string _Name = "Zoom", Action onComplete = null)
    {
        CancelAutoBackwardWait();
        bBackward = false;
        isPendingAutoBackward = true;
        resetBackwardOnComplete = false;
        activeAutoBackwardDelay = Mathf.Max(0f, holdSeconds);
        oneShotComplete = onComplete;

        if (!gameObject.activeSelf)
        {
            isActivatingFromPlay = true;
            gameObject.SetActive(true);
            isActivatingFromPlay = false;
        }

        EnsureInit();

        if (!_Name.Equals(_ActionName))
        {
            isPendingAutoBackward = false;
            oneShotComplete = null;
            return;
        }

        StartPlaybackInternal(preservePendingAutoBackward: true);
    }

    /// <summary>
    /// 애니메이션 시작(이미 켜져 있어도 매번 새로 셋업).
    /// 주의: 외부에서 bBackward = true 후 Play()를 호출하는 기존 패턴을 보존하기 위해 bBackward를 덮어쓰지 않는다.
    /// </summary>
    public void Play(string _Name = "Zoom")
    {
        if (!gameObject.activeSelf)
        {
            isActivatingFromPlay = true;
            gameObject.SetActive(true);
            isActivatingFromPlay = false;
        }

        EnsureInit();

        if (!_Name.Equals(_ActionName))
            return;

        StartPlaybackInternal();
    }

    /// <summary>
    /// 아직 재생 중이 아닐 때만 시작 (한 번만)
    /// </summary>
    public void PlayOnce(string _Name = "Zoom")
    {
        EnsureInit();

        if (!_Name.Equals(_ActionName) || bOn)
            return;

        if (!gameObject.activeSelf)
        {
            isActivatingFromPlay = true;
            gameObject.SetActive(true);
            isActivatingFromPlay = false;
        }

        StartPlaybackInternal();
    }

    private void StartPlaybackInternal(bool preservePendingAutoBackward = false)
    {
        if (OnTime <= 0f)
            OnTime = 1f;

        if (!preservePendingAutoBackward)
        {
            CancelAutoBackwardWait();
            if (!bBackward && bAutoBackward)
            {
                isPendingAutoBackward = true;
                activeAutoBackwardDelay = Mathf.Max(0f, autoBackwardDelay);
            }
            else
            {
                isPendingAutoBackward = false;
            }
        }

        if (bSub && SubImage.Count == 0)
            GetSubData();

        TargetPos = Org_Pos + MovePower;
        TargetRot = Org_Rot;

        SetStart();

        bStop = false;
        delayTime = delay;
        playedOnSound = false;
        bOn = true;
        LastTime = 0f;

        if (b_Start_Hide && !bBackward)
            transform.localScale = Vector3.zero;

        // 렌더러 활성화
        if (image_t) image_t.enabled = true;
        if (text_t) text_t.enabled = true;
        if (SprRender) SprRender.enabled = true;
        if (_text_m_t) _text_m_t.enabled = true;

        // 지연이 없으면 즉시 시작 사운드 재생
        if (delayTime <= 0f)
            PlayOnSoundOnce();

        // 타임라인 미사용 모드(자체 60fps 코루틴) — 기존 코루틴이 있으면 먼저 중단해 중복 방지
        if (b_None_Timer)
        {
            StopNoneTimerCoroutine();
            b_Loop = true;
            noneTimerCoroutine = StartCoroutine(update_NoneTime());
        }
    }

    /// <summary>
    /// 시작 프레임 상태 세팅 (정방향: p=0, 역재생: p=1로 세팅하여 첫 프레임 튐 방지)
    /// </summary>
    private void SetStart()
    {
        float p = bBackward ? 1f : 0f;
        float ret_t = EvaluateScale(p);

        if (!bDontSize)
            transform.localScale = OrgScale * ret_t;

        if (b_SavePos)
            transform.localPosition = bBackward ? TargetPos : Org_Pos;

        if (RotatePower != Vector3.zero && !bRotateLoop)
            transform.localEulerAngles = bBackward ? TargetRot : (TargetRot - RotatePower);
        else
            transform.localEulerAngles = Org_Rot;

        if (!bNoColor)
            ApplyAlpha(EvaluateAlpha(p));
    }

    private void StopNoneTimerCoroutine()
    {
        if (noneTimerCoroutine != null)
        {
            StopCoroutine(noneTimerCoroutine);
            noneTimerCoroutine = null;
        }
    }

    private void CancelAutoBackwardWait()
    {
        isWaitingAutoBackward = false;
        autoBackwardTimer = 0f;
    }

    /// <summary>
    /// b_None_Timer 모드일 때 사용하는 고정 틱 코루틴(약 60fps)
    /// </summary>
    private IEnumerator update_NoneTime()
    {
        const float step = 0.01666f;
        var wait = new WaitForSecondsRealtime(step);
        while (b_Loop)
        {
            _Update(step);
            yield return wait;
        }
        noneTimerCoroutine = null;
    }

    /// <summary>
    /// 값 초기화(위치/회전/스케일/알파를 0 시점으로 복원)
    /// </summary>
    [ContextMenu("Test Reset")]
    public void _Reset()
    {
        EnsureInit();

        transform.localPosition = Org_Pos;
        transform.localEulerAngles = Org_Rot;

        float ret_t = EvaluateScale(0f);
        if (!bDontSize)
            transform.localScale = OrgScale * ret_t;

        if (!bNoColor)
            ApplyAlpha(EvaluateAlpha(0f));
    }

    [ContextMenu("Test Play")]
    private void TestPlay()
    {
        if (!Application.isPlaying) return;
        PlayForward(_ActionName);
    }

    [ContextMenu("Test Play Backward")]
    private void TestPlayBackward()
    {
        if (!Application.isPlaying) return;
        PlayBackward(_ActionName);
    }

    [ContextMenu("Test Play And Backward")]
    private void TestPlayAndBackward()
    {
        if (!Application.isPlaying) return;
        PlayAndBackward(autoBackwardDelay, _ActionName);
    }

    // ====== Update Loop ======

    /// <summary>
    /// 외부에서 DeltaTime을 넘겨 수동 업데이트할 수 있음(b_None_Timer 또는 외부 타이밍 시스템)
    /// </summary>
    public virtual void _Update(float DeltaTime)
    {
        if (bOn)
        {
            // --- 시작 지연 처리 ---
            if (delayTime > 0f)
            {
                delayTime -= DeltaTime;
                if (delayTime > 0f)
                {
                    if (b_delayHide)
                        ApplyAlpha(0f);
                    return;
                }

                // 지연이 끝난 시점에 시작 사운드 1회 재생
                PlayOnSoundOnce();
            }

            // --- 본 애니메이션 타임라인 ---
            if (OnTime <= 0f) OnTime = 1f;
            LastTime += DeltaTime;

            if (LastTime >= OnTime)
            {
                if (bStop)
                {
                    // Stop() 예약으로 종료
                    b_Loop = false;
                    bStop = false;
                    if (RotatePower != Vector3.zero)
                        transform.localEulerAngles = Org_Rot;
                    ActionEnd();
                }
                else
                {
                    if (bLoop)
                    {
                        LastTime = 0f;
                    }
                    else
                    {
                        ActionEnd();
                    }
                }
            }

            // 진행도 p (0~1), 역재생이면 반전
            float p = Mathf.Clamp01(LastTime / OnTime);
            if (bBackward) p = 1f - p;

            // Scale
            if (!bDontSize)
            {
                float ret_t = EvaluateScale(p);
                transform.localScale = OrgScale * ret_t;
            }

            // Move (Movedelay 이후부터 비율 mp로 보간, 0 나누기 방지)
            if (b_SavePos)
            {
                float mp = 0f;
                float moveOnTime = OnTime - Movedelay;
                if (moveOnTime <= 0.0001f)
                {
                    mp = LastTime >= Movedelay ? 1f : 0f;
                }
                else if (LastTime >= Movedelay)
                {
                    mp = Mathf.Clamp01((LastTime - Movedelay) / moveOnTime);
                }

                transform.localPosition = bBackward
                    ? Vector3.Lerp(TargetPos, Org_Pos, mp)
                    : Vector3.Lerp(Org_Pos, TargetPos, mp);
            }

            // Rotate (p는 이미 bBackward 반영됨 -> 이중 반전 제거)
            if (RotatePower != Vector3.zero)
            {
                if (bRotateLoop)
                {
                    float dir = bBackward ? -1f : 1f;
                    transform.localEulerAngles += RotatePower * (DeltaTime * dir);
                }
                else
                {
                    transform.localEulerAngles = Vector3.Lerp(TargetRot - RotatePower, TargetRot, p);
                }
            }

            // Color/Alpha
            if (!bNoColor)
                ApplyAlpha(EvaluateAlpha(p));
        }
        else
        {
            // 정방향 종료 후 자동 역재생 대기 카운트다운 (Play 모드 및 Edit 모드 프리뷰 모두 동작)
            if (isWaitingAutoBackward)
            {
                autoBackwardTimer -= DeltaTime;
                if (autoBackwardTimer <= 0f)
                {
                    isWaitingAutoBackward = false;
                    autoBackwardTimer = 0f;
                    resetBackwardOnComplete = true;
                    bBackward = true;
                    StartPlaybackInternal(preservePendingAutoBackward: false);
                }
                return;
            }

            // 종료 후 HideDelay 카운트다운
            LastTime = 0f;
            if (delayTime > 0f)
            {
                delayTime -= DeltaTime;
                if (delayTime <= 0f)
                {
                    delayTime = 0f;
                    _HideProc();
                }
            }
        }
    }

    private float EvaluateScale(float p)
    {
        return (Curve != null && Curve.keys != null && Curve.keys.Length > 0) ? Curve.Evaluate(p) : 1f;
    }

    private float EvaluateAlpha(float p)
    {
        return (alpha != null && alpha.keys != null && alpha.keys.Length > 0) ? alpha.Evaluate(p) : 1f;
    }

    /// <summary>
    /// 주 렌더러와 자식 SubImage의 원래 RGB는 유지하면서 알파만 갱신한다.
    /// </summary>
    private void ApplyAlpha(float a)
    {
        col.a = a;
        if (text_t) text_t.color = col;
        else if (image_t) image_t.color = col;
        else if (SprRender) SprRender.color = col;
        else if (_text_m_t) _text_m_t.color = col;

        if (bSub && SubImage != null && SubImage.Count > 0)
        {
            for (int i = 0; i < SubImage.Count; i++)
            {
                Image im = SubImage[i];
                if (im == null) continue;
                Color subCol = im.color;
                subCol.a = a;
                im.color = subCol;
            }
        }
    }

    private void PlayOnSoundOnce()
    {
        if (playedOnSound) return;
        playedOnSound = true;

        if (OnSound != null && OnSound.Clip != null && SoundManager.Instance != null)
            SoundManager.Instance.Play_Effect(OnSound);
    }

    /// <summary>Hide 처리(렌더러 비활성/오브젝트 비활성/이벤트/오프 사운드/역재생 플래그 초기화)</summary>
    private void _HideProc()
    {
        // 자동 역재생이 완료된 경우 bBackward를 false로 초기화 (SetActive(false) 전에 먼저 정리)
        if (resetBackwardOnComplete)
        {
            bBackward = false;
            resetBackwardOnComplete = false;
        }

        if (b_AutoHideImg)
        {
            if (image_t) image_t.enabled = false;
            if (text_t) text_t.enabled = false;
            if (SprRender) SprRender.enabled = false;
            if (_text_m_t) _text_m_t.enabled = false;
        }

        Action cb = oneShotComplete;
        oneShotComplete = null;

        if (b_AutoHide)
        {
            if (Application.isPlaying)
            {
                gameObject.SetActive(false);
                SetStart();
            }
        }

        _Event?.Invoke();
        cb?.Invoke();

        if (OffSound != null && OffSound.Clip != null && SoundManager.Instance != null)
            SoundManager.Instance.Play_Effect(OffSound);
    }

    /// <summary>애니메이션 종료 시점 처리: 자동 역재생 대기 또는 HideDelay 세팅 및 bOn=false</summary>
    private void ActionEnd()
    {
        bOn = false;

        // 정방향 완료 후 자동 역재생이 예약되어 있으면 바로 숨기지 않고 지정 시간 대기 후 역재생 실행
        if (isPendingAutoBackward && !bBackward)
        {
            isPendingAutoBackward = false;
            delayTime = 0f;
            isWaitingAutoBackward = true;
            autoBackwardTimer = activeAutoBackwardDelay;
            return;
        }

        b_Loop = false;
        delayTime = HideDelay > 0f ? HideDelay : 0.01f;
    }

    /// <summary>Unity Update: b_None_Timer가 false일 때만 내부 타임라인 갱신</summary>
    private void Update()
    {
        if (!b_None_Timer)
        {
            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            _Update(dt);
        }
    }

    // ====== Ease Preset Curve Generator ======

    /// <summary>
    /// ZoomEaseType에 대응하는 부드러운 AnimationCurve(0~1)를 생성한다.
    /// </summary>
    public static AnimationCurve BuildEaseCurve(ZoomEaseType ease)
    {
        if (ease == ZoomEaseType.Linear)
            return AnimationCurve.Linear(0f, 0f, 1f, 1f);
        if (ease == ZoomEaseType.ConstantOne)
            return AnimationCurve.Linear(0f, 1f, 1f, 1f);
        if (ease == ZoomEaseType.ConstantZero)
            return AnimationCurve.Linear(0f, 0f, 1f, 0f);
        if (ease == ZoomEaseType.ShrinkLinear)
            return AnimationCurve.Linear(0f, 1f, 1f, 0f);

        int sampleCount = (ease == ZoomEaseType.EaseOutElasticHold ||
                           ease == ZoomEaseType.EaseOutElastic ||
                           ease == ZoomEaseType.EaseOutBounce ||
                           ease == ZoomEaseType.ShrinkEaseOutBounce) ? 48 : 24;
        const float eps = 0.001f;
        Keyframe[] keys = new Keyframe[sampleCount + 1];

        for (int i = 0; i <= sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            float val = EvaluateEaseFormula(ease, t);

            // 수치 미분으로 매끄러운 접선 기울기(inTangent/outTangent) 계산
            float tPrev = Mathf.Max(0f, t - eps);
            float tNext = Mathf.Min(1f, t + eps);
            float slope = (EvaluateEaseFormula(ease, tNext) - EvaluateEaseFormula(ease, tPrev)) / Mathf.Max(eps, tNext - tPrev);

            keys[i] = new Keyframe(t, val, slope, slope);
        }

        return new AnimationCurve(keys);
    }

    private static float EvaluateEaseFormula(ZoomEaseType ease, float t)
    {
        t = Mathf.Clamp01(t);
        switch (ease)
        {
            case ZoomEaseType.Linear:
                return t;

            case ZoomEaseType.EaseInQuad:
                return t * t;

            case ZoomEaseType.EaseOutQuad:
                return 1f - (1f - t) * (1f - t);

            case ZoomEaseType.EaseInOutQuad:
                return t < 0.5f
                    ? 2f * t * t
                    : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;

            case ZoomEaseType.EaseInCubic:
                return t * t * t;

            case ZoomEaseType.EaseOutCubic:
                return 1f - Mathf.Pow(1f - t, 3f);

            case ZoomEaseType.EaseInOutCubic:
                return t < 0.5f
                    ? 4f * t * t * t
                    : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;

            case ZoomEaseType.EaseOutBack:
            {
                const float c1 = 1.70158f;
                const float c3 = c1 + 1f;
                return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
            }

            case ZoomEaseType.EaseInBack:
            {
                const float c1 = 1.70158f;
                const float c3 = c1 + 1f;
                return c3 * t * t * t - c1 * t * t;
            }

            case ZoomEaseType.EaseOutElastic:
            {
                if (t <= 0f) return 0f;
                if (t >= 1f) return 1f;
                const float c4 = (2f * Mathf.PI) / 3f;
                return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
            }

            case ZoomEaseType.EaseOutElasticHold:
            {
                if (t <= 0f) return 0f;
                if (t >= 1f) return 1f;

                const float riseEnd = 0.18f;
                const float holdEnd = 0.42f;
                const float holdBase = 1.26f;

                // 1구간 (0 ~ 0.18): 빠르게 1.26배까지 커짐
                if (t < riseEnd)
                {
                    float u = t / riseEnd;
                    return holdBase * (1f - Mathf.Pow(1f - u, 3f));
                }

                // 2구간 (0.18 ~ 0.42): 커진 상태(1.26 ~ 1.30배)를 길게 유지
                if (t < holdEnd)
                {
                    float u = (t - riseEnd) / (holdEnd - riseEnd);
                    float s = Mathf.Sin(u * Mathf.PI);
                    return holdBase + 0.04f * s * s;
                }

                // 3구간 (0.42 ~ 1.0): 후반에 1.0 주변으로 탄성 바운스가 여러 번 튕기며 안착
                {
                    float u = (t - holdEnd) / (1f - holdEnd);
                    float damp = Mathf.Exp(-2.4f * u) * (1f - u);
                    return 1f + (holdBase - 1f) * damp * Mathf.Cos(u * 7.0f * Mathf.PI);
                }
            }

            case ZoomEaseType.EaseOutBounce:
            {
                const float n1 = 7.5625f;
                const float d1 = 2.75f;
                if (t < 1f / d1)
                    return n1 * t * t;
                if (t < 2f / d1)
                    return n1 * (t -= 1.5f / d1) * t + 0.75f;
                if (t < 2.5f / d1)
                    return n1 * (t -= 2.25f / d1) * t + 0.9375f;
                return n1 * (t -= 2.625f / d1) * t + 0.984375f;
            }

            case ZoomEaseType.Punch:
                return Mathf.Sin(t * Mathf.PI);

            case ZoomEaseType.ConstantOne:
                return 1f;

            case ZoomEaseType.ConstantZero:
                return 0f;

            case ZoomEaseType.ShrinkLinear:
                return 1f - t;

            case ZoomEaseType.ShrinkEaseInQuad:
                return 1f - EvaluateEaseFormula(ZoomEaseType.EaseInQuad, t);

            case ZoomEaseType.ShrinkEaseOutQuad:
                return 1f - EvaluateEaseFormula(ZoomEaseType.EaseOutQuad, t);

            case ZoomEaseType.ShrinkEaseInOutQuad:
                return 1f - EvaluateEaseFormula(ZoomEaseType.EaseInOutQuad, t);

            case ZoomEaseType.ShrinkEaseInCubic:
                return 1f - EvaluateEaseFormula(ZoomEaseType.EaseInCubic, t);

            case ZoomEaseType.ShrinkEaseOutCubic:
                return 1f - EvaluateEaseFormula(ZoomEaseType.EaseOutCubic, t);

            case ZoomEaseType.ShrinkEaseInBack:
                // 1에서 살짝 커졌다가(반동) 0으로 쏙 사라짐
                return 1f - EvaluateEaseFormula(ZoomEaseType.EaseInBack, t);

            case ZoomEaseType.ShrinkEaseOutBounce:
                return 1f - EvaluateEaseFormula(ZoomEaseType.EaseOutBounce, t);

            default:
                return t;
        }
    }
}
