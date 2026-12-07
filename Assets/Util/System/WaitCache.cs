using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 코루틴에서 new WaitForSeconds() / new WaitForEndOfFrame() 반복 생성으로 인한 GC 할당을 줄이는 캐시 유틸.
/// 사용 예: yield return WaitCache.Seconds(0.1f);
/// </summary>
public static class WaitCache
{
    private class FloatComparer : IEqualityComparer<float>
    {
        public bool Equals(float x, float y) => Mathf.Approximately(x, y);
        public int GetHashCode(float obj) => Mathf.RoundToInt(obj * 1000f).GetHashCode();
    }

    private static readonly Dictionary<float, WaitForSeconds> scaledCache
        = new Dictionary<float, WaitForSeconds>(32, new FloatComparer());

    private static readonly Dictionary<float, WaitForSecondsRealtime> realtimeCache
        = new Dictionary<float, WaitForSecondsRealtime>(32, new FloatComparer());

    public static readonly WaitForEndOfFrame EndOfFrame = new WaitForEndOfFrame();
    public static readonly WaitForFixedUpdate FixedUpdate = new WaitForFixedUpdate();

    /// <summary> Time.timeScale 영향을 받는 WaitForSeconds 캐시 반환 </summary>
    public static WaitForSeconds Seconds(float seconds)
    {
        if (seconds < 0f) seconds = 0f;
        if (!scaledCache.TryGetValue(seconds, out WaitForSeconds wait))
        {
            wait = new WaitForSeconds(seconds);
            scaledCache[seconds] = wait;
        }
        return wait;
    }

    /// <summary> Time.timeScale 영향을 받지 않는 WaitForSecondsRealtime 캐시 반환 </summary>
    public static WaitForSecondsRealtime SecondsRealtime(float seconds)
    {
        if (seconds < 0f) seconds = 0f;
        if (!realtimeCache.TryGetValue(seconds, out WaitForSecondsRealtime wait))
        {
            wait = new WaitForSecondsRealtime(seconds);
            realtimeCache[seconds] = wait;
        }
        return wait;
    }

    /// <summary> 캐시 전체 초기화 </summary>
    public static void Clear()
    {
        scaledCache.Clear();
        realtimeCache.Clear();
    }
}
