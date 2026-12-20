using System.Collections.Generic;
using UnityEngine;

// 지금 씬에 살아 있는 조준 대상 목록 (Find 없이 찾기 위해)
// 몬스터가 켜질 때 등록, 꺼지거나 죽을 때 해제
public static class Targets
{
    private static readonly List<ITargetable> all = new List<ITargetable>();
    public static IReadOnlyList<ITargetable> All => all;

    public static void Register(ITargetable t)
    {
        if (!all.Contains(t)) all.Add(t);
    }

    public static void Unregister(ITargetable t) => all.Remove(t);

    // Play를 시작할 때마다 목록 비우기 (GameEvents와 같은 이유)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAll() => all.Clear();
}