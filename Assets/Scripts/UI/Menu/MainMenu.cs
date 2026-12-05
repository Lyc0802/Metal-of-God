using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 開始介面：新遊戲、繼續遊戲、退出。
///   新遊戲 → 選角色（男 / 女，顯示 HUD 用的同一組頭像）→ SaveSystem.NewGame 從第一關開始
///   繼續遊戲 → SaveSystem.Continue 回到存檔那一關的開頭；沒有存檔時按鈕變灰
///   退出 → 關閉遊戲（在 Editor 裡是停止 Play）
/// 用法：新增一個場景（例如 MainMenu），放一個空物件掛上這個元件，填 First Scene；
///      把這個場景加進 Build Profiles 的場景清單，並排在第一個（打包後的遊戲會從清單第一個場景開始）。
/// 介面全部由程式產生，場景裡不需要放 Canvas、按鈕或 EventSystem。
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Tooltip("新遊戲從哪個場景開始（場景名稱，不含 .unity；要在 Build Profiles 的場景清單裡）")]
    public string firstScene = "CastleEntrance";
    public string title = "METAL OF GOD";
    [Tooltip("背景圖（可留空：用深色漸層）")]
    public Texture background;
    [Tooltip("選角色畫面的頭像；留空時讀 Resources/HUD/Portrait_Male、Portrait_Female（和 HUD 同一組）")]
    public Texture portraitMale, portraitFemale;

    static readonly Color Copper = new Color(0.85f, 0.5f, 0.25f);
    static readonly Color ButtonIdle = new Color(0.08f, 0.07f, 0.09f, 0.85f);
    static readonly Color TextIdle = new Color(0.92f, 0.88f, 0.8f);

    Font font;
    RectTransform root, mainPanel, characterPanel;
    Button newGameButton, continueButton, maleButton;
    bool starting;

    void Start()
    {
        Time.timeScale = 1f;                        // 從遊戲裡回到選單時，時間可能還是慢動作或暫停
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!portraitMale) portraitMale = Resources.Load<Texture>("HUD/Portrait_Male");
        if (!portraitFemale) portraitFemale = Resources.Load<Texture>("HUD/Portrait_Female");

        EnsureEventSystem();
        if (!Camera.main)                           // 選單場景沒有攝影機時補一台，避免 Game 視窗顯示 No cameras rendering
        {
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }
        Build();
        ShowMain();
    }

    // ------------------------------------------------------------------
    // 按鈕動作
    // ------------------------------------------------------------------

    void OnNewGame() => ShowCharacterSelect();

    void StartNewGame(PlayerCharacter.Gender gender)
    {
        if (starting) return;
        if (!Application.CanStreamedLevelBeLoaded(firstScene))
        {
            Debug.LogError($"[MainMenu] 第一關「{firstScene}」不存在或沒有加進 Build Profiles 的場景清單");
            return;
        }
        starting = true;
        SaveSystem.NewGame(firstScene, gender);
    }

    void OnContinue()
    {
        if (starting) return;
        var save = SaveSystem.Read();
        if (save == null) return;
        if (!Application.CanStreamedLevelBeLoaded(save.scene))
        {
            Debug.LogError($"[MainMenu] 存檔的場景「{save.scene}」不存在或沒有加進 Build Profiles 的場景清單");
            return;
        }
        starting = true;
        SaveSystem.Continue();
    }

    void OnQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void ShowMain()
    {
        mainPanel.gameObject.SetActive(true);
        characterPanel.gameObject.SetActive(false);
        bool hasSave = SaveSystem.Read() != null;
        continueButton.interactable = hasSave;
        // 有存檔時游標預設停在「繼續遊戲」，鍵盤／手把直接按確定就能接著玩
        EventSystem.current.SetSelectedGameObject((hasSave ? continueButton : newGameButton).gameObject);
    }

    void ShowCharacterSelect()
    {
        mainPanel.gameObject.SetActive(false);
        characterPanel.gameObject.SetActive(true);
        EventSystem.current.SetSelectedGameObject(maleButton.gameObject);
    }

    // ------------------------------------------------------------------
    // 介面
    // ------------------------------------------------------------------

    static void EnsureEventSystem()
    {
        if (EventSystem.current) return;
        // 專案只用新的 Input System，所以要用 InputSystemUIInputModule（舊的 StandaloneInputModule 會報錯）
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    void Build()
    {
        var canvasGo = new GameObject("MainMenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)canvasGo.transform;

        // 背景：圖片或深色漸層
        if (background)
        {
            var bg = NewRawImage(root, "Background", background);
            Stretch(bg.rectTransform);
            float aspect = background.height > 0 ? (float)background.width / background.height : 16f / 9f;
            var fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;      // 填滿畫面，多的裁掉
            fitter.aspectRatio = aspect;
        }
        else
        {
            var bg = NewRawImage(root, "Background", GradientTexture());
            Stretch(bg.rectTransform);
        }

        // 標題
        var titleText = NewText(root, title, 96, FontStyle.Bold);
        titleText.rectTransform.anchorMin = titleText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        titleText.rectTransform.anchoredPosition = new Vector2(0, -230);
        titleText.color = new Color(0.95f, 0.82f, 0.6f);
        var line = NewImage(root, "TitleLine", Copper);
        line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        line.rectTransform.anchoredPosition = new Vector2(0, -300);
        line.rectTransform.sizeDelta = new Vector2(520, 3);

        BuildMainPanel();
        BuildCharacterPanel();
    }

    void BuildMainPanel()
    {
        mainPanel = NewPanel("MainPanel");
        newGameButton = NewButton(mainPanel, "New Game", new Vector2(0, 40), OnNewGame);
        continueButton = NewButton(mainPanel, "Continue", new Vector2(0, -60), OnContinue);
        NewButton(mainPanel, "Quit", new Vector2(0, -160), OnQuit);
    }

    void BuildCharacterPanel()
    {
        characterPanel = NewPanel("CharacterPanel");
        var heading = NewText(characterPanel, "Choose your character", 40, FontStyle.Normal);
        heading.rectTransform.anchoredPosition = new Vector2(0, 230);

        maleButton = NewCharacterCard(characterPanel, "Male", portraitMale, new Vector2(-220, 10),
                                      () => StartNewGame(PlayerCharacter.Gender.Male));
        NewCharacterCard(characterPanel, "Female", portraitFemale, new Vector2(220, 10),
                         () => StartNewGame(PlayerCharacter.Gender.Female));

        var warn = NewText(characterPanel, "", 22, FontStyle.Italic);
        warn.rectTransform.anchoredPosition = new Vector2(0, -220);
        warn.color = new Color(1f, 0.6f, 0.45f);
        characterPanel.gameObject.AddComponent<OnEnableHook>().action = () =>
            warn.text = SaveSystem.HasSave ? "Starting a new game will overwrite your current save." : "";

        NewButton(characterPanel, "Back", new Vector2(0, -320), ShowMain, new Vector2(220, 64));
    }

    RectTransform NewPanel(string name)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(root, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0, -80);
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    /// 長方形按鈕：深色底 + 銅色外框；游標停留或鍵盤選到時底色變銅色、字變大
    Button NewButton(RectTransform parent, string label, Vector2 pos, Action onClick, Vector2? size = null)
    {
        var img = NewImage(parent, label + "Button", ButtonIdle);
        img.rectTransform.anchoredPosition = pos;
        img.rectTransform.sizeDelta = size ?? new Vector2(380, 76);
        img.raycastTarget = true;
        var border = img.gameObject.AddComponent<UnityEngine.UI.Outline>();
        border.effectColor = new Color(Copper.r, Copper.g, Copper.b, 0.7f);
        border.effectDistance = new Vector2(2, -2);

        var text = NewText(img.rectTransform, label, 34, FontStyle.Normal);
        text.color = TextIdle;

        var button = img.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;            // 外觀由 MenuHighlight 控制
        button.onClick.AddListener(() => onClick());
        var hl = img.gameObject.AddComponent<MenuHighlight>();
        hl.onChange = (on, enabled) =>
        {
            img.color = !enabled ? new Color(0.06f, 0.06f, 0.07f, 0.6f)
                      : on ? new Color(Copper.r * 0.55f, Copper.g * 0.55f, Copper.b * 0.55f, 0.95f) : ButtonIdle;
            text.color = !enabled ? new Color(1f, 1f, 1f, 0.3f) : on ? Color.white : TextIdle;
            text.fontSize = on && enabled ? 38 : 34;
        };
        return button;
    }

    /// 選角色的卡片：圓形頭像 + 名稱；游標停留或選到時放大、外框變銅色
    Button NewCharacterCard(RectTransform parent, string label, Texture portrait, Vector2 pos, Action onClick)
    {
        const float r = 140f;
        var card = NewImage(parent, label + "Card", new Color(0, 0, 0, 0));    // 透明，只用來接滑鼠
        card.rectTransform.anchoredPosition = pos;
        card.rectTransform.sizeDelta = new Vector2(r * 2 + 40, r * 2 + 110);
        card.raycastTarget = true;

        var circle = new GameObject("Portrait", typeof(RectTransform)).GetComponent<RectTransform>();
        circle.SetParent(card.rectTransform, false);
        circle.anchoredPosition = new Vector2(0, 25);
        RingSectorGraphic.Create("Back", circle, RingSectorGraphic.Mode.Fill, new Color(0.08f, 0.07f, 0.08f, 0.9f), 0f, r, 0f, 360f);
        var mask = RingSectorGraphic.Create("Mask", circle, RingSectorGraphic.Mode.Fill, Color.white, 0f, r, 0f, 360f);
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        if (portrait)
        {
            var img = NewRawImage(mask.rectTransform, "Image", portrait);
            float aspect = portrait.height > 0 ? (float)portrait.width / portrait.height : 1f;
            img.rectTransform.sizeDelta = aspect >= 1f ? new Vector2(2 * r * aspect, 2 * r) : new Vector2(2 * r, 2 * r / aspect);
        }
        var frame = RingSectorGraphic.Create("Frame", circle, RingSectorGraphic.Mode.Outline, new Color(0.9f, 0.85f, 0.7f, 0.9f), 0f, r, 0f, 360f);
        frame.SetThickness(4f);

        var text = NewText(card.rectTransform, label, 36, FontStyle.Normal);
        text.rectTransform.anchoredPosition = new Vector2(0, -r - 25);
        text.color = TextIdle;

        var button = card.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => onClick());
        var hl = card.gameObject.AddComponent<MenuHighlight>();
        hl.onChange = (on, enabled) =>
        {
            circle.localScale = Vector3.one * (on ? 1.07f : 1f);
            frame.color = on ? Copper : new Color(0.9f, 0.85f, 0.7f, 0.9f);
            frame.SetThickness(on ? 7f : 4f);
            text.color = on ? Color.white : TextIdle;
        };
        return button;
    }

    // ------------------------------------------------------------------
    // 小工具
    // ------------------------------------------------------------------

    Text NewText(RectTransform parent, string s, int size, FontStyle style)
    {
        var t = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Text>();
        t.transform.SetParent(parent, false);
        t.font = font;
        t.text = s;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = TextIdle;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.7f);
        return t;
    }

    static Image NewImage(RectTransform parent, string name, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Image>();
        img.transform.SetParent(parent, false);
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static RawImage NewRawImage(RectTransform parent, string name, Texture tex)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<RawImage>();
        img.transform.SetParent(parent, false);
        img.texture = tex;
        img.raycastTarget = false;
        return img;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    /// 沒有背景圖時：上暗下微亮的深色漸層，中間帶一點銅色
    static Texture2D GradientTexture()
    {
        var tex = new Texture2D(1, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 256; y++)
        {
            float t = y / 255f;
            var c = Color.Lerp(new Color(0.13f, 0.09f, 0.07f), new Color(0.03f, 0.03f, 0.05f), t);
            c = Color.Lerp(c, new Color(0.25f, 0.14f, 0.08f), 0.25f * Mathf.Exp(-Mathf.Pow((t - 0.35f) / 0.2f, 2f)));
            tex.SetPixel(0, y, c);
        }
        tex.Apply();
        return tex;
    }

    /// 按鈕的醒目狀態：滑鼠停留或被鍵盤／手把選到時 on = true；按鈕停用時 enabled = false
    class MenuHighlight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public Action<bool, bool> onChange;
        Selectable selectable;
        bool hovered, selected, lastOn, lastEnabled = true, first = true;

        void Awake() => selectable = GetComponent<Selectable>();
        public void OnPointerEnter(PointerEventData e) { hovered = true; if (selectable && selectable.interactable) selectable.Select(); }
        public void OnPointerExit(PointerEventData e) => hovered = false;
        public void OnSelect(BaseEventData e) => selected = true;
        public void OnDeselect(BaseEventData e) => selected = false;

        void Update()
        {
            bool enabled = !selectable || selectable.interactable;
            bool on = enabled && (hovered || selected);
            if (!first && on == lastOn && enabled == lastEnabled) return;
            first = false;
            lastOn = on;
            lastEnabled = enabled;
            onChange?.Invoke(on, enabled);
        }
    }

    class OnEnableHook : MonoBehaviour
    {
        public Action action;
        void OnEnable() => action?.Invoke();
    }
}