using System;
using System.Collections.Generic;

/// <summary>
/// 리스트 / 배열 등 컬렉션용 실무 확장 메서드 모음.
/// </summary>
public static class ListExtensions
{
    private static readonly Random rng = new Random(); // Fisher-Yates 셔플용 랜덤 인스턴스

    /// <summary>
    /// Fisher-Yates 셔플 알고리즘을 사용하여 리스트를 랜덤하게 섞습니다.
    /// </summary>
    public static void Shuffle<T>(this IList<T> list)
    {
        if (list == null || list.Count <= 1) return;

        int n = list.Count;
        while (n > 1)
        {
            n--;
            int k = rng.Next(n + 1);

            T value = list[k];
            list[k] = list[n];
            list[n] = value;
        }
    }

    /// <summary> 컬렉션이 null이거나 비어 있는지 확인합니다. </summary>
    public static bool IsNullOrEmpty<T>(this ICollection<T> collection)
    {
        return collection == null || collection.Count == 0;
    }

    /// <summary> 인덱스 범위를 벗어나지 않고 안전하게 요소를 가져옵니다. </summary>
    public static T GetSafe<T>(this IList<T> list, int index, T defaultValue = default)
    {
        if (list == null || index < 0 || index >= list.Count)
            return defaultValue;
        return list[index];
    }

    /// <summary> 리스트에서 무작위 요소를 안전하게 꺼냅니다. 비어 있으면 false를 반환합니다. </summary>
    public static bool TryGetRandom<T>(this IList<T> list, out T result)
    {
        if (list == null || list.Count == 0)
        {
            result = default;
            return false;
        }
        result = list[UnityEngine.Random.Range(0, list.Count)];
        return true;
    }

    /// <summary>
    /// 가중치(weightSelector)에 비례하여 리스트에서 요소 1개를 무작위로 뽑습니다.
    /// (가중치가 0 이하인 항목은 제외되며, 전체 가중치가 0 이하면 default 반환)
    /// </summary>
    public static T PickWeighted<T>(this IList<T> list, Func<T, float> weightSelector)
    {
        if (list == null || list.Count == 0 || weightSelector == null)
            return default;

        float totalWeight = 0f;
        for (int i = 0; i < list.Count; i++)
        {
            float w = weightSelector(list[i]);
            if (w > 0f) totalWeight += w;
        }

        if (totalWeight <= 0f)
            return default;

        float roll = UnityEngine.Random.Range(0f, totalWeight);
        float cumulative = 0f;
        for (int i = 0; i < list.Count; i++)
        {
            float w = weightSelector(list[i]);
            if (w <= 0f) continue;

            cumulative += w;
            if (roll <= cumulative)
                return list[i];
        }

        return list[list.Count - 1];
    }

    /// <summary> null 체크를 포함한 안전한 ForEach 순회 </summary>
    public static void ForEachSafe<T>(this IList<T> list, Action<T> action)
    {
        if (list == null || action == null) return;
        for (int i = 0; i < list.Count; i++)
            action(list[i]);
    }
}
