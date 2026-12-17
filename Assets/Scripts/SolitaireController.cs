using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class SolitaireController : MonoBehaviour
{
    public static SolitaireController Instance { get; private set; }

    // ──────────────────────────────────────────────────────────────────
    //  SETUP
    // ──────────────────────────────────────────────────────────────────
    [Header("Setup")]
    [Tooltip("The card template. Every card in the deck is cloned from this.")]
    [SerializeField] SolitaireCard cardPrefab;

    [Tooltip("Optional. If assigned, its onClick starts a new game.")]
    [SerializeField] Button newGameButton;

    // ──────────────────────────────────────────────────────────────────
    //  DECK SELECTION
    // ──────────────────────────────────────────────────────────────────
    [Header("Deck Selection")]
    [Tooltip("The panel holding the selectable decks (each with a SolitaireDeck). " +
             "Hidden when the game opens and on every new game.")]
    [SerializeField] GameObject deckSelectionPanel;
    [Tooltip("Optional. Its onClick opens / closes the deck selection panel " +
             "(e.g. a 'Decks' item in the drop-down menu).")]
    [SerializeField] Button deckSelectButton;
    [Tooltip("Optional. Card back used until a deck is picked. Empty = the first deck in the selection panel.")]
    [SerializeField] Sprite defaultCardBack;

    // ──────────────────────────────────────────────────────────────────
    //  CARD FACES (Ace → King, 13 each)
    // ──────────────────────────────────────────────────────────────────
    [Header("Card Faces (Ace → King)")]
    [SerializeField] Sprite[] heartsSprites = new Sprite[13];
    [SerializeField] Sprite[] diamondsSprites = new Sprite[13];
    [SerializeField] Sprite[] clubsSprites = new Sprite[13];
    [SerializeField] Sprite[] spadesSprites = new Sprite[13];

    // ──────────────────────────────────────────────────────────────────
    //  PILES
    // ──────────────────────────────────────────────────────────────────
    [Header("Piles")]
    [SerializeField] SolitairePile stockPile;
    [SerializeField] SolitairePile wastePile;
    [SerializeField] SolitairePile[] foundations = new SolitairePile[4];
    [SerializeField] SolitairePile[] tableau = new SolitairePile[7];

    // ──────────────────────────────────────────────────────────────────
    //  DEAL ANIMATION
    // ──────────────────────────────────────────────────────────────────
    [Header("Deal Animation")]
    [SerializeField] bool playDealAnimation = true;
    [Tooltip("How fast a card flies from the stock to its pile, in canvas units per second. " +
             "A set speed, so far piles take longer to reach than near ones.")]
    [SerializeField] float dealCardSpeed = 1200f;
    [Tooltip("Shortest gap, in seconds, between one card leaving and the next. When several cards fly at once the " +
             "gap is set by how far the previous card has travelled, and this stops very short trips from bunching up.")]
    [SerializeField] float dealStagger = 0.04f;
    [Tooltip("Seconds for a face-up card to flip during the deal. The next cards keep being dealt while it flips.")]
    [SerializeField] float dealFlipTime = 0.15f;
    [Tooltip("Most cards that can be flying at once (a card that is flipping doesn't count). The overlap eases up " +
             "through the passes: one card at the start of pass 1, two by the end of it, three by the end of pass 2, " +
             "and so on up to this cap. 1 = always one at a time.")]
    [SerializeField] int maxCardsInFlight = 3;
    [Range(0.01f, 1f)]
    [Tooltip("How much of each pass is spent easing up to one more card at once. 1 = ease through the whole pass " +
             "(smoothest). Smaller = hold the current level longer and ease in near the end. Near 0 = a sudden jump.")]
    [SerializeField] float rampShare = 1f;

    // ──────────────────────────────────────────────────────────────────
    //  DRAW ANIMATION
    // ──────────────────────────────────────────────────────────────────
    [Header("Draw Animation")]
    [SerializeField] bool playDrawAnimation = true;
    [SerializeField] float drawFlyTime = 0.14f;
    [SerializeField] float drawFlipTime = 0.15f;
    [SerializeField] float drawStagger = 0.03f;

    // ──────────────────────────────────────────────────────────────────
    //  TABLEAU REVEAL
    // ──────────────────────────────────────────────────────────────────
    [Header("Tableau Reveal")]
    [Tooltip("Flip duration when an exposed face-down tableau card turns over. " +
             "0 = use dealFlipTime.")]
    [SerializeField] float revealFlipTime = 0f;

    // ──────────────────────────────────────────────────────────────────
    //  ANIMATION CURVES (advanced)
    // ──────────────────────────────────────────────────────────────────
    [Header("Animation Curves")]
    [Tooltip("Position easing for every card move (deal + draw). " +
             "X = progress 0..1, Y = position 0..1. Straight line = constant speed.")]
    [SerializeField] AnimationCurve moveCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [Header("Double-click to foundation")]
    [Tooltip("Seconds the card takes to fly to its foundation when double-clicked. 0 = instant.")]
    [SerializeField] float autoMoveTime = 0.15f;

    [Tooltip("Flip shape for every card flip. X = progress 0..1, Y = horizontal " +
             "scale. Default goes 1 → 0 → 1 so the card rotates lengthwise.")]
    [SerializeField]
    AnimationCurve flipCurve = new AnimationCurve(
        new Keyframe(0f, 1f),
        new Keyframe(0.5f, 0f),
        new Keyframe(1f, 1f));

    [Tooltip("Deal speed multiplier for FACE-UP tableau cards, sampled against " +
             "overall deal progress 0..1. 1 = normal. Clamped to 0.05..20.")]
    [SerializeField] AnimationCurve dealSpeedCurve = AnimationCurve.Constant(0f, 1f, 1f);

    [Tooltip("Deal speed multiplier for FACE-DOWN tableau cards, sampled against " +
             "overall deal progress 0..1. 1 = normal. Clamped to 0.05..20.")]
    [SerializeField] AnimationCurve faceDownDealSpeedCurve = AnimationCurve.Constant(0f, 1f, 1f);

    // ──────────────────────────────────────────────────────────────────
    //  WIN ANIMATION
    // ──────────────────────────────────────────────────────────────────
    [Header("Win Animation")]
    [SerializeField] float bounceGravity = -2000f;
    [Tooltip("Fraction of velocity kept after each bounce (0.65 ≈ lively).")]
    [SerializeField] float bounceDamping = 0.65f;
    [Tooltip("After this many seconds, cards fall through the bottom.")]
    [SerializeField] float fallThroughAfter = 3.0f;
    [Tooltip("Seconds between each wave of four cards.")]
    [SerializeField] float waveInterval = 0.18f;

    // ──────────────────────────────────────────────────────────────────
    //  Runtime
    // ──────────────────────────────────────────────────────────────────

    WindowController window;
    Canvas canvas;
    RectTransform pileParent;
    RectTransform dragLayer;
    RectTransform winLayer;

    readonly List<SolitairePile> allPiles = new List<SolitairePile>();
    readonly List<SolitaireCard> deck = new List<SolitaireCard>();
    readonly List<SolitaireCard> dragCards = new List<SolitaireCard>();
    readonly Dictionary<SolitaireCard, Vector2> dragStartPositions = new Dictionary<SolitaireCard, Vector2>();

    SolitairePile dragSource;
    Vector2 dragStartPointerLocal;
    Snapshot pendingSnapshot;

    readonly Stack<Snapshot> undoStack = new Stack<Snapshot>();
    readonly Stack<Snapshot> redoStack = new Stack<Snapshot>();

    Sprite currentBackSprite;
    Sprite selectedBack;   // deck picked from the selection panel (null = use the default)
    bool gameWon;
    bool isAnimating;
    int dealFlying;     // cards currently flying to their pile
    int dealActive;     // cards still flying or flipping
    bool initialized;
    int bouncesRunning;

    // NEW: set on any deactivation while a game was live, so the next
    // OnEnable (when the window is really open) starts a fresh deal.
    bool needsNewGame;

    class Snapshot
    {
        public List<SolitaireCard>[] pileCards;
        public List<bool>[] pileFaceUps;
    }

    // ─────────────────────────── Unity lifecycle ───────────────────────────

    void Awake()
    {
        Instance = this;

        // WindowController may be on this GameObject OR on a parent (the
        // board is often a child of the window frame). Fall back to parent so
        // minimise/close detection still works when the reference is nested.
        window = GetComponent<WindowController>();
        if (window == null) window = GetComponentInParent<WindowController>();
        if (window == null)
            Debug.LogWarning("[Solit] No WindowController on this object or its " +
                             "parents. The game state will persist across every " +
                             "deactivation — the window will never auto-redeal.", this);

        Canvas parent = GetComponentInParent<Canvas>();
        canvas = parent != null ? parent.rootCanvas : null;

        CollectPiles();
        ResolvePileParent();
        ValidateSetup();

        if (newGameButton != null) newGameButton.onClick.AddListener(NewGame);
        if (deckSelectButton != null) deckSelectButton.onClick.AddListener(ToggleDeckSelection);
        SetDeckSelectionOpen(false);

        // The deal animation is the loading indicator for solitaire; stop
        // WindowController's generic first-open cursor so they don't fight.
        if (window != null) window.DisableFirstOpenLoading();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (deckSelectButton != null) deckSelectButton.onClick.RemoveListener(ToggleDeckSelection);
    }

    void Start()
    {
        if (EventSystem.current != null)
            EventSystem.current.pixelDragThreshold = 0;
    }

    void OnEnable()
    {
        ShortcutManager.OnUndo += HandleUndo;
        ShortcutManager.OnRedo += HandleRedo;
        ShortcutManager.OnNewGame += HandleNewGame;

        // Recover any leftover animation state from an interrupted deal/draw.
        if (isAnimating)
        {
            StopAllCoroutines();
            isAnimating = false;
            MouseController.Loading = false;
            ShortcutManager.InputBlocked = false;
        }

        // Only start a game when the window is actually open. On the very
        // first activation, WindowStartup activates closed windows so their
        // Awake/Start can run; the window is still closed then, and will be
        // deactivated again on the next frame. We must not start a deal in
        // that window, or it would immediately be interrupted.
        bool windowReallyOpen = window == null || window.IsOpen;
        if (windowReallyOpen && (needsNewGame || !initialized))
        {
            needsNewGame = false;
            NewGame();
        }
    }

    void OnDisable()
    {
        ShortcutManager.OnUndo -= HandleUndo;
        ShortcutManager.OnRedo -= HandleRedo;
        ShortcutManager.OnNewGame -= HandleNewGame;

        // IsOpen is the truth source: only Close() sets it false. Any other
        // deactivation (minimise, transient hide) leaves it true and should
        // keep the game state. If window is null we can't distinguish, so we
        // play it safe and keep the state — the user can still start a new
        // game via the New Game button.
        bool windowStillOpen = window == null || window.IsOpen;

        if (dragCards.Count > 0) ReturnToSource();

        if (initialized)
        {
            if (windowStillOpen)
            {
                // Minimised (or transient deactivation): preserve the game.
                // Snap any in-flight animation so cards don't get stuck in the
                // drag layer or mid-flip while the window is hidden.
                SnapToLogicalState();
            }
            else
            {
                // Closed: discard so the next open starts a fresh deal.
                needsNewGame = true;
                initialized = false;
                selectedBack = null;   // reopening starts with the default deck again
            }
        }

        StopAllCoroutines();

        isAnimating = false;
        gameWon = false;
        bouncesRunning = 0;
        pendingSnapshot = null;
        dragCards.Clear();
        dragSource = null;
        dragStartPositions.Clear();

        MouseController.Loading = false;
        ShortcutManager.InputBlocked = false;
    }

    // ─────────────────────────── Setup helpers ───────────────────────────

    void CollectPiles()
    {
        allPiles.Clear();
        if (stockPile != null) allPiles.Add(stockPile);
        if (wastePile != null) allPiles.Add(wastePile);
        if (foundations != null) foreach (var f in foundations) if (f != null) allPiles.Add(f);
        if (tableau != null) foreach (var t in tableau) if (t != null) allPiles.Add(t);
    }

    void ResolvePileParent()
    {
        if (pileParent != null) return;

        if (stockPile != null && stockPile.transform.parent is RectTransform sp) { pileParent = sp; return; }
        if (wastePile != null && wastePile.transform.parent is RectTransform wp) { pileParent = wp; return; }
        if (foundations != null)
            foreach (var f in foundations)
                if (f != null && f.transform.parent is RectTransform fp) { pileParent = fp; return; }
        if (tableau != null)
            foreach (var t in tableau)
                if (t != null && t.transform.parent is RectTransform tp) { pileParent = tp; return; }

        pileParent = (RectTransform)transform;
        Debug.LogWarning("[Solit] No pile assigned; using window as card parent. " +
                         "Assign at least one pile in the Inspector.", this);
    }

    void ValidateSetup()
    {
        if (cardPrefab == null)
            Debug.LogError("[Solit] cardPrefab is not assigned. Solitaire cannot start.", this);

        if (stockPile == null) Debug.LogWarning("[Solit] Stock pile is not assigned.", this);
        if (wastePile == null) Debug.LogWarning("[Solit] Waste pile is not assigned.", this);

        if (foundations == null || foundations.Length < 4)
            Debug.LogWarning($"[Solit] Expected 4 foundations, got {(foundations == null ? 0 : foundations.Length)}.", this);
        else for (int i = 0; i < foundations.Length; i++)
            if (foundations[i] == null) Debug.LogWarning($"[Solit] Foundation {i} is not assigned.", this);

        if (tableau == null || tableau.Length < 7)
            Debug.LogWarning($"[Solit] Expected 7 tableau piles, got {(tableau == null ? 0 : tableau.Length)}.", this);
        else for (int i = 0; i < tableau.Length; i++)
            if (tableau[i] == null) Debug.LogWarning($"[Solit] Tableau {i} is not assigned.", this);

        CheckSpriteArray(heartsSprites, "Hearts");
        CheckSpriteArray(diamondsSprites, "Diamonds");
        CheckSpriteArray(clubsSprites, "Clubs");
        CheckSpriteArray(spadesSprites, "Spades");
    }

    void CheckSpriteArray(Sprite[] a, string name)
    {
        if (a == null || a.Length < 13)
            Debug.LogWarning($"[Solit] {name} sprite array: expected 13 entries " +
                             $"for Ace..King, got {(a == null ? 0 : a.Length)}.", this);
    }

    // ─────────────────────────── Curve helpers ───────────────────────────

    static bool IsEssentiallyEmpty(AnimationCurve c)
    {
        if (c == null) return true;
        if (c.length == 0) return true;
        if (c.length == 1
            && Mathf.Approximately(c.keys[0].time, 0f)
            && Mathf.Approximately(c.keys[0].value, 0f)) return true;
        return false;
    }

    float EvalMove(float t) =>
        IsEssentiallyEmpty(moveCurve) ? t : moveCurve.Evaluate(t);

    float EvalFlip(float t) =>
        IsEssentiallyEmpty(flipCurve) ? Mathf.Abs(Mathf.Cos(t * Mathf.PI)) : flipCurve.Evaluate(t);

    float EvalDealSpeed(float t) =>
        IsEssentiallyEmpty(dealSpeedCurve) ? 1f : dealSpeedCurve.Evaluate(t);

    float EvalFaceDownDealSpeed(float t) =>
        IsEssentiallyEmpty(faceDownDealSpeedCurve) ? 1f : faceDownDealSpeedCurve.Evaluate(t);

    // ─────────────────────────── Deck setup ───────────────────────────

    Sprite PickBack()
    {
        if (selectedBack != null) return selectedBack;
        if (defaultCardBack != null) return defaultCardBack;

        // No explicit default: use the first deck in the selection panel.
        SolitaireDeck first = deckSelectionPanel != null
            ? deckSelectionPanel.GetComponentInChildren<SolitaireDeck>(true) : null;
        Sprite fromPanel = first != null ? first.CardBack : null;
        if (fromPanel != null) return fromPanel;

        Debug.LogWarning("[Solit] No default card back: assign Default Card Back, or put a SolitaireDeck " +
                         "in the Deck Selection Panel. Cards will have no back art.", this);
        return null;
    }

    void CreateDeck()
    {
        deck.Clear();

        if (cardPrefab == null)
        {
            Debug.LogError("[Solit] Cannot create deck: cardPrefab is null.", this);
            return;
        }

        var suits = new[] {
            SolitaireCard.Suit.Hearts, SolitaireCard.Suit.Diamonds,
            SolitaireCard.Suit.Clubs,  SolitaireCard.Suit.Spades
        };

        foreach (var s in suits)
            for (int r = 1; r <= 13; r++)
            {
                SolitaireCard c = Instantiate(cardPrefab, pileParent);
                c.Setup(s, r, SpriteFor(s, r), currentBackSprite);
                deck.Add(c);
            }
    }

    Sprite SpriteFor(SolitaireCard.Suit s, int rank)
    {
        int i = rank - 1;
        switch (s)
        {
            case SolitaireCard.Suit.Hearts: return Safe(heartsSprites, i);
            case SolitaireCard.Suit.Diamonds: return Safe(diamondsSprites, i);
            case SolitaireCard.Suit.Clubs: return Safe(clubsSprites, i);
            default: return Safe(spadesSprites, i);
        }
    }

    static Sprite Safe(Sprite[] a, int i) => a != null && i >= 0 && i < a.Length ? a[i] : null;

    void SizePilesToCards()
    {
        Vector2 cardSize = new Vector2(80f, 120f);
        if (cardPrefab != null)
        {
            Vector2 prefabSize = cardPrefab.Rect.sizeDelta;
            if (prefabSize.x > 1f && prefabSize.y > 1f) cardSize = prefabSize;
            else if (currentBackSprite != null) cardSize = currentBackSprite.rect.size;
        }
        foreach (var p in allPiles) p.SetCardSize(cardSize);
    }

    // ─────────────────────────── Deck selection ───────────────────────────

    public void ToggleDeckSelection()
    {
        if (deckSelectionPanel != null) SetDeckSelectionOpen(!deckSelectionPanel.activeSelf);
    }

    public void OpenDeckSelection() { SetDeckSelectionOpen(true); }
    public void CloseDeckSelection() { SetDeckSelectionOpen(false); }

    void SetDeckSelectionOpen(bool open)
    {
        if (deckSelectionPanel != null && deckSelectionPanel.activeSelf != open)
            deckSelectionPanel.SetActive(open);
    }

    // Called by SolitaireDeck when a deck is clicked: closes the panel and re-deals with that card back.
    public void SelectDeck(Sprite back)
    {
        if (back != null) selectedBack = back;
        SetDeckSelectionOpen(false);
        NewGame();
    }

    public void NewGame()
    {
        if (cardPrefab == null)
        {
            Debug.LogError("[Solit] Cannot start a new game without a cardPrefab.", this);
            return;
        }
        if (pileParent == null)
        {
            Debug.LogError("[Solit] Cannot start a new game without a card parent.", this);
            return;
        }

        StopAllCoroutines();
        isAnimating = false;
        MouseController.Loading = false;
        ShortcutManager.InputBlocked = false;

        gameWon = false;
        bouncesRunning = 0;
        pendingSnapshot = null;
        dragCards.Clear();
        dragSource = null;
        dragStartPositions.Clear();
        undoStack.Clear();
        redoStack.Clear();

        SetDeckSelectionOpen(false);
        currentBackSprite = PickBack();

        foreach (var p in allPiles) p.cards.Clear();

        if (deck.Count == 0) CreateDeck();
        SizePilesToCards();

        foreach (var c in deck)
        {
            if (c == null) continue;
            c.SetBackSprite(currentBackSprite);
            c.gameObject.SetActive(true);
            c.transform.SetParent(pileParent, false);
            c.Rect.localScale = Vector3.one;
            c.Rect.anchorMin = c.Rect.anchorMax = new Vector2(0.5f, 1f);
            c.Rect.pivot = new Vector2(0.5f, 1f);
        }

        for (int i = deck.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }

        int index = 0;

        // Tableau deal
        if (tableau != null)
        {
            for (int col = 0; col < tableau.Length && index < deck.Count; col++)
            {
                if (tableau[col] == null) continue;
                for (int row = 0; row <= col && index < deck.Count; row++)
                {
                    SolitaireCard c = deck[index++];
                    tableau[col].AddCard(c);
                    c.SetFaceUp(row == col);
                }
            }
        }

        // Remaining cards → stock
        while (index < deck.Count)
        {
            SolitaireCard c = deck[index++];
            c.SetFaceUp(false);
            if (stockPile != null) stockPile.AddCard(c);
            else Destroy(c.gameObject);
        }

        foreach (var p in allPiles) p.Layout();
        initialized = true;

        if (playDealAnimation) StartCoroutine(DealAnimation());
    }

    void SnapToLogicalState()
    {
        foreach (var p in allPiles)
        {
            if (p == null) continue;
            for (int i = 0; i < p.cards.Count; i++)
            {
                SolitaireCard c = p.cards[i];
                if (c == null) continue;
                c.transform.SetParent(p.transform, false);
                c.Rect.localScale = Vector3.one;
                c.SetFaceUp(c.faceUp);
            }
            p.Layout();
        }
    }

    // ─────────────────────────── Deal animation ───────────────────────────

    IEnumerator DealAnimation()
    {
        if (pileParent == null) yield break;

        isAnimating = true;
        MouseController.Loading = true;
        ShortcutManager.InputBlocked = true;

        RectTransform layer = GetDragLayer();
        Vector2 stockInLayer = StockPointInLayer(layer);

        var targets = new Dictionary<SolitaireCard, Vector2>();
        if (tableau != null)
            foreach (var pile in tableau)
                if (pile != null)
                    foreach (var card in pile.cards)
                        if (card != null) targets[card] = CardWorldCenterInLayer(card, layer);

        if (tableau != null)
        {
            foreach (var pile in tableau)
            {
                if (pile == null) continue;
                foreach (var card in pile.cards)
                {
                    if (card == null) continue;
                    card.transform.SetParent(layer, false);
                    card.Rect.anchorMin = card.Rect.anchorMax = new Vector2(0.5f, 0.5f);
                    card.Rect.pivot = new Vector2(0.5f, 0.5f);
                    card.Rect.anchoredPosition = stockInLayer;
                    card.Rect.localScale = Vector3.one;
                    card.SetFaceVisible(false);
                    card.gameObject.SetActive(false);
                }
            }
        }

        int totalToDeal = tableau != null ? tableau.Length * (tableau.Length + 1) / 2 : 0;
        int launched = 0;
        int cap = Mathf.Max(1, maxCardsInFlight);
        float lastLaunchTime = -1000f;
        float lastFlyT = 0f;
        dealFlying = 0;
        dealActive = 0;

        if (tableau != null)
        {
            for (int r = 0; r < tableau.Length; r++)
            {
                // "Overlap" is how many cards are in the air at once, as a smooth value instead of jumping
                // 1 -> 2 -> 3 between passes. It eases from r+1 up to r+2 through pass r (never past the cap).
                float overlapStart = Mathf.Min(r + 1, cap);
                float overlapEnd = Mathf.Min(r + 2, cap);
                float share = Mathf.Clamp(rampShare, 0.01f, 1f);
                int passCount = Mathf.Max(1, tableau.Length - r);
                int k = 0;

                for (int c = r; c < tableau.Length; c++)
                {
                    if (tableau[c] == null || r >= tableau[c].cards.Count) continue;
                    SolitaireCard card = tableau[c].cards[r];
                    if (card == null || !targets.ContainsKey(card)) continue;

                    bool isFaceUp = (r == c);
                    float progress = totalToDeal > 0 ? (float)launched / totalToDeal : 0f;

                    float rawSpeed = isFaceUp
                        ? EvalDealSpeed(progress)
                        : EvalFaceDownDealSpeed(progress);
                    float speedMult = Mathf.Clamp(rawSpeed, 0.05f, 20f);

                    float interval = dealStagger / speedMult;
                    float flipT = dealFlipTime / speedMult;

                    // A set speed: the flight takes as long as the distance needs.
                    float dist = Vector2.Distance(card.Rect.anchoredPosition, targets[card]);
                    float flyT = dist / (Mathf.Max(1f, dealCardSpeed) * speedMult);

                    float passPos = Mathf.Clamp01(((float)k / passCount - (1f - share)) / share);
                    float overlap = Mathf.Lerp(overlapStart, overlapEnd, Mathf.SmoothStep(0f, 1f, passPos));
                    int allowed = Mathf.Clamp(Mathf.CeilToInt(overlap - 0.001f), 1, cap);

                    // The next card leaves once the one before it is 1/overlap of the way there
                    // (half way for 2, a third for 3, in between while it eases up), but never sooner
                    // than Deal Stagger. A card that is flipping doesn't hold anything up.
                    while (dealFlying >= allowed ||
                           Time.unscaledTime < lastLaunchTime + Mathf.Max(lastFlyT / overlap, interval))
                        yield return null;

                    lastLaunchTime = Time.unscaledTime;
                    lastFlyT = flyT;

                    dealFlying++;
                    dealActive++;
                    card.gameObject.SetActive(true);
                    StartCoroutine(DealOne(card, targets[card], isFaceUp, flyT, flipT));
                    launched++;
                    k++;
                }
            }
        }

        // Let the last cards land and finish flipping before the piles take over.
        while (dealActive > 0) yield return null;

        if (tableau != null)
        {
            for (int c = 0; c < tableau.Length; c++)
            {
                if (tableau[c] == null) continue;
                for (int r = 0; r < tableau[c].cards.Count; r++)
                {
                    SolitaireCard card = tableau[c].cards[r];
                    if (card != null) card.transform.SetParent(tableau[c].transform, false);
                }
                tableau[c].Layout();
            }
        }

        ShortcutManager.InputBlocked = false;
        MouseController.Loading = false;
        isAnimating = false;
    }

    // One card's trip during the deal: fly to its spot, then flip if face-up.
    // The slot is freed on landing, so the next cards keep leaving while this one flips.
    IEnumerator DealOne(SolitaireCard card, Vector2 target, bool faceUp, float flyT, float flipT)
    {
        yield return TweenPosition(card.Rect, card.Rect.anchoredPosition, target, flyT);
        dealFlying--;

        if (faceUp) yield return FlipCard(card, flipT);
        dealActive--;
    }

    IEnumerator FlipCard(SolitaireCard card, float duration, bool reverseDirection = false)
    {
        if (card == null) yield break;

        if (duration <= 0f)
        {
            card.Rect.localScale = Vector3.one;
            card.Rect.localEulerAngles = Vector3.zero;
            card.SetFaceVisible(true);
            yield break;
        }

        float sign = reverseDirection ? -1f : 1f;
        float t = 0f;
        bool swapped = false;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float raw = Mathf.Clamp01(t / duration);
            float scaleAmount = EvalFlip(raw);

            // Rotate around the vertical (Y) axis. The angle is derived from
            // the flip curve so the visible width matches the old scale-based
            // behaviour exactly: visual width = cos(angle) = scaleAmount.
            // The sign selects which way the card rotates.
            float angle = Mathf.Acos(Mathf.Clamp01(scaleAmount)) * Mathf.Rad2Deg;
            card.Rect.localEulerAngles = new Vector3(0f, sign * angle, 0f);

            if (!swapped && raw >= 0.5f)
            {
                card.SetFaceVisible(true);
                swapped = true;
            }
            yield return null;
        }
        card.Rect.localEulerAngles = Vector3.zero;
        card.Rect.localScale = Vector3.one;
        card.SetFaceVisible(true);
    }

    IEnumerator TweenPosition(RectTransform rt, Vector2 start, Vector2 end, float duration)
    {
        if (rt == null) yield break;

        if (duration <= 0f)
        {
            rt.anchoredPosition = end;
            yield break;
        }

        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float raw = Mathf.Clamp01(t / duration);
            float k = EvalMove(raw);
            rt.anchoredPosition = Vector2.Lerp(start, end, k);
            yield return null;
        }
        rt.anchoredPosition = end;
    }

    // ─────────────────────────── Drag ───────────────────────────

    RectTransform GetDragLayer()
    {
        if (dragLayer != null) return dragLayer;
        var go = new GameObject("SolitaireDragLayer", typeof(RectTransform));
        dragLayer = (RectTransform)go.transform;
        dragLayer.SetParent(pileParent, false);
        dragLayer.anchorMin = Vector2.zero;
        dragLayer.anchorMax = Vector2.one;
        dragLayer.offsetMin = dragLayer.offsetMax = Vector2.zero;
        dragLayer.pivot = new Vector2(0.5f, 0.5f);
        dragLayer.SetAsLastSibling();
        return dragLayer;
    }

    RectTransform GetWinLayer()
    {
        if (winLayer != null) return winLayer;
        var go = new GameObject("SolitaireWinLayer", typeof(RectTransform));
        winLayer = (RectTransform)go.transform;
        winLayer.SetParent(pileParent, false);
        winLayer.anchorMin = Vector2.zero;
        winLayer.anchorMax = Vector2.one;
        winLayer.offsetMin = winLayer.offsetMax = Vector2.zero;
        winLayer.pivot = new Vector2(0.5f, 0.5f);
        winLayer.SetAsLastSibling();
        return winLayer;
    }

    Vector2 CardWorldCenterInLayer(SolitaireCard card, RectTransform layer)
    {
        if (card == null || layer == null) return Vector2.zero;
        Vector3 world = card.Rect.TransformPoint(card.Rect.rect.center);
        return layer.InverseTransformPoint(world);
    }

    Vector2 StockPointInLayer(RectTransform layer)
    {
        if (layer == null || stockPile == null) return Vector2.zero;

        SolitaireCard top = stockPile.TopCard;
        Vector3 world;
        if (top != null) world = top.Rect.TransformPoint(top.Rect.rect.center);
        else world = stockPile.Rect.TransformPoint(stockPile.Rect.rect.center);
        return layer.InverseTransformPoint(world);
    }

    public void BeginDragCard(SolitaireCard card, PointerEventData e)
    {
        if (!CanAct()) return;
        if (dragCards.Count > 0) return;
        if (card == null || card.Pile == null) return;

        if (window != null) window.BringToFront();

        SolitairePile source = card.Pile;
        List<SolitaireCard> moving = GetDraggableRun(source, card);
        if (moving == null || moving.Count == 0) return;

        pendingSnapshot = TakeSnapshot();

        dragSource = source;
        dragCards.AddRange(moving);

        foreach (var c in moving) source.RemoveCard(c);

        RectTransform layer = GetDragLayer();
        RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, e.position, UICamera(), out Vector2 localPointer);
        dragStartPointerLocal = localPointer;

        dragStartPositions.Clear();
        foreach (var c in moving)
        {
            c.transform.SetParent(layer, true);
            dragStartPositions[c] = c.Rect.anchoredPosition;
        }
    }

    public void DragCards(PointerEventData e)
    {
        if (dragCards.Count == 0) return;
        RectTransform layer = GetDragLayer();
        RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, e.position, UICamera(), out Vector2 localPointer);
        Vector2 delta = localPointer - dragStartPointerLocal;
        foreach (var c in dragCards)
            if (c != null) c.Rect.anchoredPosition = dragStartPositions[c] + delta;
    }

    public void EndDragCard(PointerEventData e)
    {
        if (dragCards.Count == 0) return;

        SolitairePile target = FindDropTarget(e.position);

        if (target != null && target != dragSource && CanDrop(dragCards, target))
        {
            PushUndo(pendingSnapshot);
            PerformDrop(target);
        }
        else
        {
            ReturnToSource();
        }

        dragCards.Clear();
        dragSource = null;
        dragStartPositions.Clear();
        pendingSnapshot = null;
    }

    // ─────────────────────── Double-click to foundation ───────────────────────

    // Called by SolitaireCard on a double click. Sends the card to a foundation pile if it fits.
    public void TryAutoFoundation(SolitaireCard card)
    {
        if (!CanAct() || dragCards.Count > 0) return;
        if (card == null || card.Pile == null) return;

        SolitairePile source = card.Pile;
        bool fromTableau = source.Type == SolitairePile.PileType.Tableau;
        bool fromWaste = source.Type == SolitairePile.PileType.Waste;
        if (!fromTableau && !fromWaste) return;
        if (card != source.TopCard) return;          // only the last card of a pile can go up
        if (fromTableau && !card.faceUp) return;

        var single = new List<SolitaireCard> { card };
        foreach (SolitairePile f in foundations)
        {
            if (f == null || !CanDrop(single, f)) continue;
            if (window != null) window.BringToFront();
            StartCoroutine(AutoMoveToFoundation(card, source, f, TakeSnapshot()));
            return;
        }
    }

    IEnumerator AutoMoveToFoundation(SolitaireCard card, SolitairePile source, SolitairePile target, Snapshot snap)
    {
        isAnimating = true;
        PushUndo(snap);

        source.RemoveCard(card);
        RectTransform layer = GetDragLayer();
        card.transform.SetParent(layer, true);
        card.transform.SetAsLastSibling();

        // The card's pivot sits at the top-centre of the pile when it is laid out there.
        Vector3 start = card.Rect.position;
        Vector3 end = target.Rect.TransformPoint(new Vector3(target.Rect.rect.center.x, target.Rect.rect.yMax, 0f));

        float t = 0f;
        while (t < autoMoveTime)
        {
            t += Time.unscaledDeltaTime;
            card.Rect.position = Vector3.Lerp(start, end, EvalMove(Mathf.Clamp01(t / autoMoveTime)));
            yield return null;
        }
        card.Rect.position = end;

        isAnimating = false;   // before PerformDrop, which may start its own reveal animation

        dragSource = source;
        dragCards.Clear();
        dragCards.Add(card);
        PerformDrop(target);
        dragCards.Clear();
        dragSource = null;
    }

    List<SolitaireCard> GetDraggableRun(SolitairePile pile, SolitaireCard card)
    {
        if (pile == null || card == null) return null;

        if (pile.Type == SolitairePile.PileType.Tableau)
        {
            if (!card.faceUp) return null;
            int idx = pile.cards.IndexOf(card);
            if (idx < 0) return null;
            for (int i = idx; i < pile.cards.Count - 1; i++)
                if (!ValidDescending(pile.cards[i], pile.cards[i + 1])) return null;
            return new List<SolitaireCard>(pile.cards.GetRange(idx, pile.cards.Count - idx));
        }

        if (card != pile.TopCard) return null;
        if (pile.Type == SolitairePile.PileType.Stock) return null;
        return new List<SolitaireCard> { card };
    }

    static bool ValidDescending(SolitaireCard above, SolitaireCard below)
        => above != null && below != null
        && above.faceUp && below.faceUp
        && above.rank == below.rank + 1
        && above.IsRed != below.IsRed;

    SolitairePile FindDropTarget(Vector2 screenPos)
    {
        foreach (var p in allPiles)
        {
            if (p == null || p == stockPile || p == wastePile) continue;
            if (p.ContainsScreenPoint(screenPos, UICamera())) return p;
        }
        return null;
    }

    bool CanDrop(List<SolitaireCard> cards, SolitairePile target)
    {
        if (cards == null || cards.Count == 0) return false;
        if (target == null) return false;

        if (target.Type == SolitairePile.PileType.Foundation)
        {
            if (cards.Count != 1) return false;
            SolitaireCard c = cards[0];
            if (c == null) return false;
            SolitaireCard top = target.TopCard;
            if (top == null) return c.rank == 1;
            return c.suit == top.suit && c.rank == top.rank + 1;
        }

        if (target.Type == SolitairePile.PileType.Tableau)
        {
            SolitaireCard c = cards[0];
            if (c == null) return false;
            SolitaireCard top = target.TopCard;
            if (top == null) return c.rank == 13;
            return top.faceUp && c.rank == top.rank - 1 && c.IsRed != top.IsRed;
        }

        return false;
    }

    void PerformDrop(SolitairePile target)
    {
        foreach (var c in dragCards)
        {
            if (c == null) continue;
            target.AddCard(c);
            c.transform.SetParent(target.transform, false);
        }
        target.Layout();

        SolitaireCard revealCard = null;
        SolitaireCard wasteRevealCard = null;
        if (dragSource != null)
        {
            SolitaireCard newTop = dragSource.TopCard;
            if (dragSource.Type == SolitairePile.PileType.Tableau
                && newTop != null && !newTop.faceUp)
            {
                revealCard = newTop;
            }
            else if (dragSource.Type == SolitairePile.PileType.Waste
                     && newTop != null)
            {
                wasteRevealCard = newTop;
            }
            dragSource.Layout();
        }

        if (revealCard != null) StartCoroutine(RevealAndCheckWin(revealCard));
        else if (wasteRevealCard != null) StartCoroutine(RevealWasteTop(wasteRevealCard));
        else CheckWin();
    }

    IEnumerator RevealAndCheckWin(SolitaireCard card)
    {
        yield return FlipRevealedCard(card);
        CheckWin();
    }

    IEnumerator FlipRevealedCard(SolitaireCard card)
    {
        if (card == null) yield break;

        isAnimating = true;
        card.faceUp = true;

        float duration = revealFlipTime > 0f ? revealFlipTime : dealFlipTime;
        card.SetFaceVisible(false);
        yield return FlipCard(card, duration);

        card.Pile?.Layout();
        isAnimating = false;
    }

    // NEW: turns the newly exposed top of the waste pile face up. Called
    // after a waste -> tableau/foundation drop. LayoutWaste() already set
    // this card to its front sprite, so hide it again and run the flip.
    IEnumerator RevealWasteTop(SolitaireCard card)
    {
        if (card == null) { CheckWin(); yield break; }

        isAnimating = true;
        card.SetFaceVisible(false);

        float duration = revealFlipTime > 0f ? revealFlipTime : drawFlipTime;
        yield return FlipCard(card, duration, reverseDirection: true);

        card.Pile?.Layout();
        isAnimating = false;
        CheckWin();
    }

    void ReturnToSource()
    {
        if (dragSource == null) return;
        foreach (var c in dragCards)
        {
            if (c == null) continue;
            dragSource.AddCard(c);
            c.transform.SetParent(dragSource.transform, false);
        }
        dragSource.Layout();
    }

    // ─────────────────────────── Stock / draw ───────────────────────────

    public void OnStockClicked()
    {
        if (!initialized || isAnimating || gameWon) return;
        if (stockPile == null || wastePile == null) return;

        if (window != null) window.BringToFront();

        Snapshot snap = TakeSnapshot();

        if (stockPile.cards.Count > 0)
        {
            int drawCount = Mathf.Min(3, stockPile.cards.Count);
            List<SolitaireCard> drawn = new List<SolitaireCard>();
            List<Vector3> startPivotWorld = new List<Vector3>();
            List<Vector3> startCenterWorld = new List<Vector3>();
            List<Vector3> endCenterWorld = new List<Vector3>();

            for (int i = 0; i < drawCount; i++)
            {
                SolitaireCard c = stockPile.TopCard;
                if (c == null) break;

                startPivotWorld.Add(c.Rect.position);
                startCenterWorld.Add(c.Rect.TransformPoint(c.Rect.rect.center));

                stockPile.RemoveCard(c);
                c.SetFaceUp(true);
                wastePile.cards.Add(c);
                c.Pile = wastePile;
                drawn.Add(c);
            }

            foreach (var c in drawn) c.transform.SetParent(wastePile.transform, false);
            wastePile.Layout();
            foreach (var c in drawn)
                endCenterWorld.Add(c.Rect.TransformPoint(c.Rect.rect.center));

            if (!playDrawAnimation)
            {
                stockPile.Layout();
                PushUndo(snap);
                return;
            }

            for (int i = 0; i < drawn.Count; i++)
            {
                drawn[i].transform.SetParent(stockPile.transform, false);
                drawn[i].Rect.anchorMin = drawn[i].Rect.anchorMax = new Vector2(0.5f, 1f);
                drawn[i].Rect.pivot = new Vector2(0.5f, 1f);
                drawn[i].Rect.position = startPivotWorld[i];
                drawn[i].SetFaceVisible(false);
            }

            PushUndo(snap);
            StartCoroutine(DrawAnimation(drawn, startCenterWorld, endCenterWorld));
        }
        else if (wastePile.cards.Count > 0)
        {
            List<SolitaireCard> waste = new List<SolitaireCard>(wastePile.cards);
            wastePile.cards.Clear();
            for (int i = waste.Count - 1; i >= 0; i--)
            {
                SolitaireCard c = waste[i];
                if (c == null) continue;
                c.SetFaceUp(false);
                stockPile.AddCard(c);
            }
            stockPile.Layout();
            wastePile.Layout();
            PushUndo(snap);
        }
    }

    IEnumerator DrawAnimation(List<SolitaireCard> drawn, List<Vector3> startCenterWorld, List<Vector3> endCenterWorld)
    {
        if (drawn == null || drawn.Count == 0) yield break;

        isAnimating = true;
        RectTransform layer = GetDragLayer();

        for (int i = 0; i < drawn.Count; i++)
        {
            SolitaireCard card = drawn[i];
            if (card == null) continue;

            bool isTop = (i == drawn.Count - 1);

            Vector2 startLocal = layer.InverseTransformPoint(startCenterWorld[i]);
            Vector2 endLocal = layer.InverseTransformPoint(endCenterWorld[i]);

            card.transform.SetParent(layer, false);
            card.Rect.anchorMin = card.Rect.anchorMax = new Vector2(0.5f, 0.5f);
            card.Rect.pivot = new Vector2(0.5f, 0.5f);
            card.Rect.anchoredPosition = startLocal;

            yield return TweenPosition(card.Rect, startLocal, endLocal, drawFlyTime);

            if (isTop) yield return FlipCard(card, drawFlipTime, reverseDirection: true);
            else yield return new WaitForSecondsRealtime(drawStagger);
        }

        foreach (var c in drawn)
            if (c != null) c.transform.SetParent(wastePile.transform, false);

        stockPile?.Layout();
        wastePile?.Layout();

        isAnimating = false;
    }

    // ─────────────────────────── Undo / Redo ───────────────────────────

    Snapshot TakeSnapshot()
    {
        var s = new Snapshot
        {
            pileCards = new List<SolitaireCard>[allPiles.Count],
            pileFaceUps = new List<bool>[allPiles.Count]
        };
        for (int i = 0; i < allPiles.Count; i++)
        {
            var p = allPiles[i];
            s.pileCards[i] = new List<SolitaireCard>(p.cards);
            s.pileFaceUps[i] = new List<bool>();
            foreach (var c in p.cards) s.pileFaceUps[i].Add(c != null && c.faceUp);
        }
        return s;
    }

    void RestoreSnapshot(Snapshot s)
    {
        if (s == null) return;
        for (int i = 0; i < allPiles.Count && i < s.pileCards.Length; i++)
        {
            SolitairePile p = allPiles[i];
            p.cards.Clear();
            for (int j = 0; j < s.pileCards[i].Count; j++)
            {
                SolitaireCard c = s.pileCards[i][j];
                if (c == null) continue;
                c.gameObject.SetActive(true);
                c.transform.SetParent(p.transform, false);
                c.Pile = p;
                c.Rect.localScale = Vector3.one;
                c.SetFaceUp(s.pileFaceUps[i][j]);
                p.cards.Add(c);
            }
            p.Layout();
        }
    }

    void PushUndo(Snapshot s)
    {
        if (s == null) return;
        undoStack.Push(s);
        redoStack.Clear();
    }

    void Undo()
    {
        if (undoStack.Count == 0) return;
        redoStack.Push(TakeSnapshot());
        RestoreSnapshot(undoStack.Pop());
        gameWon = false;
    }

    void Redo()
    {
        if (redoStack.Count == 0) return;
        undoStack.Push(TakeSnapshot());
        RestoreSnapshot(redoStack.Pop());
        CheckWin();
    }

    // ─────────────────────────── Win ───────────────────────────

    void CheckWin()
    {
        if (gameWon) return;
        foreach (var f in foundations)
            if (f == null || f.cards.Count != 13) return;
        gameWon = true;
        StartCoroutine(WinAnimation());
    }

    IEnumerator WinAnimation()
    {
        isAnimating = true;
        RectTransform layer = GetWinLayer();
        bouncesRunning = 0;

        for (int wave = 0; wave < 13; wave++)
        {
            foreach (var f in foundations)
            {
                if (f == null || f.cards.Count == 0) continue;
                SolitaireCard c = f.cards[f.cards.Count - 1];
                if (c == null) continue;
                f.RemoveCard(c);
                c.transform.SetParent(layer, true);
                c.Rect.anchorMin = c.Rect.anchorMax = new Vector2(0.5f, 0.5f);
                c.Rect.pivot = new Vector2(0.5f, 0.5f);
                bouncesRunning++;
                StartCoroutine(BounceCard(c));
            }
            yield return new WaitForSecondsRealtime(waveInterval);
        }

        foreach (var f in foundations) f?.Layout();

        while (bouncesRunning > 0) yield return null;
        isAnimating = false;
    }

    IEnumerator BounceCard(SolitaireCard card)
    {
        if (card == null) { bouncesRunning--; yield break; }

        RectTransform layer = GetWinLayer();
        Vector2 pos = card.Rect.anchoredPosition;
        Vector2 vel = new Vector2(Random.Range(-600f, 600f), Random.Range(600f, 1000f));

        Vector2 half = layer.rect.size * 0.5f;
        float left = -half.x + card.Rect.sizeDelta.x * 0.5f;
        float right = half.x - card.Rect.sizeDelta.x * 0.5f;
        float bottom = -half.y;
        float top = half.y;

        float elapsed = 0f;
        while (elapsed < 8f)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            elapsed += dt;

            vel.y += bounceGravity * dt;
            pos += vel * dt;

            if (pos.x < left) { pos.x = left; vel.x = -vel.x * bounceDamping; }
            if (pos.x > right) { pos.x = right; vel.x = -vel.x * bounceDamping; }

            if (elapsed < fallThroughAfter)
            {
                if (pos.y < bottom) { pos.y = bottom; vel.y = -vel.y * bounceDamping; }
            }

            card.Rect.anchoredPosition = pos;

            if (pos.y < bottom - 800f) break;
            if (pos.y > top + 800f) break;
            yield return null;
        }

        card.gameObject.SetActive(false);
        bouncesRunning--;
    }

    // ─────────────────────────── Helpers ───────────────────────────

    bool IsFocused() => window == null || window.IsFocused;
    bool CanAct() => initialized && IsFocused() && !isAnimating && !gameWon;

    void HandleUndo() { if (initialized && IsFocused() && !isAnimating) Undo(); }
    void HandleRedo() { if (initialized && IsFocused() && !isAnimating) Redo(); }
    void HandleNewGame() { if (initialized && IsFocused()) NewGame(); }

    Camera UICamera() => canvas == null ? null
        : (canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera);
}