using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GameComplete : MonoBehaviour
{
    [SerializeField] Font font;

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SaveSystem.TakeCarry(gameObject.scene.name);

        var canvas = new GameObject("Victory", typeof(RectTransform)).AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1;
        canvas.gameObject.AddComponent<GraphicRaycaster>();
        if (!EventSystem.current)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var gold = new Color(1f, .76f, .43f);
        Label(canvas.transform, "M E T A L   O F   G O D", .92f, 24, gold);
        Label(canvas.transform, "GAME COMPLETE", .83f, 76, new Color(1f, .94f, .79f));
        var line = Panel(canvas.transform, "Gold rule", .755f, 300, 2, gold);
        line.raycastTarget = false;

        var frame = Panel(canvas.transform, "Main menu", .105f, 312, 74, gold);
        var face = Panel(frame.transform, "Fill", .5f, 308, 70, new Color(.055f, .045f, .065f, .97f));
        var label = Label(face.transform, "Return to Main Menu", .5f, 25, Color.white);
        var button = frame.gameObject.AddComponent<Button>();
        button.targetGraphic = label;
        var colors = button.colors;
        colors.highlightedColor = colors.selectedColor = gold;
        button.colors = colors;
        button.onClick.AddListener(() => SceneManager.LoadScene("MainMenu"));
        button.Select();
    }

    static RectTransform Place(Transform parent, string name, float y, float width, float height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, y);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    static Image Panel(Transform parent, string name, float y, float w, float h, Color color)
    {
        var image = Place(parent, name, y, w, h).gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    Text Label(Transform parent, string value, float y, int size, Color color)
    {
        var text = Place(parent, value, y, 880, size * 2).gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.text = value;
        text.color = color;
        text.raycastTarget = false;
        var shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, .85f);
        shadow.effectDistance = new Vector2(0, -3);
        return text;
    }
}
