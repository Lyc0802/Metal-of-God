using UnityEngine;

/// <summary>
/// 全域音量。遊戲啟動時把 AudioListener.volume 設成 Scale，所有音效（含玩家揮砍、UI、敵人、Boss）一起變小。
/// 想再調整整體音量只要改 Scale。
/// </summary>
public static class MasterVolume
{
    public const float Scale = .5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        AudioListener.volume = Scale;
    }
}
