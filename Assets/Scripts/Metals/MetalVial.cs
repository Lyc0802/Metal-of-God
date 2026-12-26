using UnityEngine;
using UnityEngine.Serialization;

/// 
/// 金屬藥水／酒瓶：玩家碰到就補充指定金屬的存量（還沒解鎖的會先解鎖），然後消失。
///   關卡開頭的酒瓶：第 1 關 Iron、Steel；第 2 關 Zinc、Brass；第 3 關 Tin、Pewter；第 4 關 Copper、Bronze
///   關卡中的補給（例如第 3 關探索撿到的 Iron／Steel／Zinc／Brass）也用同一個元件
/// 酒瓶本身不存檔：撿了之後死掉會回到關卡開頭（還沒撿的狀態），酒瓶也會重新出現。
/// respawnDelay > 0：撿走後過這麼多秒，酒瓶會在原地重新出現，可以再撿一次（避免金屬用完卡關）。
///
/// 用法 A（有藥水模型）：把這個元件掛在藥水 prefab 的最上層物件，存成 prefab 後直接拖進場景。
/// 用法 B（沒有模型）：GameObject ▸ Create Empty，掛上這個元件（會自動加 Sphere Collider 並設成 Trigger），選好金屬。
///   - 物件底下沒有任何模型時，進遊戲會自動做一個簡易酒瓶：
///     瓶身是這幾種金屬顏色的發光液體（兩種金屬就上下各半）、瓶頸、木塞，外加一點光暈
///   - 之後有酒瓶模型時，把模型放成這個物件的子物件即可，就不會再產生簡易酒瓶
/// 
[RequireComponent(typeof(SphereCollider))]
public class MetalVial : MonoBehaviour
{
    public MetalType[] metals = { MetalType.Iron, MetalType.Steel };
    public enum RefillMode
    {
        [Tooltip("補到至少 amount（已經比較多就不變）")] FillTo,
        [Tooltip("增加 amount（超過容量的部分不算）")] Add,
    }
    [Tooltip("FillTo：補到容量的 amount；Add：增加容量的 amount")]
    public RefillMode mode = RefillMode.FillTo;
    [Tooltip("佔容量的比例（1 = 一整瓶）")]
    [FormerlySerializedAs("fill")]
    [Range(0, 1)] public float amount = 1f;
    [Tooltip("每秒自轉幾度，0 = 不轉")]
    public float spinSpeed = 45f;
    [Tooltip("上下浮動的幅度（公尺），0 = 不動")]
    public float bobHeight = 0.08f;
    [Tooltip("物件底下沒有模型時，自動產生簡易酒瓶")]
    public bool buildPlaceholder = true;
    [Tooltip("簡易酒瓶的高度（公尺）")]
    public float placeholderHeight = 0.45f;
    [Tooltip("撿走後幾秒重新出現（可以再撿一次）；0 = 不重新出現，撿了就消失")]
    [Min(0)] public float respawnDelay = 0f;
    [Tooltip("重新出現時從小變大的時間（秒）")]
    [Min(0)] public float respawnPopTime = 0.3f;

    Transform visual;
    Vector3 visualBase;

    void Reset()
    {
        var col = GetComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.6f;
        col.center = new Vector3(0f, 0.5f, 0f);
    }

    void Start()
    {
        if (buildPlaceholder && GetComponentsInChildren<Renderer>(true).Length == 0) BuildPlaceholder();
        // 自轉、浮動：有子物件就只動模型（子物件），觸發範圍不跟著動；模型就在這個物件上時，整個物件一起動
        visual = transform.childCount > 0 ? transform.GetChild(0) : transform;
        visualBase = visual.localPosition;
    }

    void Update()
    {
        if (!visual) return;
        if (spinSpeed != 0f) visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        if (bobHeight != 0f) visual.localPosition = visualBase + Vector3.up * (bobHeight * Mathf.Sin(Time.time * 2f));
    }

    bool taken;

    void OnTriggerEnter(Collider other)
    {
        // 玩家身上有很多個 Collider，每一個進入觸發範圍都會呼叫一次；SetActive(false) 擋不住同一幀已排隊的呼叫，
        // 沒有這個旗標的話，一瓶藥水會被撿 10 幾次（Add 模式會重複加量、撿取音效也疊 10 幾層）。
        if (taken) return;
        var inv = other.GetComponentInParent<PlayerMetalInventory>();
        if (!inv || !other.GetComponentInParent<PlayerHealth>()) return;   // 只有玩家能撿（敵人沒有 PlayerHealth）

        taken = true;
        if (System.Array.IndexOf(metals, MetalType.All) >= 0)
        {
            foreach (var reserve in inv.Metals)
                if (reserve != null && MetalAbilitySignals.IsRealMetal(reserve.Type))
                    Refill(inv, reserve.Type);
        }
        else
            foreach (var m in metals) Refill(inv, m);
        SoundFx.Play(SoundFx.Kind.Pickup);
        Debug.Log($"[MetalVial] 解鎖：{string.Join(", ", metals)}");
        if (respawnDelay > 0f) StartCoroutine(Respawn());
        else gameObject.SetActive(false);
    }

    /// 撿走後先藏起來（不能停用整個物件，否則協程會停），等 respawnDelay 秒後在原地重新出現
    System.Collections.IEnumerator Respawn()
    {
        SetShown(false);
        yield return new WaitForSeconds(respawnDelay);

        // 重新出現：模型從 0 放大回原本的大小
        var target = visual ? visual : transform;
        Vector3 fullScale = target.localScale;
        target.localScale = Vector3.zero;
        SetShown(true);
        taken = false;
        for (float t = 0f; t < respawnPopTime; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / respawnPopTime, 3f);      // 先快後慢
            target.localScale = fullScale * k;
            yield return null;
        }
        target.localScale = fullScale;
    }

    /// 顯示／隱藏酒瓶：模型、光暈、觸發範圍一起開關（物件本身保持啟用）
    void SetShown(bool shown)
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = shown;
        foreach (var l in GetComponentsInChildren<Light>(true)) l.enabled = shown;
        GetComponent<SphereCollider>().enabled = shown;
    }

    void Refill(PlayerMetalInventory inv, MetalType metal)
    {
        var reserve = inv.Get(metal);
        if (reserve == null) return;
        if (mode == RefillMode.FillTo) inv.Unlock(metal, amount);
        else
        {
            inv.Unlock(metal, 0f);
            inv.Add(metal, amount * reserve.MaxAmount);
        }
    }

    void OnDrawGizmos()
    {
        var col = GetComponent<SphereCollider>();
        if (!col) return;
        Gizmos.color = new Color(1f, 0.75f, 0.3f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireSphere(col.center, col.radius);
    }

    // ------------------------------------------------------------------
    // 簡易酒瓶（沒有模型時用）
    // ------------------------------------------------------------------

    /// MetalType → 輪盤上的金屬顏色（MetalInfo.Colors 是照輪盤順序排的）
    static Color ColorOf(MetalType type)
    {
        for (int i = 0; i < MetalInfo.Count; i++)
            if (MetalReserves.ToGame[i] == type) return MetalInfo.Colors[i];
        return Color.white;
    }

    void BuildPlaceholder()
    {
        float h = placeholderHeight;
        var root = new GameObject("Vial (placeholder)").transform;
        root.SetParent(transform, false);
        root.localPosition = new Vector3(0f, 0.35f, 0f);

        // 瓶身：每種金屬一段發光液體，由下往上疊
        int n = Mathf.Max(1, metals.Length);
        float bodyH = h * 0.62f, bodyR = h * 0.22f;
        for (int i = 0; i < n; i++)
        {
            var col = metals.Length > 0 ? ColorOf(metals[i]) : Color.white;
            float segH = bodyH / n;
            Part(root, PrimitiveType.Cylinder, $"Liquid {i}",
                 new Vector3(0f, segH * (i + 0.5f), 0f), new Vector3(bodyR * 2f, segH * 0.5f, bodyR * 2f),
                 Glow(col));
        }
        // 瓶底、瓶肩：深色玻璃
        var glass = Lit(new Color(0.12f, 0.14f, 0.16f), 0.9f);
        Part(root, PrimitiveType.Cylinder, "Base", new Vector3(0f, -0.01f, 0f),
             new Vector3(bodyR * 2.15f, 0.015f, bodyR * 2.15f), glass);
        Part(root, PrimitiveType.Sphere, "Shoulder", new Vector3(0f, bodyH, 0f),
             new Vector3(bodyR * 2.05f, bodyR * 1.1f, bodyR * 2.05f), glass);
        // 瓶頸、木塞
        Part(root, PrimitiveType.Cylinder, "Neck", new Vector3(0f, bodyH + h * 0.14f, 0f),
             new Vector3(bodyR * 0.8f, h * 0.1f, bodyR * 0.8f), glass);
        Part(root, PrimitiveType.Cylinder, "Cork", new Vector3(0f, bodyH + h * 0.27f, 0f),
             new Vector3(bodyR * 0.85f, h * 0.05f, bodyR * 0.85f), Lit(new Color(0.45f, 0.3f, 0.18f), 0.2f));

        // 光暈：小範圍的點光源，顏色取各金屬的平均
        var avg = Color.black;
        foreach (var m in metals) avg += ColorOf(m);
        avg = metals.Length > 0 ? avg / metals.Length : Color.white;
        var light = new GameObject("Glow").AddComponent<Light>();
        light.transform.SetParent(root, false);
        light.transform.localPosition = new Vector3(0f, bodyH * 0.5f, 0f);
        light.type = LightType.Point;
        light.color = avg;
        light.range = 2.5f;
        light.intensity = 2f;
        light.shadows = LightShadows.None;
    }

    static void Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Destroy(go.GetComponent<Collider>());          // 只要外觀；觸發範圍用本體的 Sphere Collider
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static Material Lit(Color color, float smoothness)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        return m;
    }

    static Material Glow(Color color)
    {
        var m = Lit(color * 0.6f, 0.95f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", color * 1.6f);
        return m;
    }
}