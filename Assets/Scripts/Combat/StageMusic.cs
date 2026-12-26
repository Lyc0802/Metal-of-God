using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(AudioSource))]
public sealed class StageMusic : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float volume = .082f;
    static StageMusic instance;

    AudioSource music;
    float resumeAt;
    bool paused;

    void Awake()
    {
        if (instance && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.activeSceneChanged += OnSceneChanged;
        music = GetComponent<AudioSource>();
        music.volume = 0f;
        music.Play();
    }

    void OnSceneChanged(Scene previous, Scene next)
    {
        switch (next.name)
        {
            case "MainMenu":
                resumeAt = 0f;
                return;
            case "Stage_1":
            case "Stage_2":
            case "CastleEntrance":
            case "BossArena":
            case "FinalStage":
            case "GameComplete":
                return;
        }
        music.Stop();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (instance != this) return;
        SceneManager.activeSceneChanged -= OnSceneChanged;
        instance = null;
    }

    void Update()
    {
        float now = Time.unscaledTime;
        if (BossMusic.IsActive)
            resumeAt = now + BossMusic.FadeOutSeconds;

        bool quiet = now < resumeAt;
        if (!quiet && paused)
        {
            music.UnPause();
            paused = false;
        }
        float level = volume * MasterVolume.Other;
        music.volume = Mathf.MoveTowards(music.volume, quiet ? 0f : level,
            Mathf.Max(level, music.volume) * Time.unscaledDeltaTime / (quiet ? .65f : 2.5f));
        if (quiet && !paused && music.volume <= 0f)
        {
            music.Pause();
            paused = true;
        }
    }

}
