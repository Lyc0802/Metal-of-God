using UnityEngine;

/// <summary>
/// 對話觸發點：玩家走進這個區域，就在畫面下方以字幕方式顯示設定好的台詞（神單方面對玩家說話）。
/// 使用方式：把 Prefabs/DialogueTrigger 拖進場景 → 調整位置與 Box Collider 範圍（或直接縮放物件）→ 在 Inspector 填台詞。
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class DialogueTrigger : MonoBehaviour
{
    [Tooltip("說話者名稱（顯示在台詞上方的小字）。留空就不顯示。")]
    public string Speaker = "神";
    [Tooltip("字幕外觀：顏色、大小、粗體 / 斜體、描邊、位置、淡入淡出時間等。")]
    public DialogueStyle Style = new DialogueStyle();
    [Tooltip("依序顯示的台詞。每句可以單獨設定顯示秒數（0 = 依字數自動決定）。")]
    public DialogueLine[] Lines =
    {
        new DialogueLine { Text = "在這裡填入台詞。", Duration = 0 }
    };

    [Header("Trigger")]
    [Tooltip("只觸發一次。關閉後，玩家每次走進來都會再播一次（離開再進入）。")]
    public bool Once = true;
    [Tooltip("玩家走進來之後，等多久才開始顯示（秒）。")]
    [Min(0)] public float Delay;
    [Tooltip("開啟：立刻取代正在顯示的對話。關閉：排在目前的對話後面播放。")]
    public bool Interrupt;

    private bool played;

    private void Reset()
    {
        var box = GetComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(4, 3, 4);
        box.center = new Vector3(0, 1.5f, 0);
    }

    private void Awake()
    {
        var box = GetComponent<BoxCollider>();
        box.isTrigger = true;
    }

    // 玩家身上有很多個 Collider，每一個進入都會呼叫一次 OnTriggerEnter。
    // Once 關閉（可重複觸發）時，沒有這個集合的話一次走進來會排進好幾份一樣的台詞：只在「第一個」碰撞器進入時播放。
    private readonly System.Collections.Generic.HashSet<Collider> inside = new System.Collections.Generic.HashSet<Collider>();

    private void OnTriggerExit(Collider other)
    {
        inside.Remove(other);
    }

    private void OnDisable()
    {
        inside.Clear();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (played && Once)
        {
            return;
        }

        if (!other.GetComponentInParent<PlayerHealth>())
        {
            return;
        }

        // 已經有別的碰撞器在裡面了（同一次進入）：不重複播放。
        bool alreadyInside = inside.Count > 0;
        inside.Add(other);
        if (alreadyInside)
        {
            return;
        }

        played = true;
        if (Delay > 0)
        {
            StartCoroutine(PlayAfterDelay());
        }
        else
        {
            Play();
        }
    }

    private System.Collections.IEnumerator PlayAfterDelay()
    {
        yield return new WaitForSeconds(Delay);
        Play();
    }

    /// <summary>直接播放這組台詞（也可以從其他腳本 / UnityEvent 呼叫）。</summary>
    public void Play()
    {
        DialogueUI.Show(Lines, Speaker, Style, Interrupt);
    }

    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider>();
        if (!box)
        {
            return;
        }

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, .85f, .3f, .15f);
        Gizmos.DrawCube(box.center, box.size);
        Gizmos.color = new Color(1f, .85f, .3f, .9f);
        Gizmos.DrawWireCube(box.center, box.size);
    }
}
