using UnityEngine;

[System.Serializable]
public class TrimmedSpriteFrame
{
    public string frameName;
    public Sprite sprite;

    [Tooltip("원본 이미지(좌상단 기준)에서 트림된 스프라이트의 위치와 크기 (px)")]
    public Rect spriteSourceSize;

    [Tooltip("트림 전 원본 이미지 전체 크기 (px)")]
    public Vector2Int sourceSize;

    [Tooltip("아틀라스 내에서 90도 시계방향 회전 여부")]
    public bool rotated;

    /// <summary>
    /// 트림 전 원본 영역(0~1, 좌하단 기준) 내에서 이 프레임이 차지하는 정규화된 Rect를 반환합니다.
    /// </summary>
    public Rect GetNormalizedBounds()
    {
        if (sourceSize.x <= 0 || sourceSize.y <= 0)
        {
            return new Rect(0f, 0f, 1f, 1f);
        }

        float invW = 1f / sourceSize.x;
        float invH = 1f / sourceSize.y;

        float xMin = spriteSourceSize.x * invW;
        float width = spriteSourceSize.width * invW;

        // JSON의 spriteSourceSize.y는 좌상단 기준이므로 Unity 좌하단 기준으로 변환
        float yMin = 1f - ((spriteSourceSize.y + spriteSourceSize.height) * invH);
        float height = spriteSourceSize.height * invH;

        return new Rect(xMin, yMin, width, height);
    }
}

[CreateAssetMenu(fileName = "TrimmedSpriteGroup", menuName = "TrimmedSpriteGroup")]
public class TrimmedSpriteGroup : ScriptableObject
{
    public string _Name;
    public Vector2Int sourceSize;
    public TrimmedSpriteFrame[] frames;
    public float _fps = 30f;
    public SndClass _snd;
    public SPRITE_DIR _dir;

    public int FrameCount => frames != null ? frames.Length : 0;
}
