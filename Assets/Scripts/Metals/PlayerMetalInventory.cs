using System;
using UnityEngine;

public enum MetalType
{
    Iron,
    Tin,
    Steel,
    Pewter,
    Zinc,
    Copper,
    Brass,
    Bronze,
    None,
    All
}

/// <summary>
/// 單一金屬的開關、剩餘量與容量；Clamp 用於維持有效範圍。
/// IsUnlocked：玩家是否已經解鎖這種金屬（關卡開頭的酒瓶解鎖）；沒解鎖就不能燃燒。
/// IsEnabled ：是否正在燃燒（中鍵輪盤切換的就是它）。
/// </summary>
[Serializable]
public class MetalReserve
{
    public MetalType Type;
    [Tooltip("已解鎖。預設 true：沒有放 LevelScene 的測試場景、敵人的金屬都維持原本的行為")]
    public bool IsUnlocked = true;
    public bool IsEnabled = true;
    [Min(0)]
    public float CurrentAmount = 100;
    [Min(0)]
    public float MaxAmount = 100;
    public void Clamp()
    {
        MaxAmount = Mathf.Max(0, MaxAmount);
        CurrentAmount = Mathf.Clamp(CurrentAmount, 0, MaxAmount);
    }
}

/// <summary>
/// 保存玩家金屬存量與開關，並提供所有能力共用的使用狀態查詢。
/// </summary>
public class PlayerMetalInventory : MonoBehaviour, IMetalAbilityStatus
{
    public MetalReserve[] Metals = CreateDefaults();
    private PlayerHealth health;

    [Header("燃燒消耗")]
    [Tooltip("燃燒中的金屬持續消耗：一整份存量可以燒幾秒。0 = 燃燒時不消耗（只靠能力自己呼叫 Consume 扣）")]
    [Min(0f)] public float secondsPerFullReserve = 60f;
    [Tooltip("無限金屬（展示 / 測試用）：已解鎖的金屬永遠是滿的，燃燒與能力都不消耗。")]
    public bool Infinite;
    public Transform MetalOwner => this ? transform : null;

    public Vector3 MetalSignalPosition
    {
        get
        {
            var ownerCollider = this ? GetComponent<Collider>() : null;
            return ownerCollider ? ownerCollider.bounds.center : this ? transform.position : Vector3.zero;
        }
    }

    public bool IsMetalStatusActive
    {
        get
        {
            if (!this || !isActiveAndEnabled)
            {
                return false;
            }

            if (!health)
            {
                health = GetComponent<PlayerHealth>();
            }

            return !health || !health.IsDead;
        }
    }

    public bool IsMetalEnabled(MetalType metal) => IsMetalStatusActive && MetalAbilitySignals.IsRealMetal(metal)
        && CanUse(metal);
    public bool IsUsingAnyMetal
    {
        get
        {
            if (!IsMetalStatusActive || Metals == null)
            {
                return false;
            }

            foreach (var reserve in Metals)
            {
                if (reserve != null && MetalAbilitySignals.IsRealMetal(reserve.Type) && reserve.IsUnlocked
                    && reserve.IsEnabled && reserve.CurrentAmount > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private void Awake()
    {
        MetalAbilitySignals.EnsureServices(this, true);
    }

    private void OnEnable()
    {
        MetalAbilitySignals.Register(this);
    }

    /// 燃燒中的金屬每秒消耗 MaxAmount / secondsPerFullReserve；燒到 0 就自動熄滅（輪盤會播熄滅效果）
    private void Update()
    {
        if (Infinite && Metals != null)
        {
            foreach (var reserve in Metals)
            {
                if (reserve != null && reserve.IsUnlocked)
                {
                    reserve.CurrentAmount = reserve.MaxAmount;
                }
            }

            return;
        }

        if (secondsPerFullReserve <= 0f || !IsMetalStatusActive || Metals == null)
        {
            return;
        }

        foreach (var reserve in Metals)
        {
            if (reserve == null || !MetalAbilitySignals.IsRealMetal(reserve.Type) || !reserve.IsUnlocked
                || !reserve.IsEnabled || reserve.CurrentAmount <= 0f)
            {
                continue;
            }

            reserve.CurrentAmount -= reserve.MaxAmount / secondsPerFullReserve * Time.deltaTime;
            reserve.Clamp();
        }
    }

    private void OnDisable()
    {
        MetalAbilitySignals.Unregister(this);
    }

    public bool CanUse(MetalType type)
    {
        var reserve = Get(type);
        return reserve != null && reserve.IsUnlocked && reserve.IsEnabled && reserve.CurrentAmount > 0;
    }

    public bool IsUnlocked(MetalType type)
    {
        var reserve = Get(type);
        return reserve != null && reserve.IsUnlocked;
    }

    /// <summary>解鎖並把存量補到至少 fill（0–1，佔容量的比例）。酒瓶用。</summary>
    public void Unlock(MetalType type, float fill = 1f)
    {
        var reserve = Get(type);
        if (reserve == null)
        {
            return;
        }

        reserve.IsUnlocked = true;
        reserve.CurrentAmount = Mathf.Max(reserve.CurrentAmount, Mathf.Clamp01(fill) * reserve.MaxAmount);
        reserve.Clamp();
    }

    public void Add(MetalType type, float amount)
    {
        var reserve = Get(type);
        if (reserve != null)
        {
            reserve.CurrentAmount += Mathf.Max(0, amount);
            reserve.Clamp();
        }
    }

    public bool Consume(MetalType type, float amount)
    {
        var reserve = Get(type);
        if (amount < 0 || !CanUse(type) || reserve.CurrentAmount < amount)
        {
            return false;
        }

        if (!Infinite)
        {
            reserve.CurrentAmount -= amount;
        }

        return true;
    }

    private void OnValidate()
    {
        if (Metals == null)
        {
            Metals = CreateDefaults();
        }

        foreach (var reserve in Metals)
        {
            reserve?.Clamp();
        }
    }

    private static MetalReserve[] CreateDefaults()
    {
        var reserves = new MetalReserve[8];
        for (int i = 0; i < 8; i++)
        {
            reserves[i] = new MetalReserve
            {
                Type = (MetalType)i
            };
        }

        return reserves;
    }

    public MetalReserve Get(MetalType type)
    {
        if (Metals == null)
        {
            return null;
        }

        foreach (var reserve in Metals)
        {
            if (reserve != null && reserve.Type == type)
            {
                reserve.Clamp();
                return reserve;
            }
        }

        return null;
    }
}