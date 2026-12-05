using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一份存檔／一個場景進場時的玩家狀態：在哪個場景、選的角色、血量、每種金屬有沒有解鎖與存量。
/// 用 JsonUtility 存成 JSON。金屬種類存成名稱字串（"Iron"…），以後 MetalType 調整順序也讀得回來。
/// </summary>
[Serializable]
public class SaveData
{
    public int version = 1;
    public string scene;
    public PlayerCharacter.Gender gender;
    [Range(0, 1)] public float health = 1f;              // 佔最大血量的比例
    public List<MetalState> metals = new List<MetalState>();

    [Serializable]
    public class MetalState
    {
        public string type;
        public bool unlocked;
        [Range(0, 1)] public float amount;               // 佔容量的比例
    }

    /// 8 種真正的金屬（MetalType 前 8 個）
    public static IEnumerable<MetalType> AllMetals
    {
        get
        {
            for (int i = 0; i < 8; i++) yield return (MetalType)i;
        }
    }

    public SaveData Clone() => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(this));

    /// 新遊戲：全部金屬鎖住、存量 0，滿血
    public static SaveData NewGame(string scene, PlayerCharacter.Gender gender)
    {
        var d = new SaveData { scene = scene, gender = gender, health = 1f };
        foreach (var m in AllMetals) d.metals.Add(new MetalState { type = m.ToString(), unlocked = false, amount = 0f });
        return d;
    }

    /// 從玩家身上讀出目前的狀態
    public static SaveData Capture(GameObject player, string scene)
    {
        var d = new SaveData { scene = scene, gender = PlayerCharacter.Current };
        if (!player) return d;

        var hp = player.GetComponent<PlayerHealth>();
        if (hp) d.health = hp.MaxHealth > 0 ? Mathf.Clamp01(hp.CurrentHealth / hp.MaxHealth) : 1f;

        var inv = player.GetComponent<PlayerMetalInventory>();
        if (inv)
            foreach (var m in AllMetals)
            {
                var r = inv.Get(m);
                if (r == null) continue;
                d.metals.Add(new MetalState
                {
                    type = m.ToString(),
                    unlocked = r.IsUnlocked,
                    amount = r.MaxAmount > 0 ? Mathf.Clamp01(r.CurrentAmount / r.MaxAmount) : 0f,
                });
            }
        return d;
    }

    /// 把狀態套到玩家身上：角色、血量、金屬解鎖與存量；所有金屬先熄滅
    public void ApplyTo(GameObject player)
    {
        PlayerCharacter.Current = gender;
        if (!player) return;

        var hp = player.GetComponent<PlayerHealth>();
        if (hp && !hp.IsDead) hp.CurrentHealth = Mathf.Clamp(health * hp.MaxHealth, 1f, hp.MaxHealth);

        var inv = player.GetComponent<PlayerMetalInventory>();
        if (!inv) return;
        foreach (var r in inv.Metals)
        {
            if (r == null || (int)r.Type >= 8) continue;
            var s = metals.Find(x => x.type == r.Type.ToString());
            r.IsUnlocked = s != null && s.unlocked;      // 存檔裡沒有的金屬 = 沒解鎖
            r.CurrentAmount = s != null ? s.amount * r.MaxAmount : 0f;
            r.IsEnabled = false;
            r.Clamp();
        }
    }
}
