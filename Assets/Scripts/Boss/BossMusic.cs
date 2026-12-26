using UnityEngine;

/// 
/// Boss 戰背景音樂：兩段（一階段 / 二階段）循環播放，階段切換時交叉淡入淡出，Boss 死亡時淡出。
/// 音樂檔放在 Resources/Bgm/（Boss_Phase1.ogg、Boss_Phase2.ogg），缺檔時安靜略過。
/// 掛在場景裡的暫時物件上，換場景或死亡重載時會跟著消失，下一次 Start 會重新建立。
///   BossMusic.Begin()          進場：一階段曲目淡入
///   BossMusic.EnterPhase2()    二階段：交叉淡入二階段曲目
///   BossMusic.Stop()           Boss 死亡：淡出
/// 
public class BossMusic : MonoBehaviour
{
    /// 音樂基準音量（再乘上 MasterVolume.Other 與全域音量）。
    public const float BaseVolume = .8f;
    public const float FadeInSeconds = 2.5f;
    public const float CrossfadeSeconds = 1.8f;
    public const float FadeOutSeconds = 3f;

    private static BossMusic instance;
    public static bool IsActive => instance && (instance.target1 > 0f || instance.target2 > 0f);

    private AudioSource phase1, phase2;
    private float target1, target2;
    private float fadeSeconds = FadeInSeconds;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    public static void Begin()
    {
        var m = Get();
        if (m)
        {
            m.Set(1f, 0f, FadeInSeconds);
        }
    }

    public static void EnterPhase2()
    {
        var m = Get();
        if (m)
        {
            m.Set(0f, 1f, CrossfadeSeconds);
        }
    }

    public static void Stop()
    {
        if (instance)
        {
            instance.Set(0f, 0f, FadeOutSeconds);
        }
    }

    private static BossMusic Get()
    {
        if (!Application.isPlaying)
        {
            return null;
        }

        if (!instance)
        {
            var go = new GameObject("Boss Music");
            instance = go.AddComponent<BossMusic>();
            instance.phase1 = MakeSource(go.transform, "Phase1");
            instance.phase2 = MakeSource(go.transform, "Phase2");
        }

        return instance;
    }

    private static AudioSource MakeSource(Transform parent, string clipName)
    {
        var child = new GameObject(clipName);
        child.transform.SetParent(parent, false);
        var source = child.AddComponent<AudioSource>();
        source.clip = Resources.Load<AudioClip>("Bgm/Boss_" + clipName);
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0f;
        return source;
    }

    private void Set(float level1, float level2, float seconds)
    {
        target1 = level1;
        target2 = level2;
        fadeSeconds = Mathf.Max(.05f, seconds);
        // 要出聲的那一軌還沒在播就從頭開始；二階段曲目從頭播，聽起來像新的一段。
        StartIfNeeded(phase1, level1);
        StartIfNeeded(phase2, level2);
    }

    private static void StartIfNeeded(AudioSource source, float level)
    {
        if (level > 0f && source.clip && !source.isPlaying)
        {
            source.Play();
        }
    }

    private void Update()
    {
        Fade(phase1, target1);
        Fade(phase2, target2);
    }

    private void Fade(AudioSource source, float level)
    {
        float goal = level * BaseVolume * MasterVolume.Other;
        // 用不受 timeScale 影響的時間（戰吼、死亡演出可能有慢動作）；每秒移動 BaseVolume / fadeSeconds。
        source.volume = Mathf.MoveTowards(source.volume, goal, Time.unscaledDeltaTime * BaseVolume * MasterVolume.Other / fadeSeconds);
        if (source.isPlaying && source.volume <= 0f && level <= 0f)
        {
            source.Stop();
        }
    }
}
