using System;
using UnityEngine;

/// <summary>
/// 玩家選的角色（男 / 女）。只存在記憶體裡，跟著存檔走（SaveData.gender）：
///   新遊戲時由選角畫面決定 → SaveSystem.NewGame(第一關, 性別)
///   繼續遊戲、換關、死亡重來時由 LevelScene 從存檔還原
/// 設定改變時會發出 Changed 事件，正在顯示的 HUD 頭像會立刻換掉。
/// 還沒有選角畫面前，可以用 Unity 上方選單 Tools ▸ Player Character 決定「直接開場景測試」時用哪一個。
/// </summary>
public static class PlayerCharacter
{
    public enum Gender { Male, Female }

    static Gender current;

    public static event Action<Gender> Changed;

    public static Gender Current
    {
        get => current;
        set
        {
            if (value == current) return;
            current = value;
            Changed?.Invoke(value);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Changed = null;
        current = EditorDefault();
    }

#if UNITY_EDITOR
    const string EditorKey = "PlayerCharacter.EditorDefault";

    static Gender EditorDefault() => (Gender)UnityEditor.EditorPrefs.GetInt(EditorKey, (int)Gender.Male);

    static void SetEditorDefault(Gender g)
    {
        UnityEditor.EditorPrefs.SetInt(EditorKey, (int)g);
        if (Application.isPlaying) Current = g;           // Play 中切換：立刻換頭像
    }

    [UnityEditor.MenuItem("Tools/Player Character/Male")]
    static void UseMale() => SetEditorDefault(Gender.Male);

    [UnityEditor.MenuItem("Tools/Player Character/Female")]
    static void UseFemale() => SetEditorDefault(Gender.Female);

    [UnityEditor.MenuItem("Tools/Player Character/Male", true)]
    static bool CheckMale() => UpdateChecks();

    [UnityEditor.MenuItem("Tools/Player Character/Female", true)]
    static bool CheckFemale() => UpdateChecks();

    static bool UpdateChecks()
    {
        UnityEditor.Menu.SetChecked("Tools/Player Character/Male", EditorDefault() == Gender.Male);
        UnityEditor.Menu.SetChecked("Tools/Player Character/Female", EditorDefault() == Gender.Female);
        return true;
    }
#else
    static Gender EditorDefault() => Gender.Male;
#endif
}
