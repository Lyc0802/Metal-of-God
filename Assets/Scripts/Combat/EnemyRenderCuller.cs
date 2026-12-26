using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// 
/// 遠距離敵人不繪製。城堡裡沒有遮擋剔除（場景物件都不是 Static），攝影機朝長走廊看過去時，
/// 視錐內所有敵人（每個約 2 萬～4 萬面、幾十個蒙皮網格）全都會被送去繪製，佔了整個場景可見面數的八成。
/// 這裡每 0.25 秒檢查一次：離攝影機太遠就把該敵人的 Renderer 關掉，走近再打開。
/// 只動 Renderer：AI、碰撞、動畫、聲音完全不受影響（敵人在遠處照樣會看到你、追你）。
/// 不需要在場景裡放任何東西，遊戲啟動時會自己建立；Boss 不會被隱藏。
/// 
public class EnemyRenderCuller : MonoBehaviour
{
    [Tooltip("超過這個距離（公尺）就不繪製。要比敵人的偵測 / 射擊距離（最遠約 26）大。")]
    public float HideDistance = 48f;
    [Tooltip("回到這個距離以內才重新繪製（比 HideDistance 小，避免在邊界來回閃爍）。")]
    public float ShowDistance = 42f;
    public float Interval = .25f;
    public float RescanInterval = 2f;

    private class Entry
    {
        public Enemy Enemy;
        public Renderer[] Renderers;
        public readonly List<Renderer> Hidden = new List<Renderer>();
    }

    private static EnemyRenderCuller instance;
    private readonly List<Entry> entries = new List<Entry>();
    private readonly HashSet<Enemy> known = new HashSet<Enemy>();
    private float nextCheck, nextScan;
    private Transform viewer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance)
        {
            return;
        }

        var go = new GameObject("Enemy Render Culler");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<EnemyRenderCuller>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        entries.Clear();
        known.Clear();
        viewer = null;
        nextScan = 0;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextCheck)
        {
            return;
        }

        nextCheck = Time.unscaledTime + Interval;
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + RescanInterval;
            Scan();
        }

        if (!viewer)
        {
            var cam = Camera.main;
            viewer = cam ? cam.transform : null;
            if (!viewer)
            {
                return;
            }
        }

        Vector3 eye = viewer.position;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            var e = entries[i];
            if (!e.Enemy)
            {
                entries.RemoveAt(i);
                continue;
            }

            float distance = Vector3.Distance(eye, e.Enemy.transform.position);
            if (e.Hidden.Count == 0)
            {
                if (distance > HideDistance)
                {
                    Hide(e);
                }
            }
            else if (distance < ShowDistance)
            {
                Show(e);
            }
        }
    }

    private void Scan()
    {
        foreach (var enemy in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            // Boss 又大又重要，一直繪製；已經登記過的不重複。
            if (known.Contains(enemy) || enemy.GetComponent<SteelInquisitorBoss>() || enemy.GetComponent<KingBoss>())
            {
                continue;
            }

            known.Add(enemy);
            entries.Add(new Entry { Enemy = enemy, Renderers = enemy.GetComponentsInChildren<Renderer>(true) });
        }
    }

    private static void Hide(Entry e)
    {
        foreach (var r in e.Renderers)
        {
            // 只關「目前開著的」，並記起來；之後只還原自己關掉的，不去動別的腳本自己關掉的 Renderer。
            if (r && r.enabled)
            {
                r.enabled = false;
                e.Hidden.Add(r);
            }
        }
    }

    private static void Show(Entry e)
    {
        foreach (var r in e.Hidden)
        {
            if (r)
            {
                r.enabled = true;
            }
        }

        e.Hidden.Clear();
    }
}
