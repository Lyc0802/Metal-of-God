using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 接續下一關：玩家走進觸發區 → 記下目前的狀態（金屬解鎖、存量、角色）→ 淡出 → 載入下一關 → 淡入。
/// 下一關的 LevelScene 收到狀態後，會在關卡開頭存檔。
/// 下一關的場景必須加進 Build Profiles / Build Settings 的場景清單。
/// 用法：放一個有 Collider 的物件（勾 Is Trigger），掛上這個元件，填 Next Scene。
/// </summary>
[RequireComponent(typeof(Collider))]
public class LevelExitTrigger : MonoBehaviour
{
    [Tooltip("下一關的場景名稱（和 Build Settings 裡的名稱一樣，不含 .unity）")]
    public string nextScene;
    [Min(0)] public float fadeOut = 0.8f;
    [Min(0)] public float fadeIn = 0.8f;

    bool loading;

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (loading) return;
        var hp = other.GetComponentInParent<PlayerHealth>();
        if (!hp || hp.IsDead) return;

        if (string.IsNullOrEmpty(nextScene) || !Application.CanStreamedLevelBeLoaded(nextScene))
        {
            Debug.LogError($"[LevelExitTrigger] 場景「{nextScene}」不存在或沒有加進 Build Settings");
            return;
        }

        loading = true;
        LevelScene.CarryCurrentStateTo(nextScene);
        Fader.Create().StartCoroutine(Fader.Run(nextScene, fadeOut, fadeIn));
    }

    /// 全螢幕黑色遮罩：換場景時不會被刪掉，新場景載入後再淡入
    class Fader : MonoBehaviour
    {
        static Image image;

        public static Fader Create()
        {
            var go = new GameObject("Level Fade");
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            var img = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(go.transform, false);
            img.rectTransform.anchorMin = Vector2.zero;
            img.rectTransform.anchorMax = Vector2.one;
            img.rectTransform.offsetMin = img.rectTransform.offsetMax = Vector2.zero;
            img.color = new Color(0, 0, 0, 0);
            img.raycastTarget = false;
            image = img;
            return go.AddComponent<Fader>();
        }

        public static IEnumerator Run(string scene, float outSeconds, float inSeconds)
        {
            var go = image.transform.parent.gameObject;
            yield return Fade(0f, 1f, outSeconds);
            Time.timeScale = 1f;
            SceneManager.LoadScene(scene);
            yield return null;          // 等新場景的 Start 跑完（LevelScene 會在這時套用狀態）
            yield return null;
            yield return Fade(1f, 0f, inSeconds);
            Destroy(go);
        }

        static IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                image.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            image.color = new Color(0, 0, 0, to);
        }
    }
}
