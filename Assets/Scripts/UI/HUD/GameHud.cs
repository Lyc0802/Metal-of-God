using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// 遊玩時的 HUD：
///   左下角（角色）
///   - 圓形頭像：依玩家選的角色（PlayerCharacter.Current）顯示男版或女版；
///     圖片在 MetalWheelSetup 指定，沒有指定時讀 Resources/HUD/Portrait_Male、Portrait_Female
///   - 頭像左側的半圓：玩家血量，由下往上填滿；受傷閃白並震動，補血閃綠，低血量閃爍
///   - 頭像右上方：小金屬輪盤，稍微蓋住頭像的右上角
///     = 中鍵輪盤同一套 3D 輪盤（WheelConstruction 的 hud 模式：畫到 RenderTexture 再放進 UI，才能疊在頭像上面）
///   右上角
///   - 圓形小地圖（和頭像一樣大）：一台由上往下拍的正交攝影機 → RenderTexture → 圓形遮罩裁切
///     地圖跟著「視角攝影機」的水平方向旋轉，地圖上方 = 鏡頭前方（按 W 走的方向）
///   - 小地圖標記：敵人（紅）、燒鐵 / 鋼時的金屬物件（藍）、燒鋅 / 黃銅時敵人身上的情緒（橘）
/// 受傷時的全螢幕紅暈由原本的 DamageVignette 負責，這裡不重複做。
/// 由 MetalWheelSetup 在建立中鍵輪盤時一起建立（同一個 Canvas、同一份 MetalReserves）。
/// </summary>
public class GameHud : MonoBehaviour
{
    // 版面（單位：參考解析度 1920x1080 的 UI 像素）
    // 左下角：頭像、血量、小輪盤（相對於螢幕左下角）
    static readonly Vector2 PortraitCenter = new Vector2(190f, 150f);
    const float PortraitRadius = 92f;
    const float HpWidth = 14f, HpGap = 7f;                     // 血量半圓的寬度、和頭像之間的空隙
    const float HpStart = 270f, HpSweep = -180f;               // 從正下方（270°）順時針經過左邊到正上方（90°）
    const float WheelRadius = 72f;
    const float WheelOverlap = 28f;                            // 小輪盤蓋住頭像多少（沿 45° 方向，UI 像素）
    // 右上角：小地圖（相對於螢幕右上角），和頭像一樣大
    const float MapRadius = PortraitRadius;
    const float MapMargin = 60f;                               // 地圖的圓離螢幕上緣、右緣的距離
    static readonly Vector2 MapCenter = new Vector2(-(MapRadius + MapMargin), -(MapRadius + MapMargin));

    static float HpRadius => PortraitRadius + HpGap + HpWidth / 2f;
    /// 小輪盤的圓心：在頭像右上 45° 方向，兩個圓重疊 WheelOverlap
    static Vector2 WheelCenter
    {
        get
        {
            float wheelOuter = WheelRadius * 1.12f;            // 含底座（MetalWheelSkin.backgroundRadius 的預設值）
            return PortraitCenter + MetalInfo.Direction(45f) * (PortraitRadius + wheelOuter - WheelOverlap);
        }
    }

    // 小地圖
    const float MapViewHeight = 4f;      // 攝影機放在玩家上方幾公尺：再上面的屋頂、天花板不會拍到
    const float MapFar = 60f;            // 往下最多拍幾公尺
    float baseMapSize = 20f;             // 拍攝範圍（半徑，公尺）

    Transform player;
    MetalReserves reserves;
    PlayerHealth health;
    Texture portraitMale, portraitFemale;
    RawImage portraitImage;
    Camera mapCam;
    RenderTexture mapTexture;

    RectTransform leftCluster, rightCluster, mapRoot;
    CanvasGroup leftGroup, rightGroup;
    RingSectorGraphic hpBar;
    Text hpText;
    UISparks wheelSparks;
    WheelConstruction wheel;
    float shake, flashWhite, flashGreen, lastHealth = -1f;

    // 小地圖標記的物件池：每種顏色一組，用多少拿多少
    readonly Dictionary<Color, List<RingSectorGraphic>> markerPools = new Dictionary<Color, List<RingSectorGraphic>>();
    readonly Dictionary<Color, int> markerUsed = new Dictionary<Color, int>();
    static readonly Color EnemyColor = new Color(1f, 0.25f, 0.25f);
    static readonly Color MetalColor = new Color(0.35f, 0.65f, 1f);
    static readonly Color EmotionColor = new Color(1f, 0.7f, 0.15f);

    public static GameHud Create(Canvas canvas, Transform player, MetalReserves reserves, PlayerHealth health,
                                 Texture portraitMale = null, Texture portraitFemale = null)
    {
        var hud = canvas.gameObject.AddComponent<GameHud>();
        hud.player = player;
        hud.reserves = reserves;
        hud.health = health;
        hud.portraitMale = portraitMale ? portraitMale : Resources.Load<Texture>("HUD/Portrait_Male");
        hud.portraitFemale = portraitFemale ? portraitFemale : Resources.Load<Texture>("HUD/Portrait_Female");
        hud.Build(canvas.transform);
        if (reserves) reserves.Toggled += hud.OnMetalToggled;
        PlayerCharacter.Changed += hud.OnCharacterChanged;
        return hud;
    }

    void OnDestroy()
    {
        if (reserves) reserves.Toggled -= OnMetalToggled;
        PlayerCharacter.Changed -= OnCharacterChanged;
        if (mapCam) Destroy(mapCam.gameObject);
        if (mapTexture) mapTexture.Release();
    }

    void OnMetalToggled(Metal m, bool on)
    {
        if (on && wheel) wheelSparks.Burst(wheel.SectorPoint((int)m), MetalInfo.Colors[(int)m], 16, 150f);
    }

    void Build(Transform canvas)
    {
        // 兩個群組都放在 Canvas 最底層，中鍵輪盤打開時會蓋在它們上面
        rightCluster = NewCluster("HUD_TopRight", canvas, new Vector2(1f, 1f), out rightGroup);
        leftCluster = NewCluster("HUD_BottomLeft", canvas, new Vector2(0f, 0f), out leftGroup);

        BuildMinimap();
        BuildPortraitHealthWheel();
    }

    /// 固定在螢幕某個角落的空群組（anchor = pivot = corner）
    static RectTransform NewCluster(string name, Transform canvas, Vector2 corner, out CanvasGroup group)
    {
        var rt = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        rt.SetParent(canvas, false);
        rt.SetAsFirstSibling();
        rt.anchorMin = rt.anchorMax = rt.pivot = corner;
        rt.sizeDelta = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;
        group = rt.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        return rt;
    }

    // ------------------------------------------------------------------
    // 小地圖
    // ------------------------------------------------------------------
    void BuildMinimap()
    {
        // 1. 由上往下拍的正交攝影機，畫面輸出到 RenderTexture
        mapTexture = new RenderTexture(512, 512, 24) { name = "MinimapRT" };
        mapCam = new GameObject("MinimapCamera").AddComponent<Camera>();
        mapCam.orthographic = true;
        mapCam.orthographicSize = baseMapSize;
        mapCam.targetTexture = mapTexture;
        mapCam.clearFlags = CameraClearFlags.SolidColor;
        mapCam.backgroundColor = new Color(0.1f, 0.12f, 0.1f);
        // 攝影機貼在玩家頭頂上方：屋頂、天花板在攝影機後面拍不到；
        // 而且離地面只有幾公尺，DistanceBlurFogFeature（25 公尺外才起霧）不會把地圖弄糊
        mapCam.nearClipPlane = 0.1f;
        mapCam.farClipPlane = MapFar;
        mapCam.depth = -10;
        int ui = LayerMask.NameToLayer("UI");
        if (ui >= 0) mapCam.cullingMask &= ~(1 << ui);
        var data = mapCam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.antialiasing = AntialiasingMode.None;

        // 2. 圓形遮罩；遮罩本身不顯示
        var maskShape = RingSectorGraphic.Create("MapMask", rightCluster, RingSectorGraphic.Mode.Fill,
                                                 Color.white, 0f, MapRadius, 0f, 360f);
        mapRoot = maskShape.rectTransform;
        mapRoot.anchoredPosition = MapCenter;
        var mask = maskShape.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        // 3. 把 RenderTexture 貼在遮罩裡，大小 = 直徑，圓心對準玩家
        var raw = new GameObject("MapImage", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<RawImage>();
        raw.transform.SetParent(mapRoot, false);
        raw.texture = mapTexture;
        raw.rectTransform.sizeDelta = new Vector2(MapRadius * 2f, MapRadius * 2f);
        raw.color = new Color(0.85f, 0.95f, 0.85f);      // 稍微偏綠，像地圖
        raw.raycastTarget = false;

        // 4. 外框與玩家箭頭（不放在遮罩裡，才不會被裁掉）
        var border = RingSectorGraphic.Create("MapBorder", rightCluster, RingSectorGraphic.Mode.Outline,
                                              new Color(0.9f, 0.85f, 0.7f, 0.95f), 0f, MapRadius, 0f, 360f);
        border.rectTransform.anchoredPosition = MapCenter;
        border.SetThickness(4f);                                    // 和頭像的框一樣
        var arrow = RingSectorGraphic.Create("PlayerArrow", rightCluster, RingSectorGraphic.Mode.Fill,
                                             Color.white, 0f, 18f, 70f, 40f);   // 70°–110° 的細長扇形 = 朝上的箭頭
        arrow.rectTransform.anchoredPosition = MapCenter;
        var label = NewText(rightCluster, "MAP", 15);
        label.rectTransform.anchoredPosition = MapCenter + new Vector2(0, MapRadius - 18f);   // 圓內側頂端
    }

    // ------------------------------------------------------------------
    // 左下角：頭像 + 血量半圓 + 小輪盤
    // ------------------------------------------------------------------
    void BuildPortraitHealthWheel()
    {
        // 1. 頭像：圓形遮罩裡放頭像圖片，外面一圈框
        var back = RingSectorGraphic.Create("PortraitBack", leftCluster, RingSectorGraphic.Mode.Fill,
                                            new Color(0.08f, 0.07f, 0.08f, 0.85f), 0f, PortraitRadius, 0f, 360f);
        back.rectTransform.anchoredPosition = PortraitCenter;
        var maskShape = RingSectorGraphic.Create("PortraitMask", leftCluster, RingSectorGraphic.Mode.Fill,
                                                 Color.white, 0f, PortraitRadius, 0f, 360f);
        maskShape.rectTransform.anchoredPosition = PortraitCenter;
        maskShape.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        portraitImage = new GameObject("Portrait", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<RawImage>();
        portraitImage.transform.SetParent(maskShape.transform, false);
        portraitImage.raycastTarget = false;
        ApplyPortrait(PlayerCharacter.Current);
        var frame = RingSectorGraphic.Create("PortraitFrame", leftCluster, RingSectorGraphic.Mode.Outline,
                                             new Color(0.9f, 0.85f, 0.7f, 0.95f), 0f, PortraitRadius, 0f, 360f);
        frame.rectTransform.anchoredPosition = PortraitCenter;
        frame.SetThickness(4f);

        // 2. 血量半圓：頭像左側，底（暗紅＝最大血量）+ 實際血量，由下往上
        var track = RingSectorGraphic.Create("HpTrack", leftCluster, RingSectorGraphic.Mode.Fill,
                                             new Color(0.25f, 0.02f, 0.02f, 0.75f), HpRadius - HpWidth / 2, HpRadius + HpWidth / 2, HpStart, HpSweep);
        track.rectTransform.anchoredPosition = PortraitCenter;
        hpBar = RingSectorGraphic.Create("Hp", leftCluster, RingSectorGraphic.Mode.Fill,
                                         new Color(0.9f, 0.12f, 0.12f), HpRadius - HpWidth / 2, HpRadius + HpWidth / 2, HpStart, HpSweep);
        hpBar.rectTransform.anchoredPosition = PortraitCenter;
        hpText = NewText(leftCluster, "", 22);
        hpText.rectTransform.anchoredPosition = PortraitCenter + MetalInfo.Direction(225f) * (HpRadius + 26f);   // 半圓左下方外側

        // 3. 小輪盤：頭像右上方，最後建立 → 畫在頭像上面
        wheel = WheelConstruction.Create(leftCluster, reserves, WheelRadius, hud: true);
        wheel.Rect.anchoredPosition = WheelCenter;
        wheelSparks = UISparks.Create(wheel.transform);
    }

    void OnCharacterChanged(PlayerCharacter.Gender gender) => ApplyPortrait(gender);

    /// 換成男版或女版頭像；那一版沒有圖時改用另一版，兩版都沒有就只留深色圓底
    void ApplyPortrait(PlayerCharacter.Gender gender)
    {
        var tex = gender == PlayerCharacter.Gender.Female ? portraitFemale : portraitMale;
        if (!tex) tex = portraitMale ? portraitMale : portraitFemale;
        if (!tex)
        {
            Debug.LogWarning("[GameHud] 沒有頭像：在 MetalWheelSetup 指定 Hud Portrait Male / Female，" +
                             "或把圖放到 Resources/HUD/Portrait_Male、Portrait_Female");
            portraitImage.enabled = false;
            return;
        }
        portraitImage.enabled = true;
        portraitImage.texture = tex;
        // 以短邊填滿圓：長方形的圖不會被壓扁，多出來的部分被圓形遮罩切掉
        float aspect = tex.height > 0 ? (float)tex.width / tex.height : 1f;
        float d = PortraitRadius * 2f;
        portraitImage.rectTransform.sizeDelta = aspect >= 1f ? new Vector2(d * aspect, d) : new Vector2(d, d / aspect);
    }

    // ------------------------------------------------------------------
    // 每幀更新
    // ------------------------------------------------------------------
    void LateUpdate()
    {
        if (!player) return;
        float dt = Time.unscaledDeltaTime;        // 中鍵輪盤會放慢時間，HUD 動畫不跟著變慢

        UpdateHealth(dt);

        // 中鍵輪盤打開時，HUD 淡出（同一個輪盤放大到畫面中央，角落的小輪盤先收起來）
        float wantAlpha = MetalBurningWheel.WheelOpen ? 0f : 1f;
        leftGroup.alpha = Mathf.MoveTowards(leftGroup.alpha, wantAlpha, dt * 6f);
        rightGroup.alpha = Mathf.MoveTowards(rightGroup.alpha, wantAlpha, dt * 6f);

        UpdateMinimapCamera();
        UpdateMarkers();
    }

    void UpdateHealth(float dt)
    {
        if (!health)
        {
            hpText.text = "";
            return;
        }

        // PlayerHealth 只有受傷事件，補血（例如白鑞）沒有事件 → 直接比較每幀的血量變化
        float current = health.CurrentHealth;
        if (lastHealth >= 0f)
        {
            if (current < lastHealth - 0.01f)
            {
                shake = 0.35f;
                flashWhite = 1f;
                SoundFx.Play(SoundFx.Kind.Hit);
            }
            else if (current > lastHealth + 0.01f) flashGreen = 1f;
        }
        lastHealth = current;

        float fraction = health.MaxHealth > 0f ? Mathf.Clamp01(current / health.MaxHealth) : 0f;
        hpBar.SetShape(hpBar.innerRadius, hpBar.outerRadius, HpStart, HpSweep * fraction);
        flashWhite = Mathf.MoveTowards(flashWhite, 0f, dt * 3f);
        flashGreen = Mathf.MoveTowards(flashGreen, 0f, dt * 2f);
        var hp = new Color(0.9f, 0.12f, 0.12f);
        if (fraction < 0.3f && !health.IsDead)      // 低血量閃爍
            hp = Color.Lerp(hp, Color.white, 0.4f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)));
        hp = Color.Lerp(hp, Color.white, flashWhite);
        hp = Color.Lerp(hp, new Color(0.3f, 1f, 0.4f), flashGreen);
        hpBar.color = hp;
        hpText.text = Mathf.CeilToInt(current).ToString();

        // 受傷震動：整個左下角群組（頭像、血量、小輪盤）隨機位移，越來越小
        shake = Mathf.MoveTowards(shake, 0f, dt);
        leftCluster.anchoredPosition = Random.insideUnitCircle * 14f * shake;
    }

    /// 地圖要轉到哪個方向：用視角攝影機的水平方向（第三人稱時角色會轉向移動方向，跟著角色轉地圖會一直晃）
    float MapYaw()
    {
        var view = Camera.main;
        return view ? view.transform.eulerAngles.y : player.eulerAngles.y;
    }

    void UpdateMinimapCamera()
    {
        float yaw = MapYaw();
        mapCam.transform.position = player.position + Vector3.up * MapViewHeight;
        mapCam.transform.rotation = Quaternion.Euler(90f, yaw, 0f);     // 往下看，畫面上方 = 鏡頭前方
        // 燃燒錫（增強感官）：地圖看得更遠
        float want = reserves && reserves.IsBurning(Metal.Tin) ? baseMapSize * 1.6f : baseMapSize;
        mapCam.orthographicSize = Mathf.Lerp(mapCam.orthographicSize, want, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
    }

    void UpdateMarkers()
    {
        foreach (var k in new List<Color>(markerUsed.Keys)) markerUsed[k] = 0;

        bool seeMetal = reserves && (reserves.IsBurning(Metal.Iron) || reserves.IsBurning(Metal.Steel));
        bool seeEmotion = reserves && (reserves.IsBurning(Metal.Zinc) || reserves.IsBurning(Metal.Brass));
        float yaw = MapYaw();

        foreach (var e in Enemy.ActiveEnemies)
        {
            if (!e || e.IsDead) continue;
            PlaceMarker(e.transform.position, yaw, EnemyColor, 6f);
            if (seeEmotion) PlaceMarker(e.transform.position, yaw, EmotionColor, 3.5f);
        }
        if (seeMetal)
            foreach (var m in MetalDisplayer.ActiveMetals)
                if (m) PlaceMarker(m.transform.position, yaw, MetalColor, 3f);

        // 這一幀沒用到的標記藏起來
        foreach (var kv in markerPools)
            for (int i = markerUsed[kv.Key]; i < kv.Value.Count; i++)
                if (kv.Value[i].gameObject.activeSelf) kv.Value[i].gameObject.SetActive(false);
    }

    /// <summary>
    /// 世界座標 → 小地圖上的位置：
    ///   d = 目標 − 玩家（只看 x、z）；ψ = 地圖的 yaw
    ///   右 = (cos ψ, −sin ψ)、前 = (sin ψ, cos ψ)
    ///   地圖 x = d·右，y = d·前，再乘上「每公尺幾個像素」
    /// </summary>
    void PlaceMarker(Vector3 world, float yawDeg, Color color, float size)
    {
        var d = world - player.position;
        float yaw = yawDeg * Mathf.Deg2Rad;
        var local = new Vector2(d.x * Mathf.Cos(yaw) - d.z * Mathf.Sin(yaw),
                                d.x * Mathf.Sin(yaw) + d.z * Mathf.Cos(yaw));
        float pixelsPerMeter = MapRadius / mapCam.orthographicSize;
        var p = local * pixelsPerMeter;
        if (p.magnitude > MapRadius - 6f) return;                 // 超出圓就不畫

        if (!markerPools.TryGetValue(color, out var pool))
        {
            pool = new List<RingSectorGraphic>();
            markerPools[color] = pool;
            markerUsed[color] = 0;
        }
        int used = markerUsed[color];
        if (used == pool.Count)
            pool.Add(RingSectorGraphic.Create("Marker", mapRoot, RingSectorGraphic.Mode.Fill, color, 0f, size, 0f, 360f));
        var g = pool[used];
        if (!g.gameObject.activeSelf) g.gameObject.SetActive(true);
        g.rectTransform.anchoredPosition = p;
        if (!Mathf.Approximately(g.outerRadius, size)) g.SetOuterRadius(size);
        markerUsed[color] = used + 1;
    }

    // ------------------------------------------------------------------

    static Text NewText(Transform parent, string s, int size)
    {
        var t = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Text>();
        t.transform.SetParent(parent, false);
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = s;
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
        return t;
    }
}
