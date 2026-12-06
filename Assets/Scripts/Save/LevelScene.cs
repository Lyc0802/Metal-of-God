using UnityEngine;

/// <summary>
/// 每個遊玩場景放一個（空物件掛上即可）。進場時決定玩家的狀態從哪裡來，並在一關的開頭存檔：
///
///   1. 從上一個場景走過來（LevelExitTrigger / SceneLoadTrigger）、主選單的新遊戲／繼續
///        → 用帶過來的狀態；如果這個場景是一關的開頭（isLevelStart），補滿血並寫進硬碟存檔
///   2. 死亡後重新載入這個場景
///        → 用這個場景進場時的狀態（SaveSystem.Session），不存檔
///   3. 直接在 Editor 開這個場景按 Play，但硬碟存檔剛好就是這一關
///        → 用硬碟存檔
///   4. 以上都沒有（直接開場景測試）
///        → 用下面的「測試用狀態」，不存檔，不會蓋掉真正的存檔
///
/// 沒有放 LevelScene 的場景（例如測試場景）完全不受影響：金屬維持 Player prefab 的預設（全部解鎖）。
/// </summary>
public class LevelScene : MonoBehaviour
{
    [Tooltip("這個場景是一關的開頭：從上一關進來時補滿血並存檔。\n" +
             "同一關裡的後續場景（例如城堡入口 → Boss 房的 Boss 房）不要勾。")]
    public bool isLevelStart = true;

    [Tooltip("從前一個場景走進來時補滿血量與「已解鎖金屬」的存量（不寫硬碟存檔）。\n" +
             "給 Boss 房這種「同一關、但進場前要整備好」的場景用；死亡重來時也會回到這個補滿的狀態。\n" +
             "isLevelStart 已經勾的場景不需要再勾（它本來就補滿血，但不補金屬）。")]
    public bool refillOnArrival = false;

    [Header("直接開這個場景測試時（沒有從前面的場景帶狀態過來）")]
    [Tooltip("已經解鎖的金屬，例如第 3 關測試時填 Iron、Steel、Zinc、Brass")]
    public MetalType[] testUnlocked = { MetalType.Iron, MetalType.Steel };
    [Range(0, 1)] public float testAmount = 1f;

    void Start()
    {
        string scene = gameObject.scene.name;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (!player) Debug.LogError("[LevelScene] 找不到 Tag 為 Player 的物件");

        SaveData data = SaveSystem.TakeCarry(scene);
        bool arrived = data != null;
        string source = "從前一個場景帶過來";

        if (data == null && SaveSystem.Session != null && SaveSystem.Session.scene == scene)
        {
            data = SaveSystem.Session.Clone();
            source = "進場時的狀態（死亡重來）";
        }
        if (data == null)
        {
            var disk = SaveSystem.Read();
            if (disk != null && disk.scene == scene)
            {
                data = disk;
                source = "硬碟存檔";
            }
        }
        if (data == null)
        {
            data = TestState(scene);
            source = "測試用狀態";
        }

        if (isLevelStart && arrived) data.health = 1f;    // 新的一關從滿血開始
        if (refillOnArrival && arrived)
        {
            data.health = 1f;
            foreach (var m in data.metals)
            {
                if (m.unlocked) m.amount = 1f;
            }
        }
        data.scene = scene;
        data.ApplyTo(player);
        SaveSystem.Session = data.Clone();
        if (isLevelStart && arrived) SaveSystem.Write(data);
        Debug.Log($"[LevelScene] {scene}：玩家狀態來自{source}");
    }

    SaveData TestState(string scene)
    {
        var d = new SaveData { scene = scene, gender = PlayerCharacter.Current, health = 1f };
        foreach (var m in SaveData.AllMetals)
        {
            bool on = System.Array.IndexOf(testUnlocked, m) >= 0;
            d.metals.Add(new SaveData.MetalState { type = m.ToString(), unlocked = on, amount = on ? testAmount : 0f });
        }
        return d;
    }

    /// <summary>
    /// 換場景前呼叫：把玩家現在的狀態帶到 nextScene。
    /// LevelExitTrigger 會自動呼叫；其他換場景的程式（例如 SceneLoadTrigger）也要在 LoadScene 前呼叫。
    /// </summary>
    public static void CarryCurrentStateTo(string nextScene)
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (!player) return;
        SaveSystem.CarryTo(nextScene, SaveData.Capture(player, nextScene));
    }
}
