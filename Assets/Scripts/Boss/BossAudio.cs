using UnityEngine;

/// <summary>
/// Boss 戰專用音效。素材是 Resources/Sfx/Boss_*.wav（小森平音效降調、疊層後做成的重型聲音）。
/// 用法：BossAudio.Play(BossAudio.Kind.JumpSlam, 位置)。
/// 3D 音效（離越遠越小聲），用固定數量的音源輪流播放；同一種音效有最短間隔，避免一堆碎石同時落地變成噪音。
/// 找不到對應的檔案就靜默略過，不會報錯。
/// </summary>
public static class BossAudio
{
    // 順序必須和下面的 Specs 一致。
    public enum Kind
    {
        SpinWindup, SpinSwing, SlashWindup, SlashSwing, StompSlam, JumpLaunch, JumpSlam,
        PhaseRoar, ShoutBlast, HookCast, AxeThrow, AxeStick, DiveFlight, DiveLand,
        Retreat, RetreatLand, PlayerHit, ProjectileHit, Reclaim, Death
    }

    private struct Spec
    {
        public readonly string File;
        public readonly float Volume;       // 這種音效的基準音量
        public readonly float PitchJitter;  // 音調隨機抖動 ±
        public readonly float MinGap;       // 同種音效最短間隔（秒）

        public Spec(string file, float volume, float pitchJitter, float minGap)
        {
            File = file;
            Volume = volume;
            PitchJitter = pitchJitter;
            MinGap = minGap;
        }
    }

    private static readonly Spec[] Specs =
    {
        new Spec("Boss_SpinWindup", .7f, .03f, 0),
        new Spec("Boss_SpinSwing", 1f, .05f, .25f),
        new Spec("Boss_SlashWindup", .7f, .03f, 0),
        new Spec("Boss_SlashSwing", 1f, .05f, 0),
        new Spec("Boss_StompSlam", 1f, .04f, 0),
        new Spec("Boss_JumpLaunch", .8f, .04f, 0),
        new Spec("Boss_JumpSlam", 1f, .03f, 0),
        new Spec("Boss_PhaseRoar", 1f, 0f, 0),
        new Spec("Boss_ShoutBlast", 1f, 0f, 0),
        new Spec("Boss_HookCast", .8f, .04f, 0),
        new Spec("Boss_AxeThrow", .9f, .04f, 0),
        new Spec("Boss_AxeStick", 1f, .04f, 0),
        new Spec("Boss_DiveFlight", .9f, .03f, 0),
        new Spec("Boss_DiveLand", 1f, .04f, 0),
        new Spec("Boss_Retreat", .7f, .05f, 0),
        new Spec("Boss_RetreatLand", .9f, .05f, 0),
        new Spec("Boss_PlayerHit", .9f, .06f, .05f),
        new Spec("Boss_ProjectileHit", .55f, .12f, .12f),
        new Spec("Boss_Reclaim", .7f, .04f, .15f),
        new Spec("Boss_Death", 1f, 0f, 0),
    };

    private const int PoolSize = 12;
    private static AudioClip[] clips;
    private static float[] lastPlayed;
    private static AudioSource[] pool;
    private static int next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        clips = null;
        lastPlayed = null;
        pool = null;
        next = 0;
    }

    public static void Play(Kind kind, Vector3 position, float volume = 1f)
    {
        if (!Application.isPlaying || volume <= 0)
        {
            return;
        }

        Ensure();
        int i = (int)kind;
        var clip = clips[i];
        if (!clip)
        {
            return;
        }

        var spec = Specs[i];
        if (Time.unscaledTime - lastPlayed[i] < spec.MinGap)
        {
            return;
        }

        lastPlayed[i] = Time.unscaledTime;
        var source = pool[next];
        next = (next + 1) % PoolSize;
        source.transform.position = position;
        source.pitch = 1f + Random.Range(-spec.PitchJitter, spec.PitchJitter);
        source.volume = Mathf.Clamp01(spec.Volume * volume * MasterVolume.Other);
        source.clip = clip;
        source.Play();
    }

    private static void Ensure()
    {
        if (clips == null)
        {
            clips = new AudioClip[Specs.Length];
            lastPlayed = new float[Specs.Length];
            for (int i = 0; i < Specs.Length; i++)
            {
                clips[i] = Resources.Load<AudioClip>("Sfx/" + Specs[i].File);
                lastPlayed[i] = -10f;
            }
        }

        // 換場景後音源會跟著被銷毀，要重建。
        if (pool == null || !pool[0])
        {
            var root = new GameObject("Boss Audio");
            pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var child = new GameObject("Source " + i);
                child.transform.SetParent(root.transform, false);
                var source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 10f;
                source.maxDistance = 90f;
                source.dopplerLevel = 0f;
                pool[i] = source;
            }

            next = 0;
        }
    }
}
