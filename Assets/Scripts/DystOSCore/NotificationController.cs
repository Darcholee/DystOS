using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class NotificationController : MonoBehaviour
{
    [SerializeField] TMP_Text messageText;
    [SerializeField] ScrollRect scrollRect;

    WindowController window;
    RectTransform content;
    RectTransform viewport;
    float lastWidth = -1f;
    string lastText;

    void Awake()
    {
        window = GetComponent<WindowController>();
        if (messageText == null) messageText = GetComponentInChildren<TMP_Text>(true);
        if (scrollRect == null) scrollRect = GetComponentInChildren<ScrollRect>(true);
        if (messageText == null) { Debug.LogWarning("NotificationController: no TMP text on " + name, this); return; }

        messageText.textWrappingMode = TextWrappingModes.Normal;
        messageText.enableAutoSizing = false;
        messageText.overflowMode = TextOverflowModes.Overflow;

        if (scrollRect == null) return;
        content = scrollRect.content;
        viewport = scrollRect.viewport;

        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = new Vector2(0, content.sizeDelta.y);

        RectTransform t = messageText.rectTransform;
        if (t != content)
        {
            t.anchorMin = new Vector2(0, 1);
            t.anchorMax = new Vector2(1, 1);
            t.pivot = new Vector2(0.5f, 1);
            t.offsetMin = new Vector2(0, t.offsetMin.y);
            t.offsetMax = new Vector2(0, t.offsetMax.y);
            t.anchoredPosition = new Vector2(0, 0);
        }
    }

    public void ShowText(string message, bool activate = true)
    {
        if (messageText == null) return;

        messageText.text = message;
        lastWidth = -1f;
        if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;

        if (activate && window != null)
        {
            if (!window.gameObject.activeSelf) window.Open();
            else window.BringToFront();
        }
    }

    void LateUpdate()
    {
        if (scrollRect == null || messageText == null) return;

        RectTransform t = messageText.rectTransform;
        float width = t.rect.width;
        if (Mathf.Approximately(width, lastWidth) && messageText.text == lastText) return;
        lastWidth = width;
        lastText = messageText.text;

        float height = messageText.GetPreferredValues(messageText.text, width, 0f).y;
        height = Mathf.Max(height, viewport.rect.height);

        if (t != content) t.sizeDelta = new Vector2(t.sizeDelta.x, height);
        content.sizeDelta = new Vector2(content.sizeDelta.x, height);
    }
}