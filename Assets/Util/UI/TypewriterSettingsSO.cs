using UnityEngine;

/// <summary>
/// 대화창 등에서 글자가 한 글자씩 타이핑되는 연출의 통합 설정 에셋(ScriptableObject).
/// 프로젝트 전역에서 공유할 타이핑 속도, 글자 출력 사운드, 구두점 멈춤 등을 한 곳에서 관리한다.
/// Resources/TypewriterSettings.asset 으로 두면 별도 연결 없이도 자동으로 불러온다.
/// </summary>
[CreateAssetMenu(fileName = "TypewriterSettings", menuName = "Util/Typewriter Settings")]
public class TypewriterSettingsSO : ScriptableObject
{
    [Header("타이핑 속도")]
    [Tooltip("초당 출력되는 글자 수 (높을수록 빠름)")]
    [Min(1f)]
    public float charsPerSecond = 28f;

    [Tooltip("마침표(.), 느낌표(!), 물음표(?), 쉼표(,) 뒤에 잠깐 멈추는 시간(초)")]
    [Min(0f)]
    public float punctuationPause = 0.12f;

    [Tooltip("Time.timeScale = 0 일시정지 중에도 타이핑 진행")]
    public bool useUnscaledTime = false;

    [Header("타이핑 사운드")]
    [Tooltip("글자가 나올 때마다 재생할 사운드 (SoundManager.Instance.Play_Effect 사용)")]
    public SndClass typingSound = null;

    [Tooltip("몇 글자마다 사운드를 재생할지 (1 = 매 글자마다, 2 = 2글자마다)")]
    [Min(1)]
    public int soundEveryNChars = 1;

    [Tooltip("사운드가 너무 겹치지 않도록 보장하는 최소 재생 간격(초)")]
    [Min(0f)]
    public float minSoundInterval = 0.04f;

    [Tooltip("공백이나 줄바꿈 문자에서는 사운드를 재생하지 않음")]
    public bool skipSoundOnWhitespace = true;
}
