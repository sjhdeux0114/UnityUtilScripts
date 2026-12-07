using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 화면 전체 페이드 인/아웃 및 비동기 씬 전환을 한 줄로 처리하는 전역 페이더.
/// 씬에 미리 배치하지 않아도 SceneFader.LoadScene("Main", 0.4f) 호출 시 자동 생성된다.
/// </summary>
public class SceneFader : MonoBehaviour
{
    private static SceneFader instance;

    private Canvas fadeCanvas;
    private Image fadeImage;
    private Coroutine fadeCoroutine;
    private bool isTransitioning;

    public static bool IsTransitioning => instance != null && instance.isTransitioning;

    private static SceneFader Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject go = new GameObject("[SceneFader]");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<SceneFader>();
                instance.CreateOverlay();
            }
            return instance;
        }
    }

    /// <summary>
    /// 화면을 어둡게 페이드아웃 → 비동기 씬 로드 → 다시 밝게 페이드인한다.
    /// </summary>
    public static void LoadScene(string sceneName, float fadeDuration = 0.35f, Color? fadeColor = null, Action onComplete = null)
    {
        Instance.StartSceneTransition(sceneName, fadeDuration, fadeColor ?? Color.black, onComplete);
    }

    /// <summary>
    /// 씬 전환 없이 화면을 페이드아웃 → onMidpoint 실행 → 페이드인한다. (스테이지 리셋/텔레포트 등에 유용)
    /// </summary>
    public static void FadeTransition(Action onMidpoint, float fadeDuration = 0.3f, Color? fadeColor = null, Action onComplete = null)
    {
        Instance.StartActionTransition(onMidpoint, fadeDuration, fadeColor ?? Color.black, onComplete);
    }

    /// <summary> 화면을 지정 색으로 가린다(Alpha 0 -> 1). </summary>
    public static void FadeOut(float duration = 0.35f, Color? fadeColor = null, Action onComplete = null)
    {
        Instance.StartSingleFade(0f, 1f, duration, fadeColor ?? Color.black, hideAfter: false, onComplete);
    }

    /// <summary> 가려진 화면을 다시 밝힌다(Alpha 1 -> 0). </summary>
    public static void FadeIn(float duration = 0.35f, Color? fadeColor = null, Action onComplete = null)
    {
        Instance.StartSingleFade(1f, 0f, duration, fadeColor ?? Color.black, hideAfter: true, onComplete);
    }

    private void CreateOverlay()
    {
        fadeCanvas = gameObject.AddComponent<Canvas>();
        fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        fadeCanvas.sortingOrder = 32000;

        GameObject imgObj = new GameObject("FadeImage");
        imgObj.transform.SetParent(transform, false);
        fadeImage = imgObj.AddComponent<Image>();
        fadeImage.color = new Color(0f, 0f, 0f, 0f);
        fadeImage.raycastTarget = true;
        fadeImage.rectTransform.SetStretchFull();

        fadeImage.gameObject.SetActive(false);
    }

    private void StartSceneTransition(string sceneName, float duration, Color color, Action onComplete)
    {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(SceneTransitionRoutine(sceneName, duration, color, onComplete));
    }

    private void StartActionTransition(Action onMidpoint, float duration, Color color, Action onComplete)
    {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(ActionTransitionRoutine(onMidpoint, duration, color, onComplete));
    }

    private void StartSingleFade(float from, float to, float duration, Color color, bool hideAfter, Action onComplete)
    {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(SingleFadeRoutine(from, to, duration, color, hideAfter, onComplete));
    }

    private IEnumerator SceneTransitionRoutine(string sceneName, float duration, Color color, Action onComplete)
    {
        isTransitioning = true;
        yield return FadeAlpha(0f, 1f, duration, color);

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op != null)
        {
            while (!op.isDone)
                yield return null;
        }

        yield return FadeAlpha(1f, 0f, duration, color);
        fadeImage.gameObject.SetActive(false);
        isTransitioning = false;
        fadeCoroutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator ActionTransitionRoutine(Action onMidpoint, float duration, Color color, Action onComplete)
    {
        isTransitioning = true;
        yield return FadeAlpha(0f, 1f, duration, color);

        onMidpoint?.Invoke();
        yield return null;

        yield return FadeAlpha(1f, 0f, duration, color);
        fadeImage.gameObject.SetActive(false);
        isTransitioning = false;
        fadeCoroutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator SingleFadeRoutine(float from, float to, float duration, Color color, bool hideAfter, Action onComplete)
    {
        isTransitioning = true;
        yield return FadeAlpha(from, to, duration, color);
        if (hideAfter) fadeImage.gameObject.SetActive(false);
        isTransitioning = false;
        fadeCoroutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator FadeAlpha(float from, float to, float duration, Color color)
    {
        fadeImage.gameObject.SetActive(true);
        float safeDur = Mathf.Max(0.01f, duration);
        float elapsed = 0f;

        while (elapsed < safeDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float a = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / safeDur));
            fadeImage.color = new Color(color.r, color.g, color.b, a);
            yield return null;
        }

        fadeImage.color = new Color(color.r, color.g, color.b, to);
    }
}
