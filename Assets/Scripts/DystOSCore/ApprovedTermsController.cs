using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ApprovedTermsController : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("The article window that decides which positives are shown here when no ArticleCycleManager is present.")]
    [SerializeField] ArticleController article;

    [Header("UI")]
    [SerializeField] ScrollRect scrollRect;
    [SerializeField] Button termButtonPrefab;

    [SerializeField] Sprite strikeSprite;
    [SerializeField] float sideMargin = 10f;

    [Header("Pending paste")]
    [Tooltip("How far each letter can move, in screen pixels (whole pixels keep it crisp).")]
    [SerializeField] int jitterPixels = 1;
    [Tooltip("Average seconds between re-rolls, per letter. Smaller = faster, more frantic.")]
    [SerializeField] float jitterInterval = 0.06f;
    [Tooltip("How much each letter's interval can vary around jitterInterval. " +
             "0 = all letters tick at exactly the same rate, 1 = up to double or half.")]
    [Range(0f, 1f)]
    [SerializeField] float jitterVariation = 0.5f;

    WindowController window;
    float widestButton;
    Sprite clearSprite;
    int selectedIndex;
    bool hadFocus;
    RectTransform content;
    RectTransform viewport;
    readonly List<Button> termButtons = new List<Button>();
    bool populatedFromCycle;
    List<TermPair> pendingPairs;

    Button pendingTerm;
    TMP_Text pendingLabel;

    int jitterCharCount;
    float[] jitterTimers;
    float[] jitterIntervals;
    float[] jitterX;
    float[] jitterY;

    public string SelectedTerm
    {
        get
        {
            GameObject sel = EventSystem.current.currentSelectedGameObject;
            foreach (Button b in termButtons)
                if (b != null && b.gameObject == sel)
                    return b.GetComponentInChildren<TMP_Text>().text;
            return "";
        }
    }

    void Awake()
    {
        window = GetComponent<WindowController>();

        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.clear);
        tex.Apply();
        clearSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));

        content = scrollRect.content;
        viewport = scrollRect.viewport;

        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;

        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = new Vector2(0, content.sizeDelta.y);

        VerticalLayoutGroup group = content.GetComponent<VerticalLayoutGroup>();
        if (group != null)
        {
            group.childControlWidth = true;
            group.childForceExpandWidth = true;
            int m = Mathf.RoundToInt(sideMargin);
            group.padding = new RectOffset(m, m, group.padding.top, group.padding.bottom);
        }
        if (!content.TryGetComponent(out ContentSizeFitter fitter))
            fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
    }

    void OnEnable()
    {
        hadFocus = false;
        ShortcutManager.OnNext += HandleNext;
        ShortcutManager.OnPrevious += HandlePrevious;
        ShortcutManager.OnCopy += HandleCopy;
        ShortcutManager.OnPaste += HandlePaste;

        if (!populatedFromCycle)
        {
            if (pendingPairs != null)
            {
                DoPopulateFromCycle();
            }
            else if (ArticleCycleManager.Instance == null)
            {
                ArticleController.OnArticleChanged += HandleArticleChanged;
                Populate();
            }
        }
    }

    void OnDisable()
    {
        hadFocus = false;
        ShortcutManager.OnNext -= HandleNext;
        ShortcutManager.OnPrevious -= HandlePrevious;
        ShortcutManager.OnCopy -= HandleCopy;
        ShortcutManager.OnPaste -= HandlePaste;
        ArticleController.OnArticleChanged -= HandleArticleChanged;
        StopJitter();
        ClearHighlight();
    }

    void HandleArticleChanged()
    {
        Populate();
    }

    public void RequestPairs(List<TermPair> pairs)
    {
        pendingPairs = pairs;
        populatedFromCycle = false;
        if (isActiveAndEnabled) DoPopulateFromCycle();
    }

    void DoPopulateFromCycle()
    {
        if (pendingPairs == null) return;
        PopulateFromPairs(pendingPairs);
        populatedFromCycle = true;
    }

    public void PopulateFromPairs(List<TermPair> pairs)
    {
        List<string> terms = new List<string>();
        if (pairs != null)
        {
            foreach (TermPair p in pairs)
            {
                if (p == null || string.IsNullOrEmpty(p.positive)) continue;
                terms.Add(p.positive);
            }
        }
        Populate(terms);
    }

    bool IsFocused()
    {
        return window == null || window.IsFocused;
    }

    void Update()
    {
        ApplyJitter();

        if (termButtons.Count == 0) return;

        bool focused = IsFocused();
        if (focused && !hadFocus)
        {
            if (termButtons[selectedIndex].interactable) Select(selectedIndex);
            else Cycle(1);
        }
        else if (!focused && hadFocus) ClearHighlight();
        hadFocus = focused;

        if (!focused)
        {
            SyncButtonVisuals();
            return;
        }

        int clicked = IndexOfSelected();
        if (clicked >= 0) selectedIndex = clicked;
        else if (termButtons[selectedIndex].interactable) Select(selectedIndex);

        SyncButtonVisuals();
    }

    void SyncButtonVisuals()
    {
        GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        for (int i = 0; i < termButtons.Count; i++)
        {
            Button b = termButtons[i];
            if (b == null) continue;
            Image bg = b.targetGraphic as Image;
            if (bg != null)
                bg.enabled = b.interactable && b.gameObject == sel;
        }
    }

    void ApplyJitter()
    {
        if (pendingLabel == null) return;

        TMP_TextInfo ti = pendingLabel.textInfo;
        if (ti == null || ti.characterCount == 0) return;

        float dt = Time.unscaledDeltaTime;

        if (jitterX == null || jitterCharCount != ti.characterCount)
        {
            int n = ti.characterCount;
            jitterCharCount = n;
            jitterTimers = new float[n];
            jitterIntervals = new float[n];
            jitterX = new float[n];
            jitterY = new float[n];

            for (int i = 0; i < n; i++)
            {
                jitterIntervals[i] = PerCharInterval();
                jitterTimers[i] = Random.value * jitterIntervals[i];
                jitterX[i] = Random.Range(-jitterPixels, jitterPixels + 1);
                jitterY[i] = Random.Range(-jitterPixels, jitterPixels + 1);
            }
        }

        for (int i = 0; i < jitterCharCount; i++)
        {
            jitterTimers[i] += dt;
            if (jitterTimers[i] >= jitterIntervals[i])
            {
                jitterTimers[i] -= jitterIntervals[i];
                jitterIntervals[i] = PerCharInterval();
                jitterX[i] = Random.Range(-jitterPixels, jitterPixels + 1);
                jitterY[i] = Random.Range(-jitterPixels, jitterPixels + 1);
            }
        }

        pendingLabel.ForceMeshUpdate();

        float pixelSize = 1f;
        Canvas c = pendingLabel.canvas;
        if (c != null && c.scaleFactor > 0f) pixelSize = 1f / c.scaleFactor;

        for (int i = 0; i < ti.characterCount; i++)
        {
            TMP_CharacterInfo ci = ti.characterInfo[i];
            if (!ci.isVisible) continue;
            if (i >= jitterCharCount) break;

            Vector3[] verts = ti.meshInfo[ci.materialReferenceIndex].vertices;
            int v = ci.vertexIndex;
            Vector3 offset = new Vector3(jitterX[i] * pixelSize, jitterY[i] * pixelSize, 0f);
            for (int j = 0; j < 4; j++) verts[v + j] += offset;
        }

        pendingLabel.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }

    float PerCharInterval()
    {
        if (jitterVariation <= 0f) return Mathf.Max(0.005f, jitterInterval);
        float scale = 1f + Random.Range(-jitterVariation, jitterVariation);
        return Mathf.Max(0.005f, jitterInterval * scale);
    }

    void StartJitter(Button b)
    {
        StopJitter();
        pendingTerm = b;
        pendingLabel = b.GetComponentInChildren<TMP_Text>();
        jitterCharCount = 0;
    }

    void StopJitter()
    {
        if (pendingLabel != null)
            pendingLabel.ForceMeshUpdate();
        pendingTerm = null;
        pendingLabel = null;
        jitterCharCount = 0;
    }

    bool CanAct() { return termButtons.Count > 0 && IsFocused(); }

    void HandleNext() { if (CanAct()) Cycle(1); }
    void HandlePrevious() { if (CanAct()) Cycle(-1); }

    void HandleCopy()
    {
        if (!CanAct()) return;
        Button b = termButtons[selectedIndex];
        if (!b.interactable) return;

        ShortcutManager.Clipboard = b.GetComponentInChildren<TMP_Text>().text;
        StartJitter(b);
    }

    void HandlePaste()
    {
        if (pendingTerm == null) return;

        Button b = pendingTerm;
        StopJitter();
        DisableTerm(b);
    }

    public void Populate()
    {
        List<string> terms = new List<string>();
        if (article != null)
        {
            foreach (TermPair p in article.ActivePairs)
            {
                if (p == null || string.IsNullOrEmpty(p.positive)) continue;
                if (!terms.Contains(p.positive)) terms.Add(p.positive);
            }
        }
        Populate(terms);
    }

    public void Populate(List<string> terms)
    {
        StopJitter();

        foreach (Transform child in content)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        termButtons.Clear();
        widestButton = 0f;
        selectedIndex = 0;
        hadFocus = false;

        foreach (string term in terms)
        {
            Button b = Instantiate(termButtonPrefab, content);

            Image bg = b.targetGraphic as Image;
            if (bg != null)
            {
                if (bg.sprite == null) bg.sprite = clearSprite;
                bg.enabled = false;
            }

            TMP_Text label = b.GetComponentInChildren<TMP_Text>();
            label.text = term;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            widestButton = Mathf.Max(widestButton, label.GetPreferredValues(term, Mathf.Infinity, Mathf.Infinity).x);
            b.onClick.AddListener(() =>
            {
                EventSystem.current.SetSelectedGameObject(b.gameObject);
                if (window) window.BringToFront();
            });
            termButtons.Add(b);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        content.anchoredPosition = Vector2.zero;

        FitWindow();
        SyncButtonVisuals();
    }

    void FitWindow()
    {
        if (window == null || !gameObject.activeInHierarchy) return;

        WindowController.KeepScrollbarVisible(scrollRect);
        Canvas.ForceUpdateCanvases();

        RectTransform self = (RectTransform)transform;
        Scrollbar bar = scrollRect.verticalScrollbar;
        float barWidth = bar ? ((RectTransform)bar.transform).rect.width : 0f;
        bool barShown = bar && bar.gameObject.activeSelf;

        float chrome = self.rect.width - viewport.rect.width - (barShown ? barWidth : 0f);
        window.SetMinWidth(widestButton + sideMargin * 2f + chrome + barWidth);
    }

    void Cycle(int direction)
    {
        if (termButtons.Count == 0) return;
        int index = selectedIndex;
        for (int i = 0; i < termButtons.Count; i++)
        {
            index = (index + direction + termButtons.Count) % termButtons.Count;
            if (termButtons[index].interactable)
            {
                Select(index);
                return;
            }
        }
    }

    void Select(int index)
    {
        selectedIndex = index;
        Button target = termButtons[index];
        EventSystem.current.SetSelectedGameObject(target.gameObject);
        ScrollToShow((RectTransform)target.transform);
        SyncButtonVisuals();
    }

    int IndexOfSelected()
    {
        GameObject sel = EventSystem.current.currentSelectedGameObject;
        return termButtons.FindIndex(b => b != null && b.gameObject == sel);
    }

    void ClearHighlight()
    {
        if (EventSystem.current != null && IndexOfSelected() >= 0)
            EventSystem.current.SetSelectedGameObject(null);
    }

    void DisableTerm(Button b)
    {
        b.interactable = false;
        if (strikeSprite == null) { SyncButtonVisuals(); return; }

        GameObject go = new GameObject("StrikeLine", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(b.transform, false);
        r.SetAsLastSibling();

        Image img = go.GetComponent<Image>();
        img.sprite = strikeSprite;
        img.type = Image.Type.Sliced;
        img.raycastTarget = false;
        img.SetNativeSize();
        float height = r.sizeDelta.y;

        r.anchorMin = new Vector2(0, 0.5f);
        r.anchorMax = new Vector2(1, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(0, height);
        r.anchoredPosition = Vector2.zero;

        go.GetComponent<LayoutElement>().ignoreLayout = true;

        SyncButtonVisuals();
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