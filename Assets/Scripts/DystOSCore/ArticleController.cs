using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ArticleController : MonoBehaviour
{
    class Token
    {
        public RectTransform rect;
        public Button button;
        public bool negative;
        public TermPair pair;
    }

    public static event System.Action OnArticleChanged;
    public static event System.Action<bool, TermPair, string> OnTermReplaced;
    public static event System.Action OnArticleConfirmed;

    [Header("Data")]
    [SerializeField] TermBank termBank;
    [SerializeField] HeadlineBank headlineBank;

    [Header("UI")]
    [SerializeField] TMP_Text heading;
    [SerializeField] ScrollRect scrollRect;
    [SerializeField] Sprite[] wordSprites;
    [SerializeField] Button negativeButtonPrefab;
    [SerializeField] Button positiveButtonPrefab;

    [Header("Article makeup")]
    [SerializeField] int totalTokens = 60;
    [SerializeField] int negativeCount = 4;
    [SerializeField] int positiveCount = 2;

    [Header("Loading effect")]
    [SerializeField] float revealDelayMin = 0.01f;
    [SerializeField] float revealDelayMax = 0.05f;

    [Header("Submission")]
    [SerializeField] float saveLoadingFlashDuration = 0.35f;

    [Header("Layout")]
    [SerializeField] float margin = 10f;
    [SerializeField] float wordSpacing = 6f;
    [SerializeField] float rowHeight = 20f;
    [SerializeField] float rowSpacing = 4f;
    [SerializeField] float headingSpacing = 12f;
    [SerializeField] float wordYOffset = 0f;
    [SerializeField] float termYOffset = 0f;
    [SerializeField] float pixelScale = 1f;
    [SerializeField] float buttonPadding = 8f;

    public string CurrentTheme { get; private set; }
    public string CurrentHeadline => heading != null ? heading.text : "";
    public int StartingNegatives { get; private set; }
    public int MaxPossibleScore => StartingNegatives * 2;

    public bool AutoAdvanceOnConfirm { get; set; } = true;

    readonly List<TermPair> activePairs = new List<TermPair>();
    public IReadOnlyList<TermPair> ActivePairs => activePairs;

    public int RemainingNegatives
    {
        get
        {
            int n = 0;
            foreach (Token t in tokens)
                if (t != null && t.button != null && t.negative && t.rect.gameObject.activeSelf) n++;
            return n;
        }
    }

    WindowController window;
    RectTransform content;
    RectTransform viewport;
    Sprite clearSprite;
    readonly List<Token> tokens = new List<Token>();
    Token selected;
    int revealed;
    Coroutine revealRoutine;
    Coroutine loadingFlash;
    bool submitted;
    bool hadFocus;
    float lastWidth = -1f;
    ArticleData pendingArticle;

    void Awake()
    {
        window = GetComponent<WindowController>();
        content = scrollRect.content;
        viewport = scrollRect.viewport;

        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.clear);
        tex.Apply();
        clearSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));

        heading.textWrappingMode = TextWrappingModes.Normal;

        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
    }

    void OnEnable()
    {
        hadFocus = false;
        ShortcutManager.OnNext += HandleNext;
        ShortcutManager.OnPrevious += HandlePrevious;
        ShortcutManager.OnPaste += HandlePaste;
        ShortcutManager.OnSave += HandleSave;
        ShortcutManager.OnConfirm += HandleConfirm;

        if (pendingArticle != null)
        {
            ArticleData data = pendingArticle;
            pendingArticle = null;
            LoadArticle(data);
        }
        else if (ArticleCycleManager.Instance != null && tokens.Count == 0)
        {
            ArticleData data = ArticleCycleManager.Instance.PeekCurrentArticle();
            if (data != null) LoadArticle(data);
        }
        else if (revealed < tokens.Count)
        {
            StartReveal();
        }
    }

    void OnDisable()
    {
        hadFocus = false;
        ShortcutManager.OnNext -= HandleNext;
        ShortcutManager.OnPrevious -= HandlePrevious;
        ShortcutManager.OnPaste -= HandlePaste;
        ShortcutManager.OnSave -= HandleSave;
        ShortcutManager.OnConfirm -= HandleConfirm;
        MouseController.Loading = false;
        loadingFlash = null;
        ClearHighlight();
    }

    void Update()
    {
        if (tokens.Count == 0) return;

        if (!Mathf.Approximately(UsableWidth(), lastWidth)) Layout();

        if (!IsFocused())
        {
            if (hadFocus) ClearHighlight();
            hadFocus = false;
            SyncButtonVisuals();
            return;
        }
        hadFocus = true;

        Token clicked = TokenFromSelection();
        if (clicked != null) selected = clicked;
        else if (selected != null) Select(selected);

        SyncButtonVisuals();
    }

    void SyncButtonVisuals()
    {
        GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        foreach (Token t in tokens)
        {
            if (t.button == null) continue;
            Image bg = t.button.targetGraphic as Image;
            if (bg != null) bg.enabled = (t.button.gameObject == sel);
        }
    }

    bool IsFocused() { return window == null || window.IsFocused; }

    public void RequestArticle(ArticleData data)
    {
        if (isActiveAndEnabled) LoadArticle(data);
        else pendingArticle = data;
    }

    public void NewArticle()
    {
        LoadArticle(GenerateRandomArticleData());
    }

    public ArticleData GenerateRandomArticleData()
    {
        ArticleData data = new ArticleData();

        data.theme = headlineBank.RandomThemeName();
        data.headline = headlineBank.RandomHeadline(data.theme);

        List<TermPair> pool = termBank.PairsForTheme(data.theme);
        if (pool.Count == 0)
        {
            pool = new List<TermPair>();
            foreach (TermTheme t in termBank.themes) pool.AddRange(t.pairs);
            if (pool.Count > 0)
                Debug.LogWarning("No term pairs found for theme '" + data.theme +
                                 "'. Check the theme names match in every bank.");
        }

        List<TermPair> shuffled = new List<TermPair>(pool);
        for (int i = shuffled.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
        }

        int neg = Mathf.Min(negativeCount, totalTokens, shuffled.Count);
        int pos = Mathf.Min(positiveCount, Mathf.Max(0, totalTokens - neg), shuffled.Count);

        data.startingNegatives = neg;

        List<string> termTexts = new List<string>();
        List<bool> termIsNegative = new List<bool>();
        List<TermPair> termPairs = new List<TermPair>();

        for (int i = 0; i < neg; i++)
        {
            TermPair pair = shuffled[i];
            termTexts.Add(pair.negative);
            termIsNegative.Add(true);
            termPairs.Add(pair);
            data.activePairs.Add(pair);
        }
        for (int i = 0; i < pos; i++)
        {
            TermPair pair = shuffled[(neg + i) % shuffled.Count];
            termTexts.Add(pair.positive);
            termIsNegative.Add(false);
            termPairs.Add(null);
        }

        if ((negativeCount > 0 || positiveCount > 0) && termTexts.Count == 0)
            Debug.LogWarning("No term pairs found in the term bank for theme '" + data.theme + "'.");

        List<int> slots = new List<int>();
        for (int i = 0; i < totalTokens; i++) slots.Add(i);
        for (int i = slots.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (slots[i], slots[j]) = (slots[j], slots[i]);
        }
        int[] slotTerm = new int[totalTokens];
        for (int i = 0; i < totalTokens; i++) slotTerm[i] = -1;
        for (int i = 0; i < termTexts.Count && i < totalTokens; i++) slotTerm[slots[i]] = i;

        for (int i = 0; i < totalTokens; i++)
        {
            ArticleToken tok = new ArticleToken();
            if (slotTerm[i] < 0)
            {
                tok.isWord = true;
                tok.wordSpriteIndex = wordSprites.Length > 0 ? Random.Range(0, wordSprites.Length) : -1;
            }
            else
            {
                int idx = slotTerm[i];
                tok.isWord = false;
                tok.text = termTexts[idx];
                tok.isNegative = termIsNegative[idx];
                tok.pair = termPairs[idx];
            }
            data.tokens.Add(tok);
        }

        return data;
    }

    public void LoadArticle(ArticleData data)
    {
        if (data == null) return;

        if (revealRoutine != null) StopCoroutine(revealRoutine);
        if (loadingFlash != null) { StopCoroutine(loadingFlash); loadingFlash = null; }

        foreach (Token t in tokens) Destroy(t.rect.gameObject);
        tokens.Clear();
        activePairs.Clear();
        selected = null;
        hadFocus = false;
        submitted = false;

        CurrentTheme = data.theme;
        StartingNegatives = data.startingNegatives;
        heading.text = data.headline;
        activePairs.AddRange(data.activePairs);

        foreach (ArticleToken tok in data.tokens)
        {
            if (tok.isWord) tokens.Add(MakeWordFromData(tok));
            else tokens.Add(MakeTerm(tok.text, tok.isNegative, tok.pair));
        }

        content.anchoredPosition = Vector2.zero;
        lastWidth = -1f;

        foreach (Token t in tokens) t.rect.gameObject.SetActive(false);
        revealed = 0;
        StartReveal();

        OnArticleChanged?.Invoke();
    }

    void StartReveal()
    {
        if (revealRoutine != null) StopCoroutine(revealRoutine);
        if (isActiveAndEnabled)
        {
            MouseController.Loading = true;
            revealRoutine = StartCoroutine(Reveal());
        }
    }

    IEnumerator Reveal()
    {
        while (revealed < tokens.Count)
        {
            tokens[revealed].rect.gameObject.SetActive(true);
            revealed++;
            yield return new WaitForSecondsRealtime(Random.Range(revealDelayMin, revealDelayMax));
        }
        revealRoutine = null;
        MouseController.Loading = false;
    }

    IEnumerator FlashLoading(float duration)
    {
        MouseController.Loading = true;
        yield return new WaitForSecondsRealtime(duration);
        MouseController.Loading = false;
        loadingFlash = null;
    }

    Token MakeWordFromData(ArticleToken tok)
    {
        GameObject go = new GameObject("Word", typeof(RectTransform), typeof(Image));
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(content, false);

        Image img = go.GetComponent<Image>();
        img.raycastTarget = false;
        TopLeft(r);

        if (tok.wordSpriteIndex >= 0 && tok.wordSpriteIndex < wordSprites.Length)
        {
            Sprite sprite = wordSprites[tok.wordSpriteIndex];
            img.sprite = sprite;
            r.sizeDelta = sprite.rect.size * pixelScale;
        }
        else if (wordSprites.Length > 0)
        {
            Sprite sprite = wordSprites[Random.Range(0, wordSprites.Length)];
            img.sprite = sprite;
            r.sizeDelta = sprite.rect.size * pixelScale;
        }
        else r.sizeDelta = new Vector2(30f, rowHeight);

        return new Token { rect = r };
    }

    Token MakeTerm(string term, bool negative, TermPair pair = null)
    {
        Button b = Instantiate(negative ? negativeButtonPrefab : positiveButtonPrefab, content);
        RectTransform r = (RectTransform)b.transform;
        float height = r.rect.height;

        TMP_Text label = b.GetComponentInChildren<TMP_Text>();
        label.text = term;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        float width = Mathf.Ceil(label.GetPreferredValues(term, Mathf.Infinity, Mathf.Infinity).x + buttonPadding * 2f);

        TopLeft(r);
        r.sizeDelta = new Vector2(width, height);

        Image bg = b.targetGraphic as Image;
        if (bg != null)
        {
            if (bg.sprite == null) bg.sprite = clearSprite;
            bg.enabled = false;
        }

        Token t = new Token { rect = r, button = b, negative = negative, pair = pair };
        b.onClick.AddListener(() =>
        {
            Select(t);
            if (window) window.BringToFront();
        });
        return t;
    }

    void TopLeft(RectTransform r)
    {
        r.anchorMin = r.anchorMax = new Vector2(0, 1);
        r.pivot = new Vector2(0, 1);
    }

    float UsableWidth()
    {
        float w = ((RectTransform)scrollRect.transform).rect.width;
        Scrollbar bar = scrollRect.verticalScrollbar;
        if (bar) w -= ((RectTransform)bar.transform).rect.width;
        return w;
    }

    void Layout()
    {
        float usable = UsableWidth();
        lastWidth = usable;

        RectTransform hr = heading.rectTransform;
        hr.anchorMin = hr.anchorMax = new Vector2(0, 1);
        hr.pivot = new Vector2(0, 1);
        float headingWidth = usable - margin * 2f;
        float headingHeight = heading.GetPreferredValues(heading.text, headingWidth, Mathf.Infinity).y;
        hr.sizeDelta = new Vector2(headingWidth, headingHeight);
        hr.anchoredPosition = new Vector2(margin, -margin);
        float top = margin + headingHeight + headingSpacing;

        float x = margin;
        int row = 0;
        foreach (Token t in tokens)
        {
            float w = t.rect.sizeDelta.x;
            float h = t.rect.sizeDelta.y;

            if (x > margin && x + w > usable - margin)
            {
                x = margin;
                row++;
            }

            float offset = t.button != null ? termYOffset : wordYOffset;
            float y = top + row * (rowHeight + rowSpacing) + (rowHeight - h) / 2f - offset;
            t.rect.anchoredPosition = new Vector2(Mathf.Round(x), -Mathf.Round(y));
            x += w + wordSpacing;
        }

        content.sizeDelta = new Vector2(0, top + (row + 1) * rowHeight + row * rowSpacing + margin);
    }

    void HandleNext() { if (IsFocused()) Cycle(1); }
    void HandlePrevious() { if (IsFocused()) Cycle(-1); }

    void HandleSave()
    {
        if (!IsFocused()) return;
        submitted = true;
        if (revealRoutine != null) return;
        if (loadingFlash != null) StopCoroutine(loadingFlash);
        loadingFlash = StartCoroutine(FlashLoading(saveLoadingFlashDuration));
    }

    void HandleConfirm()
    {
        if (!IsFocused() || !submitted) return;
        submitted = false;
        OnArticleConfirmed?.Invoke();
        if (AutoAdvanceOnConfirm) NewArticle();
    }

    void HandlePaste()
    {
        if (!IsFocused() || selected == null || string.IsNullOrEmpty(ShortcutManager.Clipboard)) return;
        ReplaceSelected(ShortcutManager.Clipboard);
        ShortcutManager.Clipboard = "";
    }

    public void ReplaceSelected(string term)
    {
        int index = tokens.IndexOf(selected);
        if (index < 0) return;

        Token oldToken = selected;
        bool wasNegative = oldToken.negative;
        TermPair oldPair = oldToken.pair;

        Destroy(selected.rect.gameObject);
        Token replacement = MakeTerm(term, false);
        tokens[index] = replacement;
        selected = null;

        OnTermReplaced?.Invoke(wasNegative, oldPair, term);

        Layout();
        Select(replacement);
    }

    List<Token> Terms()
    {
        List<Token> list = new List<Token>();
        foreach (Token t in tokens) if (t.button != null && t.rect.gameObject.activeSelf) list.Add(t);
        return list;
    }

    Token TokenFromSelection()
    {
        GameObject sel = EventSystem.current.currentSelectedGameObject;
        foreach (Token t in tokens)
            if (t.button != null && t.button.gameObject == sel) return t;
        return null;
    }

    void Cycle(int direction)
    {
        List<Token> terms = Terms();
        if (terms.Count == 0) return;

        int i = terms.IndexOf(selected);
        i = i < 0 ? (direction > 0 ? 0 : terms.Count - 1) : (i + direction + terms.Count) % terms.Count;
        Select(terms[i]);
    }

    void Select(Token t)
    {
        if (t == null) return;
        selected = t;
        EventSystem.current.SetSelectedGameObject(t.button.gameObject);
        ScrollToShow(t.rect);
    }

    void ClearHighlight()
    {
        if (EventSystem.current == null || selected == null || selected.button == null) return;
        if (EventSystem.current.currentSelectedGameObject == selected.button.gameObject)
            EventSystem.current.SetSelectedGameObject(null);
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