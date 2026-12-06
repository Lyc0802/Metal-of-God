using UnityEngine;

/// <summary>
/// 全域音量與音效分層。
///   Scale：AudioListener.volume，所有音效一起乘上（含玩家揮砍）。
///   Other：揮砍「以外」的音效額外乘上的比例（命中、金屬碰撞、敵人、Boss、UI、跳躍、鎧甲等），
///          讓玩家揮砍的聲音在混音裡保持最突出，不會被命中聲蓋過。
/// 玩家揮砍（PlayerActionEffects.SwordAudio）是唯一不乘 Other 的音效。
/// 想調整整體音量改 Scale；想調整揮砍與其他音效的差距改 Other。
/// </summary>
public static class MasterVolume
{
    public const float Scale = .5f;
    public const float Other = .5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        AudioListener.volume = Scale;
    }
}
