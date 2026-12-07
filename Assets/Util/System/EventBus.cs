using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 문자열 기반 SendMsg 대신 구조체/클래스 타입으로 안전하게 통신하는 전역 이벤트 버스.
/// 사용 예:
///   public struct ScoreChangedEvent { public int Score; }
///   EventBus.Subscribe&lt;ScoreChangedEvent&gt;(OnScoreChanged);
///   EventBus.Publish(new ScoreChangedEvent { Score = 100 });
///   EventBus.Unsubscribe&lt;ScoreChangedEvent&gt;(OnScoreChanged);
/// </summary>
public static class EventBus
{
    private static readonly Dictionary<Type, List<Delegate>> subscribers
        = new Dictionary<Type, List<Delegate>>(32);

    /// <summary> 특정 이벤트 타입 T를 구독한다. (중복 등록 방지) </summary>
    public static void Subscribe<T>(Action<T> listener)
    {
        if (listener == null) return;

        Type type = typeof(T);
        if (!subscribers.TryGetValue(type, out List<Delegate> list))
        {
            list = new List<Delegate>(4);
            subscribers[type] = list;
        }

        if (!list.Contains(listener))
            list.Add(listener);
    }

    /// <summary> 특정 이벤트 타입 T 구독을 해제한다. (OnDisable / OnDestroy에서 호출 권장) </summary>
    public static void Unsubscribe<T>(Action<T> listener)
    {
        if (listener == null) return;

        Type type = typeof(T);
        if (subscribers.TryGetValue(type, out List<Delegate> list))
        {
            list.Remove(listener);
            if (list.Count == 0)
                subscribers.Remove(type);
        }
    }

    /// <summary> 이벤트 T를 모든 구독자에게 발행한다. </summary>
    public static void Publish<T>(T eventData)
    {
        Type type = typeof(T);
        if (!subscribers.TryGetValue(type, out List<Delegate> list) || list.Count == 0)
            return;

        // 발행 도중 구독 추가/해제가 일어나도 안전하도록 스냅샷 순회
        Delegate[] snapshot = list.ToArray();
        for (int i = 0; i < snapshot.Length; i++)
        {
            try
            {
                if (snapshot[i] is Action<T> callback)
                    callback.Invoke(eventData);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
    }

    /// <summary> 특정 이벤트 타입의 구독자를 모두 제거한다. </summary>
    public static void Clear<T>()
    {
        subscribers.Remove(typeof(T));
    }

    /// <summary> 모든 이벤트 구독을 초기화한다. (씬 전환 등) </summary>
    public static void ClearAll()
    {
        subscribers.Clear();
    }
}
