using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 存檔系統：只在「一關的開頭」寫進硬碟，關卡中途不存。
///
///   硬碟存檔（save.json）：最後一次進入某一關開頭時的狀態。繼續遊戲 = 回到那一關的開頭。
///   Session（只在記憶體）：目前這個場景「進場時」的狀態。死亡重新載入場景時用它還原，
///                         所以死掉會回到進場時的血量與金屬存量，而不是死前的。
///   Carry（只在記憶體）  ：換場景時要帶到下一個場景的狀態（LevelExitTrigger / SceneLoadTrigger 設定）。
///
/// 每個遊玩場景放一個 LevelScene，由它在進場時決定要用哪一份狀態、要不要寫硬碟。
/// 主選單之後可以呼叫 NewGame / Continue / HasSave。
/// </summary>
public static class SaveSystem
{
    const string FileName = "save.json";

    public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);
    public static bool HasSave => File.Exists(FilePath);

    /// 目前場景進場時的狀態（死亡重來用）
    public static SaveData Session;
    static SaveData carry;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Session = null;
        carry = null;
    }

    // ------------------------------------------------------------------
    // 硬碟
    // ------------------------------------------------------------------

    public static void Write(SaveData data)
    {
        try
        {
            // 先寫到暫存檔再換掉，寫到一半當掉也不會把舊存檔弄壞
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);
            Debug.Log($"[SaveSystem] 已存檔：{data.scene} → {FilePath}");
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveSystem] 存檔失敗：{e.Message}");
        }
    }

    public static SaveData Read()
    {
        if (!HasSave) return null;
        try
        {
            var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
            return d != null && !string.IsNullOrEmpty(d.scene) ? d : null;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveSystem] 讀檔失敗：{e.Message}");
            return null;
        }
    }

    public static void Delete()
    {
        if (HasSave) File.Delete(FilePath);
    }

    // ------------------------------------------------------------------
    // 換場景
    // ------------------------------------------------------------------

    /// 設定要帶到 scene 的狀態；scene 載入後由那邊的 LevelScene 取走
    public static void CarryTo(string scene, SaveData data)
    {
        data.scene = scene;
        carry = data;
    }

    /// LevelScene 用：如果有要帶到這個場景的狀態就取走（只能取一次）
    public static SaveData TakeCarry(string scene)
    {
        if (carry == null || carry.scene != scene) return null;
        var d = carry;
        carry = null;
        return d;
    }

    /// 主選單「新遊戲」：刪掉舊存檔，全部金屬鎖住，從第一關開始（第一關開頭會自動存檔）
    public static void NewGame(string firstScene, PlayerCharacter.Gender gender)
    {
        Delete();
        Session = null;
        PlayerCharacter.Current = gender;
        CarryTo(firstScene, SaveData.NewGame(firstScene, gender));
        SceneManager.LoadScene(firstScene);
    }

    /// 主選單「繼續」：回到存檔那一關的開頭；沒有存檔時回傳 false
    public static bool Continue()
    {
        var d = Read();
        if (d == null) return false;
        Session = null;
        CarryTo(d.scene, d);
        SceneManager.LoadScene(d.scene);
        return true;
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Save/Delete Save File")]
    static void DeleteFromMenu()
    {
        Delete();
        Debug.Log("[SaveSystem] 存檔已刪除");
    }

    [UnityEditor.MenuItem("Tools/Save/Show Save File")]
    static void ShowFromMenu()
    {
        if (HasSave) UnityEditor.EditorUtility.RevealInFinder(FilePath);
        else Debug.Log($"[SaveSystem] 還沒有存檔（位置：{FilePath}）");
    }
#endif
}
