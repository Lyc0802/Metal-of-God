using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>一句台詞。Duration 為 0 時依字數自動決定顯示時間。</summary>
[System.Serializable]
public class DialogueLine
{
    [TextArea(1, 4)] public string Text;
    [Tooltip("這句台詞顯示多久（秒，不含淡入淡出）。0 = 依字數自動決定。")]
    [Min(0)] public float Duration;
}

/// <summary>字幕外觀設定（每個對話觸發點可以各自設定）。</summary>
[System.Serializable]
public class DialogueStyle
{
    [Header("Text")]
    public Color TextColor = new Color(1f, .93f, .75f);
    [Min(8)] public float FontSize = 34;
    public bool Bold;
    public bool Italic;
    [Tooltip("行距（多行台詞用）。")]
    public float LineSpacing = 6;
    public TextAlignmentOptions Alignment = TextAlignmentOptions.Center;

    [Header("Outline")]
    [Tooltip("描邊粗細，0 = 不描邊。")]
    [Range(0, 1)] public float OutlineWidth = .22f;
    public Color OutlineColor = new Color(0, 0, 0, .9f);

    [Header("Speaker label")]
    public Color SpeakerColor = new Color(1f, .93f, .75f, .75f);
    [Min(8)] public float SpeakerSize = 24;

    [Header("Layout / Timing")]
    [Tooltip("字幕離畫面底部的距離（像素，以 1440x810 為基準）。")]
    public float BottomMargin = 64;
    [Tooltip("字幕區域的寬度（像素，以 1440x810 為基準），超過會自動換行。")]
    [Min(200)] public float Width = 1000;
    [Tooltip("淡入 / 淡出時間（秒）。")]
    [Min(0)] public float FadeTime = .35f;
}

/// <summary>
/// 畫面下方的字幕式對話。第一次呼叫 DialogueUI.Show 時自動在場景中建立（不需要預先擺在場景裡），
/// 依序顯示每一句台詞：淡入 → 停留 → 淡出，全部播完自動消失。
/// 字型：優先使用 Resources/Fonts/DialogueFont（支援中文的動態 TMP 字型），找不到就用 TMP 預設字型。
/// </summary>
public class DialogueUI : MonoBehaviour
{
    private const float LineGap = .35f;
    private const float AutoSecondsPerChar = .15f;
    private const float AutoMinSeconds = 2.2f;

    private struct Entry
    {
        public string Speaker, Text;
        public float Duration;
        public DialogueStyle Style;
    }

    private static DialogueUI instance;
    private readonly Queue<Entry> queue = new Queue<Entry>();
    private CanvasGroup group;
    private TMP_Text speakerText, bodyText;
    private Coroutine runner;

    /// <summary>目前是否正在顯示 / 等待播放對話。</summary>
    public static bool IsPlaying => instance && (instance.runner != null || instance.queue.Count > 0);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    private static DialogueUI Instance
    {
        get
        {
            if (!instance)
            {
                var go = new GameObject("Dialogue UI");
                instance = go.AddComponent<DialogueUI>();
                instance.Build();
            }

            return instance;
        }
    }

    /// <summary>顯示一組台詞。interrupt 為 true 時立刻取代目前正在播的對話，否則排在後面。</summary>
    public static void Show(IList<DialogueLine> lines, string speaker, DialogueStyle style, bool interrupt)
    {
        if (lines == null || lines.Count == 0)
        {
            return;
        }

        Instance.Enqueue(lines, speaker, style ?? new DialogueStyle(), interrupt);
    }

    /// <summary>程式用的快捷：顯示單一句台詞（seconds = 0 自動決定時間）。</summary>
    public static void Say(string text, float seconds = 0, string speaker = null)
    {
        Show(new[] { new DialogueLine { Text = text, Duration = seconds } }, speaker, null, false);
    }

    /// <summary>立刻清掉目前與排隊中的對話。</summary>
    public static void Clear()
    {
        if (instance)
        {
            instance.Stop();
        }
    }

    private void Enqueue(IList<DialogueLine> lines, string speaker, DialogueStyle style, bool interrupt)
    {
        if (interrupt)
        {
            queue.Clear();
            if (runner != null)
            {
                StopCoroutine(runner);
                runner = null;
            }
        }

        foreach (var line in lines)
        {
            if (line == null || string.IsNullOrWhiteSpace(line.Text))
            {
                continue;
            }

            float seconds = line.Duration > 0 ? line.Duration : Mathf.Max(AutoMinSeconds, line.Text.Length * AutoSecondsPerChar);
            queue.Enqueue(new Entry { Speaker = speaker, Text = line.Text, Duration = seconds, Style = style });
        }

        if (runner == null && queue.Count > 0)
        {
            runner = StartCoroutine(Run());
        }
    }

    private void Stop()
    {
        queue.Clear();
        if (runner != null)
        {
            StopCoroutine(runner);
            runner = null;
        }

        group.alpha = 0;
    }

    private IEnumerator Run()
    {
        while (queue.Count > 0)
        {
            var entry = queue.Dequeue();
            var style = entry.Style;
            bool hasSpeaker = !string.IsNullOrEmpty(entry.Speaker);
            speakerText.gameObject.SetActive(hasSpeaker);
            speakerText.text = entry.Speaker;
            ApplyStyle(speakerText, style.SpeakerSize, style.SpeakerColor, style, false);
            bodyText.text = entry.Text;
            ApplyStyle(bodyText, style.FontSize, style.TextColor, style, true);
            var rect = (RectTransform)group.transform;
            rect.anchoredPosition = new Vector2(0, style.BottomMargin);
            rect.sizeDelta = new Vector2(style.Width, 0);
            fadeTime = style.FadeTime;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);

            yield return Fade(1);
            yield return Wait(entry.Duration);
            yield return Fade(0);
            if (queue.Count > 0)
            {
                yield return Wait(LineGap);
            }
        }

        runner = null;
    }

    private float fadeTime = .35f;

    private static void ApplyStyle(TMP_Text text, float size, Color color, DialogueStyle style, bool body)
    {
        text.fontSize = size;
        text.color = color;
        text.alignment = style.Alignment;
        text.lineSpacing = style.LineSpacing;
        var fontStyle = FontStyles.Normal;
        if (style.Bold)
        {
            fontStyle |= FontStyles.Bold;
        }

        if (style.Italic)
        {
            fontStyle |= FontStyles.Italic;
        }

        text.fontStyle = fontStyle;
        text.outlineWidth = style.OutlineWidth;
        text.outlineColor = (Color32)style.OutlineColor;
    }

    private IEnumerator Fade(float target)
    {
        float start = group.alpha;
        for (float t = 0; t < fadeTime; t += Time.deltaTime)
        {
            group.alpha = Mathf.Lerp(start, target, fadeTime > 0 ? Mathf.SmoothStep(0, 1, t / fadeTime) : 1f);
            yield return null;
        }

        group.alpha = target;
    }

    private static IEnumerator Wait(float seconds)
    {
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            yield return null;
        }
    }

    // ── 建立畫面（Canvas → 半透明底條 → 說話者 / 台詞文字）──────────────────

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440, 810);
        scaler.matchWidthOrHeight = .5f;

        var panel = new GameObject("Subtitle Panel", typeof(RectTransform), typeof(CanvasGroup),
            typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        panel.transform.SetParent(transform, false);
        var rect = (RectTransform)panel.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0);
        rect.pivot = new Vector2(.5f, 0);
        rect.anchoredPosition = new Vector2(0, 64);
        rect.sizeDelta = new Vector2(1000, 0);
        var layout = panel.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(40, 40, 16, 18);
        layout.spacing = 4;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        panel.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        group = panel.GetComponent<CanvasGroup>();
        group.alpha = 0;
        group.interactable = false;
        group.blocksRaycasts = false;

        var font = Resources.Load<TMP_FontAsset>("Fonts/DialogueFont");
        speakerText = CreateText(panel.transform, "Speaker", 24, FontStyles.Normal, font);
        bodyText = CreateText(panel.transform, "Line", 34, FontStyles.Normal, font);
        speakerText.gameObject.SetActive(false);
    }

    private static TMP_Text CreateText(Transform parent, string name, float size, FontStyles style, TMP_FontAsset font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        if (font)
        {
            text.font = font;
        }

        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = true;
        text.raycastTarget = false;
        text.lineSpacing = 6;
        return text;
    }
}
