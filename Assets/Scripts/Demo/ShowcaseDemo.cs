using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 進度展示場景（ShowcaseDemo）的控制器。沒有任何說明 UI。場景分成三個區域，用 F1~F3 直接傳送過去：
///   1 音效　2 對話　3 懷疑值
/// 其他按鍵：Esc 暫停 / 繼續（單純停住時間，不顯示畫面）、R 重置目前這一區（重新載入場景並回到這一區）、G 無敵開關、T 敵人頭上的懷疑值標籤開關。
/// 展示用的設定都在這裡，不會影響正式關卡：無限金屬（PlayerMetalInventory.Infinite）、預設無敵。
/// </summary>
public class ShowcaseDemo : MonoBehaviour
{
    [Tooltip("每一區的傳送點（玩家出現的位置，面向 +Z）。")]
    public Transform[] StationPoints;

    [Header("展示設定")]
    public bool InfiniteMetals = true;
    public bool GodMode = true;
    public bool ShowSuspicionLabels = true;

    // 死亡 / 按 R 重新載入場景後，回到重載前所在的那一區。
    private static int resumeStation = -1;

    private PlayerHealth health;
    private PlayerMetalInventory inventory;
    private Rigidbody body;
    private int current;
    private float nextScan;

    // 暫停：只把時間停住（Time.timeScale = 0），不顯示任何畫面。
    private bool paused;
    private float desiredScale = 1f, desiredFixed = .02f;
    private TMP_FontAsset font;

    [Tooltip("敵人在玩家走進這個距離（公尺）之前完全不動、也不偵測（AI 與感知元件關閉）。展示用：不會還沒走到那一區敵人就先看到你、靠過來。")]
    public float ActivateRange = 24f;

    private class Dormant
    {
        public Transform Root;
        public Behaviour[] Parts;
        /// <summary>這個敵人屬於哪一站（以位置判斷）。只有玩家目前所在的那一站的敵人才會啟動。</summary>
        public int Station;
    }

    private readonly List<Dormant> dormant = new List<Dormant>();
    private readonly List<Label> labels = new List<Label>();

    private class Label
    {
        public EnemySuspicion Suspicion;
        public Enemy Enemy;
        public EnemyAmbush Ambush;
        public TextMeshPro Text;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        resumeStation = -1;
    }

    private void Start()
    {
        font = Resources.Load<TMP_FontAsset>("Fonts/DialogueFont");
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player)
        {
            health = player.GetComponent<PlayerHealth>();
            inventory = player.GetComponent<PlayerMetalInventory>();
            body = player.GetComponent<Rigidbody>();
        }

        if (inventory)
        {
            inventory.Infinite = InfiniteMetals;
            // 所有金屬都解鎖；要不要燃燒由展示者自己用金屬輪盤選（跟正式關卡一樣）。
            foreach (var reserve in inventory.Metals)
            {
                if (reserve != null)
                {
                    reserve.IsUnlocked = true;
                    reserve.CurrentAmount = reserve.MaxAmount;
                }
            }
        }

        FreezeEnemies();
        if (resumeStation >= 0)
        {
            Teleport(resumeStation);
        }

        current = Mathf.Max(0, resumeStation);
    }

    /// <summary>
    /// 把場景裡有 AI 的敵人先「凍結」：關掉 AI 與感知元件，玩家走近才打開（ActivateRange）。
    /// 假人（AI 本來就關掉）、埋伏者（自己的觸發邏輯）不受影響。
    /// </summary>
    private void FreezeEnemies()
    {
        foreach (var enemy in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            var parts = new List<Behaviour>();
            foreach (Behaviour candidate in new Behaviour[]
                     {
                         enemy.GetComponent<TestEnemy>(), enemy.GetComponent<EnemyShooter>(),
                         enemy.GetComponent<EnemySuspicion>(), enemy.GetComponent<EnemySenses>()
                     })
            {
                if (candidate && candidate.enabled)
                {
                    parts.Add(candidate);
                }
            }

            // 沒有 TestEnemy / EnemyShooter 在跑的（假人、蹲伏中的埋伏者）不凍結。
            var ai = enemy.GetComponent<TestEnemy>();
            var shooter = enemy.GetComponent<EnemyShooter>();
            if (parts.Count == 0 || !((ai && ai.enabled) || (shooter && shooter.enabled)))
            {
                continue;
            }

            foreach (var part in parts)
            {
                part.enabled = false;
            }

            dormant.Add(new Dormant { Root = enemy.transform, Parts = parts.ToArray(), Station = StationOf(enemy.transform.position.z) });
        }
    }

    /// <summary>位置（Z）屬於哪一站：最後一個「起點 - 5 公尺」不超過這個 Z 的傳送點。</summary>
    private int StationOf(float z)
    {
        int found = 0;
        for (int i = 0; StationPoints != null && i < StationPoints.Length; i++)
        {
            if (StationPoints[i] && z >= StationPoints[i].position.z - 5f)
            {
                found = i;
            }
        }

        return found;
    }

    private void WakeNearbyEnemies()
    {
        if (!health || dormant.Count == 0)
        {
            return;
        }

        Vector3 p = health.transform.position;
        for (int i = dormant.Count - 1; i >= 0; i--)
        {
            var d = dormant[i];
            if (!d.Root)
            {
                dormant.RemoveAt(i);
                continue;
            }

            // 別站的敵人一律不啟動：F4 傳送點離視覺站的巡邏守衛只有 10 公尺，不能讓他跑出來。
            Vector3 delta = d.Root.position - p;
            delta.y = 0;
            if (d.Station != current || delta.magnitude > ActivateRange)
            {
                continue;
            }

            foreach (var part in d.Parts)
            {
                if (part)
                {
                    part.enabled = true;
                }
            }

            dormant.RemoveAt(i);
        }
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            // 傳送鍵用 F1~F3：數字鍵 1~8 已經是金屬輪盤的快捷鍵（1 Iron、2 Steel、3 Zinc、4 Brass…），不能搶。
            Key[] stationKeys = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6 };
            for (int i = 0; i < stationKeys.Length && i < StationPoints.Length; i++)
            {
                if (keyboard[stationKeys[i]].wasPressedThisFrame)
                {
                    // 切站＝重新載入場景再傳送：上一站已經被激怒的敵人不會跟過來，吊燈、藥水、金幣也都回到原位。
                    resumeStation = i;
                    Resume();
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                    return;
                }
            }

            if (keyboard.rKey.wasPressedThisFrame)
            {
                resumeStation = current;
                Resume();
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                TogglePause();
            }

            if (keyboard.gKey.wasPressedThisFrame)
            {
                GodMode = !GodMode;
            }

            if (keyboard.tKey.wasPressedThisFrame)
            {
                ShowSuspicionLabels = !ShowSuspicionLabels;
            }
        }

        if (GodMode && health && !health.IsDead && health.CurrentHealth < health.MaxHealth)
        {
            health.Heal(health.MaxHealth);
        }

        TrackStation();
        WakeNearbyEnemies();
        UpdateLabels();
    }

    // ------------------------------------------------------------------ pause

    /// <summary>
    /// 暫停期間：瞄準的慢動作、金屬輪盤都會自己改 Time.timeScale，所以每幀把它壓回 0，
    /// 同時記下它們「想要的」時間倍率，繼續時還原成那個值（不是暫停前的舊值，免得暫停中放開瞄準後卡在慢動作）。
    /// </summary>
    private void LateUpdate()
    {
        if (!paused)
        {
            return;
        }

        if (Time.timeScale != 0f)
        {
            desiredScale = Time.timeScale;
            desiredFixed = Time.fixedDeltaTime;
            Time.timeScale = 0f;
        }
    }

    public void TogglePause()
    {
        if (paused)
        {
            Resume();
            return;
        }

        paused = true;
        desiredScale = Time.timeScale;
        desiredFixed = Time.fixedDeltaTime;
        Time.timeScale = 0f;
    }

    private void Resume()
    {
        if (!paused)
        {
            return;
        }

        paused = false;
        Time.timeScale = desiredScale;
        Time.fixedDeltaTime = desiredFixed;
    }

    private void OnDestroy()
    {
        Resume();
    }

    // ------------------------------------------------------------------ stations

    private void Teleport(int index)
    {
        if (!health || index < 0 || index >= StationPoints.Length || !StationPoints[index])
        {
            return;
        }

        Vector3 target = StationPoints[index].position;
        if (body)
        {
            body.linearVelocity = Vector3.zero;
            body.position = target;
        }

        health.transform.position = target;
        health.transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        current = index;
        resumeStation = index;
    }

    /// <summary>依玩家的 Z 位置判斷目前在哪一區（自己走過去也會更新，R 重置才會回到正確的區）。</summary>
    private void TrackStation()
    {
        if (!health || StationPoints == null)
        {
            return;
        }

        float z = health.transform.position.z;
        int found = 0;
        for (int i = 0; i < StationPoints.Length; i++)
        {
            if (StationPoints[i] && z >= StationPoints[i].position.z - 5f)
            {
                found = i;
            }
        }

        current = found;
        resumeStation = found;
    }

    // ------------------------------------------------------------------ suspicion labels

    private void UpdateLabels()
    {
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 2f;
            ScanEnemies();
        }

        var cam = Camera.main;
        for (int i = labels.Count - 1; i >= 0; i--)
        {
            var label = labels[i];
            if (!label.Enemy || !label.Text)
            {
                if (label.Text)
                {
                    Destroy(label.Text.gameObject);
                }

                labels.RemoveAt(i);
                continue;
            }

            bool visible = ShowSuspicionLabels && !label.Enemy.IsDead;
            if (label.Text.gameObject.activeSelf != visible)
            {
                label.Text.gameObject.SetActive(visible);
            }

            if (!visible)
            {
                continue;
            }

            var t = label.Text.transform;
            t.position = label.Enemy.TargetPoint + Vector3.up * 1.15f;
            if (cam)
            {
                t.rotation = Quaternion.LookRotation(t.position - cam.transform.position);
            }

            float level = label.Suspicion.Level;
            string state;
            Color color;
            if (label.Ambush && !label.Ambush.IsAwake)
            {
                state = "埋伏中";
                color = new Color(.6f, .7f, 1f);
            }
            else if (label.Suspicion.IsAggressive)
            {
                state = "攻擊！";
                color = new Color(1f, .3f, .25f);
            }
            else if (label.Suspicion.IsInvestigating)
            {
                state = "調查中";
                color = new Color(1f, .8f, .25f);
            }
            else
            {
                state = "平靜";
                color = new Color(.7f, 1f, .7f);
            }

            label.Text.color = color;
            label.Text.text = $"懷疑值 {level:0}\n{state}";
        }
    }

    private void ScanEnemies()
    {
        var known = new HashSet<EnemySuspicion>();
        foreach (var l in labels)
        {
            known.Add(l.Suspicion);
        }

        foreach (var suspicion in FindObjectsByType<EnemySuspicion>(FindObjectsSortMode.None))
        {
            var enemy = suspicion.GetComponent<Enemy>();
            // 假人（AI 關掉、懷疑值元件停用）不需要標籤。
            if (known.Contains(suspicion) || !enemy || !suspicion.isActiveAndEnabled)
            {
                continue;
            }

            var go = new GameObject("Suspicion Label");
            var text = go.AddComponent<TextMeshPro>();
            if (font)
            {
                text.font = font;
            }

            text.fontSize = 3.2f;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.outlineWidth = .25f;
            text.outlineColor = new Color32(0, 0, 0, 230);
            text.rectTransform.sizeDelta = new Vector2(8, 2);
            labels.Add(new Label { Suspicion = suspicion, Enemy = enemy, Ambush = suspicion.GetComponent<EnemyAmbush>(), Text = text });
        }
    }
}
