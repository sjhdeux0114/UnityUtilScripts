using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 피격·강조 시 SpriteRenderer, UI Graphic(Image 등), 3D MeshRenderer를 짧게 반짝이게 하는 컴포넌트.
/// MeshRenderer는 MaterialPropertyBlock을 사용해 머티리얼 인스턴스 누수를 방지한다.
/// </summary>
public class HitFlash : MonoBehaviour
{
    [Header("기본 반짝임 설정")]
    [SerializeField] private Color flashColor = Color.white;
    [SerializeField] private float flashDuration = 0.08f;
    [SerializeField] private int flashCount = 1;
    [SerializeField] private bool includeChildren = true;
    [SerializeField] private bool useUnscaledTime = true;

    private SpriteRenderer[] spriteRenderers;
    private Color[] origSpriteColors;

    private Graphic[] graphics;
    private Color[] origGraphicColors;

    private MeshRenderer[] meshRenderers;
    private MaterialPropertyBlock propBlock;

    private bool initialized;
    private Coroutine flashCoroutine;

    private static readonly int PropColor = Shader.PropertyToID("_Color");
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        EnsureInit();
    }

    private void EnsureInit()
    {
        if (initialized) return;
        initialized = true;

        spriteRenderers = includeChildren
            ? GetComponentsInChildren<SpriteRenderer>(true)
            : GetComponents<SpriteRenderer>();
        origSpriteColors = new Color[spriteRenderers.Length];
        for (int i = 0; i < spriteRenderers.Length; i++)
            origSpriteColors[i] = spriteRenderers[i].color;

        graphics = includeChildren
            ? GetComponentsInChildren<Graphic>(true)
            : GetComponents<Graphic>();
        origGraphicColors = new Color[graphics.Length];
        for (int i = 0; i < graphics.Length; i++)
            origGraphicColors[i] = graphics[i].color;

        meshRenderers = includeChildren
            ? GetComponentsInChildren<MeshRenderer>(true)
            : GetComponents<MeshRenderer>();
        propBlock = new MaterialPropertyBlock();
    }

    /// <summary> 기본 설정으로 반짝임 재생 </summary>
    [ContextMenu("Test Flash")]
    public void Flash()
    {
        Flash(flashColor, flashDuration, flashCount);
    }

    /// <summary> 지정 색상/시간/횟수로 반짝임 재생 </summary>
    public void Flash(Color color, float duration = 0.08f, int count = 1)
    {
        if (!gameObject.activeInHierarchy) return;
        EnsureInit();

        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            RestoreOriginalColors();
        }

        flashCoroutine = StartCoroutine(FlashRoutine(color, Mathf.Max(0.01f, duration), Mathf.Max(1, count)));
    }

    private IEnumerator FlashRoutine(Color color, float duration, int count)
    {
        for (int c = 0; c < count; c++)
        {
            ApplyFlashColor(color);
            yield return WaitTime(duration);
            RestoreOriginalColors();

            if (c < count - 1)
                yield return WaitTime(duration * 0.5f);
        }
        flashCoroutine = null;
    }

    private void ApplyFlashColor(Color color)
    {
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            if (spriteRenderers[i] != null)
                spriteRenderers[i].color = color;
        }

        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null)
                graphics[i].color = color;
        }

        for (int i = 0; i < meshRenderers.Length; i++)
        {
            MeshRenderer mr = meshRenderers[i];
            if (mr == null) continue;
            mr.GetPropertyBlock(propBlock);
            propBlock.SetColor(PropColor, color);
            propBlock.SetColor(PropBaseColor, color);
            mr.SetPropertyBlock(propBlock);
        }
    }

    private void RestoreOriginalColors()
    {
        if (!initialized) return;

        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            if (spriteRenderers[i] != null)
                spriteRenderers[i].color = origSpriteColors[i];
        }

        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null)
                graphics[i].color = origGraphicColors[i];
        }

        for (int i = 0; i < meshRenderers.Length; i++)
        {
            if (meshRenderers[i] != null)
                meshRenderers[i].SetPropertyBlock(null);
        }
    }

    private IEnumerator WaitTime(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            yield return null;
        }
    }

    private void OnDisable()
    {
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }
        RestoreOriginalColors();
    }
}
