using UnityEngine;

/// <summary>
/// 遊玩時畫面右下角的小金屬輪盤（2D，只負責顯示，不能操作；選金屬用中鍵的 MetalBurningWheel）。
///   - 中央是「胃」：深色底 + 兩圈歪扭的輪廓
///   - 外圈 8 個扇形，順序與顏色跟中鍵輪盤相同（MetalInfo）；扇形由內往外填色 = 存量
///   - 燃燒中：外框變粗、換成金屬色，外面一圈會呼吸閃爍的光暈
///   - 用完：底色偏暗紅
/// 資料只讀 MetalReserves（amount / burning），和中鍵輪盤看的是同一份。
/// 中鍵輪盤是 3D 的（WheelConstruction，用專用的 Overlay 攝影機拍），同時只能有一個，
/// 所以 HUD 的小輪盤改用 RingSectorGraphic 畫的 2D 版本。
/// </summary>
public class HudMetalWheel : MonoBehaviour
{
    public MetalReserves reserves;

    float radius, innerRadius;
    readonly RingSectorGraphic[] tracks = new RingSectorGraphic[MetalInfo.Count];
    readonly RingSectorGraphic[] fills = new RingSectorGraphic[MetalInfo.Count];
    readonly RingSectorGraphic[] glows = new RingSectorGraphic[MetalInfo.Count];
    readonly RingSectorGraphic[] outlines = new RingSectorGraphic[MetalInfo.Count];

    const float Gap = 1.5f;               // 扇形之間的空隙（度）

    public RectTransform Rect => (RectTransform)transform;
    public float Radius => radius;

    public static HudMetalWheel Create(Transform parent, MetalReserves reserves, float radius)
    {
        var go = new GameObject("HudMetalWheel", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.zero;
        var wheel = go.AddComponent<HudMetalWheel>();
        wheel.reserves = reserves;
        wheel.radius = radius;
        wheel.innerRadius = radius * 0.38f;
        wheel.Build();
        return wheel;
    }

    void Build()
    {
        // ---- 中央的胃 ----
        float stomachR = radius * 0.30f;
        var belly = RingSectorGraphic.Create("StomachFill", transform, RingSectorGraphic.Mode.Fill,
                                             new Color(0.08f, 0.06f, 0.07f, 0.85f), 0f, stomachR, 0f, 360f);
        belly.wobble = 0.07f;
        var wall = RingSectorGraphic.Create("StomachWall", transform, RingSectorGraphic.Mode.Outline,
                                            new Color(0.95f, 0.9f, 0.85f, 0.9f), 0f, stomachR, 0f, 360f);
        wall.wobble = 0.07f;
        wall.SetThickness(2f);
        var lining = RingSectorGraphic.Create("StomachLining", transform, RingSectorGraphic.Mode.Outline,
                                              new Color(0.95f, 0.9f, 0.85f, 0.45f), 0f, stomachR * 0.72f, 30f, 360f);
        lining.wobble = 0.09f;
        lining.SetThickness(1.5f);

        // ---- 8 個金屬扇形 ----
        for (int i = 0; i < MetalInfo.Count; i++)
        {
            float start = MetalInfo.StartAngle(i) - Gap;
            float sweep = -(MetalInfo.SectorAngle - 2f * Gap);     // 負數 = 順時針
            var col = MetalInfo.Colors[i];

            tracks[i] = RingSectorGraphic.Create("Track", transform, RingSectorGraphic.Mode.Fill,
                                                 new Color(0.05f, 0.05f, 0.08f, 0.55f), innerRadius, radius, start, sweep);
            fills[i] = RingSectorGraphic.Create("Reserve", transform, RingSectorGraphic.Mode.Fill,
                                                col, innerRadius, radius, start, sweep);
            glows[i] = RingSectorGraphic.Create("Glow", transform, RingSectorGraphic.Mode.Outline,
                                                col, innerRadius, radius, start, sweep);
            glows[i].soft = true;
            glows[i].SetThickness(14f);
            outlines[i] = RingSectorGraphic.Create("Outline", transform, RingSectorGraphic.Mode.Outline,
                                                   new Color(1, 1, 1, 0.35f), innerRadius, radius, start, sweep);
        }
    }

    void Update()
    {
        if (reserves == null) return;
        float t = Time.unscaledTime;

        for (int i = 0; i < MetalInfo.Count; i++)
        {
            float amount = reserves.amount[i];
            bool burning = reserves.burning[i];
            var col = MetalInfo.Colors[i];

            // 存量：外半徑 = 內半徑 + 總寬度 × 存量
            fills[i].SetOuterRadius(Mathf.Lerp(innerRadius, radius, Mathf.Clamp01(amount)));

            // 燃燒中：粗外框 + 呼吸閃爍的光暈（每種金屬相位錯開）
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 5f + i);
            outlines[i].SetThickness(burning ? 3.5f : 1.2f);
            outlines[i].color = burning ? Color.Lerp(col, Color.white, 0.35f) : new Color(1, 1, 1, 0.3f);
            var g = col;
            g.a = burning ? Mathf.Lerp(0.35f, 0.85f, pulse) : 0f;
            glows[i].color = g;

            // 用完：底色偏紅
            tracks[i].color = amount <= 0f ? new Color(0.35f, 0.05f, 0.05f, 0.6f)
                                           : new Color(0.05f, 0.05f, 0.08f, 0.55f);
        }
    }

    /// 扇形中線、靠外側的位置（給 UI 火花用，這個物件的區域座標）
    public Vector2 SectorPoint(int i) => MetalInfo.Direction(MetalInfo.MidAngle(i)) * Mathf.Lerp(innerRadius, radius, 0.7f);
}