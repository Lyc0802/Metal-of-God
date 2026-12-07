using System;
using UnityEngine;

/// <summary>
/// 共用的戰鬥視線檢查，略過攻擊者及目標自身的碰撞器。
/// </summary>
public static class CombatSight
{
    public static bool Clear(Vector3 origin, Vector3 point, Transform source, Transform target)
    {
        var delta = point - origin;
        if (delta.sqrMagnitude < .0001f)
        {
            return true;
        }

        // 每個敵人每幀都會檢查（TestEnemy 與 EnemySuspicion 各一次）：用固定緩衝區、不排序，
        // 只找「最近的一個不屬於自己的碰撞器」，避免 RaycastAll + Sort 每幀產生大量垃圾。
        int count = Physics.RaycastNonAlloc(origin, delta.normalized, buffer, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        Collider first = null;
        for (int i = 0; i < count; i++)
        {
            var hit = buffer[i];
            if (hit.distance >= nearest || hit.collider.transform.IsChildOf(source))
            {
                continue;
            }

            nearest = hit.distance;
            first = hit.collider;
        }

        return !first || first.transform.IsChildOf(target);
    }

    private static readonly RaycastHit[] buffer = new RaycastHit[64];
}
