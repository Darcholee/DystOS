using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class EmailController : MonoBehaviour
{
    [Header("Bank")]
    [SerializeField] EmailBank bank;
    [SerializeField] bool addAllOnStart = false;

    [Header("List (left)")]
    [SerializeField] ScrollRect listScroll;
    [SerializeField] Button emailButtonPrefab;

    [Header("Reading pane (right)")]
    [SerializeField] TMP_Text senderText;
    [SerializeField] TMP_Text subjectText;
    [SerializeField] TMP_Text bodyText;
    [SerializeField] ScrollRect bodyScroll;

    [Header("Fonts")]
    [SerializeField] TMP_FontAsset regularFont;
    [SerializeField] TMP_FontAsset boldFont;

    [Header("Scheduled Delivery")]
    [SerializeField] ClockController clock;
    [SerializeField] bool autoDeliverScheduled = true;

    struct PendingEmail
    {
        public Email email;
        public System.DateTime time;
    }

    WindowController window;
    RectTransform content;
    RectTransform viewport;
    Sprite clearSprite;
    readonly List<Email> inbox = new List<Email>();
    readonly List<Button> buttons = new List<Button>();
    readonly List<Sprite> normalSprites = new List<Sprite>();
    readonly List<PendingEmail> pending = new List<PendingEmail>();
    Email selected;
    bool startEmailsPrepared = false;
    bool warnedNoClock = false;

    void Awake()
    {
        window = GetComponent<WindowController>();
        content = listScroll.content;
        viewport = listScroll.viewport;
        if (clock == null) clock = FindAnyObjectByType<ClockController>();

        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.clear);
        tex.Apply();
        clearSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));

        listScroll.horizontal = false;
        listScroll.vertical = true;
        listScroll.movementType = ScrollRect.MovementType.Clamped;
        listScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = new Vector2(0, content.sizeDelta.y);
        if (!content.TryGetComponent(out ContentSizeFitter fitter))
            fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        VerticalLayoutGroup group = content.GetComponent<VerticalLayoutGroup>();
        if (group != null)
        {
            group.childControlWidth = true;
            group.childForceExpandWidth = true;
        }

        PrepareStartEmails();
        ShowEmail(null);
    }

    void Start()
    {
        Populate();
    }

    void OnEnable()
    {
        ShortcutManager.OnNext += HandleNext;
        ShortcutManager.OnPrevious += HandlePrevious;
        PrepareStartEmails();
        if (autoDeliverScheduled) DeliverDueEmails();
    }

    void OnDisable()
    {
        ShortcutManager.OnNext -= HandleNext;
        ShortcutManager.OnPrevious -= HandlePrevious;
    }

    void Update()
    {
        if (autoDeliverScheduled) DeliverDueEmails();
    }

    void PrepareStartEmails()
    {
        if (startEmailsPrepared) return;
        startEmailsPrepared = true;
        if (bank == null) return;

        if (addAllOnStart)
        {
            pending.Clear();
            for (int i = bank.Count - 1; i >= 0; i--)
            {
                Email e = bank.Get(i);
                if (e != null) inbox.Insert(0, e);
            }
        }
        else
        {
            for (int i = 0; i < bank.Count; i++)
            {
                Email e = bank.Get(i);
                if (e != null) pending.Add(new PendingEmail { email = e, time = e.DeliveryTime });
            }
        }
    }

    void DeliverDueEmails()
    {
        if (bank == null || pending.Count == 0) return;

        if (clock == null)
        {
            if (!warnedNoClock)
            {
                Debug.LogWarning("EmailController: no ClockController assigned or found. Scheduled emails will not be delivered. Assign one in the Inspector.");
                warnedNoClock = true;
            }
            return;
        }

        System.DateTime now = clock.Now;
        List<PendingEmail> due = null;
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (pending[i].time <= now)
            {
                if (due == null) due = new List<PendingEmail>();
                due.Add(pending[i]);
                pending.RemoveAt(i);
            }
        }

        if (due == null) return;

        due.Sort((a, b) => a.time.CompareTo(b.time));
        foreach (PendingEmail d in due) inbox.Insert(0, d.email);
        Populate();
    }

    bool IsFocused() { return window == null || window.IsFocused; }

    void HandleNext() { if (IsFocused()) Cycle(1); }
    void HandlePrevious() { if (IsFocused()) Cycle(-1); }

    public void AddFromBank(int index)
    {
        Email e = bank != null ? bank.Get(index) : null;
        if (e == null) return;

        for (int i = pending.Count - 1; i >= 0; i--)
        {
            Email p = pending[i].email;
            if (p != null && p.sender == e.sender && p.subject == e.subject) pending.RemoveAt(i);
        }

        inbox.Insert(0, e);
        Populate();
    }

    public void AddRandomFromBank()
    {
        if (bank == null || bank.Count == 0) return;
        AddFromBank(Random.Range(0, bank.Count));
    }

    void Populate()
    {
        foreach (Transform child in content)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        buttons.Clear();
        normalSprites.Clear();

        foreach (Email email in inbox)
        {
            Email e = email;
            Button b = Instantiate(emailButtonPrefab, content);

            Image bg = b.targetGraphic as Image;
            if (bg != null && bg.sprite == null) bg.sprite = clearSprite;
            normalSprites.Add(bg != null ? bg.sprite : null);

            b.onClick.AddListener(() =>
            {
                Select(e);
                if (window) window.BringToFront();
            });
            buttons.Add(b);
            UpdateLabel(buttons.Count - 1);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);

        int i = selected != null ? inbox.IndexOf(selected) : -1;
        if (i >= 0 && IsFocused() && EventSystem.current != null && buttons[i] != null)
            EventSystem.current.SetSelectedGameObject(buttons[i].gameObject);

        RefreshSelectionVisuals();
    }

    void UpdateLabel(int i)
    {
        Email e = inbox[i];
        TMP_Text label = buttons[i].GetComponentInChildren<TMP_Text>();
        label.fontStyle = FontStyles.Normal;
        label.font = e.read ? regularFont : boldFont;
        label.text = e.subject;
    }

    void RefreshSelectionVisuals()
    {
        int selIndex = selected != null ? inbox.IndexOf(selected) : -1;
        for (int i = 0; i < buttons.Count; i++)
        {
            Button b = buttons[i];
            if (b == null) continue;
            Image bg = b.targetGraphic as Image;
            if (bg == null) continue;

            Sprite selSprite = b.spriteState.selectedSprite;
            bool showSelected = (i == selIndex) && selSprite != null;
            bg.sprite = showSelected ? selSprite : normalSprites[i];
        }
    }

    void Select(Email email)
    {
        int i = inbox.IndexOf(email);
        if (i < 0) return;

        selected = email;
        email.read = true;
        UpdateLabel(i);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(buttons[i].gameObject);
        ScrollToShow((RectTransform)buttons[i].transform);
        ShowEmail(email);

        RefreshSelectionVisuals();
    }

    void ShowEmail(Email email)
    {
        senderText.text = email != null ? email.sender : "";
        subjectText.text = email != null ? email.subject : "";
        bodyText.text = email != null ? email.body : "";
        if (bodyScroll != null) bodyScroll.verticalNormalizedPosition = 1f;
    }

    void Cycle(int direction)
    {
        if (inbox.Count == 0) return;

        int i = selected == null ? (direction > 0 ? -1 : 0) : inbox.IndexOf(selected);
        i = (i + direction + inbox.Count) % inbox.Count;
        Select(inbox[i]);
    }

    void ScrollToShow(RectTransform item)
    {
        Vector3[] corners = new Vector3[4];
        item.GetWorldCorners(corners);
        float top = viewport.InverseTransformPoint(corners[1]).y;
        float bottom = viewport.InverseTransformPoint(corners[0]).y;

        Vector2 pos = content.anchoredPosition;
        if (top > viewport.rect.yMax) pos.y -= top - viewport.rect.yMax;
        else if (bottom < viewport.rect.yMin) pos.y += viewport.rect.yMin - bottom;
        content.anchoredPosition = pos;
    }
}