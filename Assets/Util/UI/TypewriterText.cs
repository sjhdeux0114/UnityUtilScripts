using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// uGUI Text, TextMeshPro(TMP_Text), 3D TextMesh 모두 지원하는 한 글자씩 타이핑(타자기) 컴포넌트.
/// - 통합 설정(TypewriterSettingsSO)을 공유하거나 개별 오버라이드로 속도와 글자 사운드를 조절할 수 있다.
/// - Rich Text 태그(&lt;color&gt;, &lt;b&gt; 등)가 깨지지 않도록 태그 단위로 건너뛰며 출력한다.
/// </summary>
public class TypewriterText : MonoBehaviour
{
    [Header("대상 텍스트 (비워두면 같은 오브젝트에서 자동 탐색)")]
    [SerializeField] private TMP_Text tmpText;
    [SerializeField] private Text uiText;
    [SerializeField] private TextMesh legacyTextMesh;

    [Header("통합 설정 (공유 에셋)")]
    [Tooltip("비워두면 Resources/TypewriterSettings 에셋을 자동 탐색하고, 없으면 아래 로컬 설정을 사용합니다.")]
    [SerializeField] private TypewriterSettingsSO sharedSettings;
    [Tooltip("체크하면 통합 설정 대신 아래 로컬 속도/사운드 설정을 우선 사용합니다.")]
    [SerializeField] private bool overrideLocalSettings = false;

    [Header("로컬 오버라이드 설정")]
    [Min(1f)]
    [SerializeField] private float localCharsPerSecond = 28f;
    [Min(0f)]
    [SerializeField] private float localPunctuationPause = 0.12f;
    [SerializeField] private bool localUseUnscaledTime = false;
    [SerializeField] private SndClass localTypingSound = null;
    [Min(1)]
    [SerializeField] private int localSoundEveryNChars = 1;
    [Min(0f)]
    [SerializeField] private float localMinSoundInterval = 0.04f;
    [SerializeField] private bool localSkipSoundOnWhitespace = true;

    [Header("자동 재생 옵션")]
    [Tooltip("활성화(OnEnable) 시 현재 텍스트 컴포넌트에 적힌 문장으로 자동 타이핑 시작")]
    [SerializeField] private bool playOnEnable = false;

    private static TypewriterSettingsSO cachedDefaultSettings;
    private static bool searchedDefaultSettings;

    private Coroutine typingCoroutine;
    private string fullText = string.Empty;
    private Action onCompleteCallback;

    public bool IsTyping => typingCoroutine != null;
    public string FullText => fullText;

    private void Awake()
    {
        EnsureTextComponent();
    }

    private void OnEnable()
    {
        EnsureTextComponent();
        if (playOnEnable)
        {
            string initial = GetCurrentText();
            if (!string.IsNullOrEmpty(initial))
                Play(initial);
        }
    }

    private void OnDisable()
    {
        Stop();
    }

    private void EnsureTextComponent()
    {
        if (tmpText == null) tmpText = GetComponent<TMP_Text>();
        if (uiText == null) uiText = GetComponent<Text>();
        if (legacyTextMesh == null) legacyTextMesh = GetComponent<TextMesh>();
    }

    /// <summary>
    /// 코드에서 통합 설정 에셋을 교체한다.
    /// </summary>
    public void SetSharedSettings(TypewriterSettingsSO settings)
    {
        sharedSettings = settings;
    }

    /// <summary>
    /// 코드에서 로컬 타이핑 속도(초당 글자 수)를 변경한다.
    /// </summary>
    public void SetSpeed(float charsPerSecond)
    {
        overrideLocalSettings = true;
        localCharsPerSecond = Mathf.Max(1f, charsPerSecond);
    }

    /// <summary>
    /// 지정한 문장을 한 글자씩 출력한다.
    /// </summary>
    public void Play(string text, Action onComplete = null)
    {
        Play(text, -1f, onComplete);
    }

    /// <summary>
    /// 지정한 문장을 지정 속도(customCharsPerSecond > 0 시 우선 적용)로 한 글자씩 출력한다.
    /// </summary>
    public void Play(string text, float customCharsPerSecond, Action onComplete = null)
    {
        EnsureTextComponent();
        Stop();

        fullText = text ?? string.Empty;
        onCompleteCallback = onComplete;

        if (string.IsNullOrEmpty(fullText) || !gameObject.activeInHierarchy)
        {
            ApplyRawText(fullText);
            InvokeComplete();
            return;
        }

        typingCoroutine = StartCoroutine(TypeRoutine(fullText, customCharsPerSecond));
    }

    /// <summary>
    /// 타이핑을 즉시 스킵하고 전체 문장을 표시한 뒤 완료 콜백을 호출한다.
    /// </summary>
    [ContextMenu("Skip")]
    public void Skip()
    {
        if (!IsTyping) return;
        Stop();
        ApplyRawText(fullText);
        if (tmpText != null)
            tmpText.maxVisibleCharacters = int.MaxValue;
        InvokeComplete();
    }

    /// <summary>
    /// 타이핑을 현재 상태에서 중단한다.
    /// </summary>
    public void Stop()
    {
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }
    }

    /// <summary>
    /// 텍스트를 비우고 타이핑을 중단한다.
    /// </summary>
    public void Clear()
    {
        Stop();
        fullText = string.Empty;
        onCompleteCallback = null;
        ApplyRawText(string.Empty);
    }

    [ContextMenu("Test Play")]
    private void TestPlay()
    {
        if (!Application.isPlaying) return;
        EnsureTextComponent();
        Play(GetCurrentText());
    }

    private TypewriterSettingsSO ResolveActiveSettings()
    {
        if (overrideLocalSettings) return null;
        if (sharedSettings != null) return sharedSettings;

        if (!searchedDefaultSettings)
        {
            searchedDefaultSettings = true;
            cachedDefaultSettings = Resources.Load<TypewriterSettingsSO>("TypewriterSettings");
        }
        return cachedDefaultSettings;
    }

    private IEnumerator TypeRoutine(string source, float customCharsPerSecond)
    {
        TypewriterSettingsSO cfg = ResolveActiveSettings();

        float cps = customCharsPerSecond > 0f
            ? customCharsPerSecond
            : (cfg != null ? cfg.charsPerSecond : localCharsPerSecond);
        cps = Mathf.Max(1f, cps);

        float punctPause = cfg != null ? cfg.punctuationPause : localPunctuationPause;
        bool unscaled = cfg != null ? cfg.useUnscaledTime : localUseUnscaledTime;
        SndClass snd = cfg != null ? cfg.typingSound : localTypingSound;
        int everyN = Mathf.Max(1, cfg != null ? cfg.soundEveryNChars : localSoundEveryNChars);
        float minSndInterval = Mathf.Max(0f, cfg != null ? cfg.minSoundInterval : localMinSoundInterval);
        bool skipWhitespaceSnd = cfg != null ? cfg.skipSoundOnWhitespace : localSkipSoundOnWhitespace;

        float baseCharDelay = 1f / cps;
        float lastSoundTime = -999f;
        int visibleCount = 0;

        // TMP_Text는 maxVisibleCharacters를 사용하면 RichText 태그가 완벽하게 유지되고 레이아웃 흔들림이 없다.
        if (tmpText != null && uiText == null && legacyTextMesh == null)
        {
            tmpText.text = source;
            tmpText.ForceMeshUpdate();
            int totalChars = tmpText.textInfo.characterCount;
            tmpText.maxVisibleCharacters = 0;

            for (int i = 0; i < totalChars; i++)
            {
                tmpText.maxVisibleCharacters = i + 1;
                char ch = tmpText.textInfo.characterInfo[i].character;
                visibleCount++;

                TryPlayTypingSound(snd, ch, visibleCount, everyN, skipWhitespaceSnd, minSndInterval, unscaled, ref lastSoundTime);

                float wait = baseCharDelay + (IsPunctuation(ch) ? punctPause : 0f);
                yield return WaitForTime(wait, unscaled);
            }

            tmpText.maxVisibleCharacters = int.MaxValue;
        }
        else
        {
            // uGUI Text / 3D TextMesh: RichText 태그(<...>)는 한 번에 건너뛰고 실제 글자만 1글자씩 표시
            ApplyRawText(string.Empty);
            int idx = 0;
            int len = source.Length;

            while (idx < len)
            {
                if (source[idx] == '<')
                {
                    int close = source.IndexOf('>', idx);
                    if (close >= 0)
                    {
                        idx = close + 1;
                        continue;
                    }
                }

                char ch = source[idx];
                idx++;
                visibleCount++;

                ApplyRawText(source.Substring(0, idx));
                TryPlayTypingSound(snd, ch, visibleCount, everyN, skipWhitespaceSnd, minSndInterval, unscaled, ref lastSoundTime);

                float wait = baseCharDelay + (IsPunctuation(ch) ? punctPause : 0f);
                yield return WaitForTime(wait, unscaled);
            }

            ApplyRawText(source);
        }

        typingCoroutine = null;
        InvokeComplete();
    }

    private static void TryPlayTypingSound(
        SndClass snd,
        char ch,
        int visibleCount,
        int everyN,
        bool skipWhitespace,
        float minInterval,
        bool unscaled,
        ref float lastSoundTime)
    {
        if (snd == null || snd.Clip == null || SoundManager.Instance == null)
            return;

        if (skipWhitespace && char.IsWhiteSpace(ch))
            return;

        if (visibleCount % everyN != 0)
            return;

        float now = unscaled ? Time.unscaledTime : Time.time;
        if (now - lastSoundTime < minInterval)
            return;

        lastSoundTime = now;
        SoundManager.Instance.Play_Effect(snd);
    }

    private static bool IsPunctuation(char ch)
    {
        return ch == '.' || ch == '!' || ch == '?' || ch == ',' || ch == '…';
    }

    private static IEnumerator WaitForTime(float seconds, bool unscaled)
    {
        if (seconds <= 0f) yield break;
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            yield return null;
        }
    }

    private string GetCurrentText()
    {
        if (tmpText != null) return tmpText.text;
        if (uiText != null) return uiText.text;
        if (legacyTextMesh != null) return legacyTextMesh.text;
        return string.Empty;
    }

    private void ApplyRawText(string value)
    {
        if (tmpText != null) tmpText.text = value;
        if (uiText != null) uiText.text = value;
        if (legacyTextMesh != null) legacyTextMesh.text = value;
    }

    private void InvokeComplete()
    {
        Action cb = onCompleteCallback;
        onCompleteCallback = null;
        cb?.Invoke();
    }
}
