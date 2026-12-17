using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class WindowController : MonoBehaviour, IPointerDownHandler
{
    [System.Flags]
    public enum Edge { None = 0, Left = 1, Right = 2, Bottom = 4 }

    // ──────────────────────────────────────────────────────────────────
    //  STATE  (set this first: it decides how the window behaves)
    // ──────────────────────────────────────────────────────────────────
    [Header("State")]
    [Tooltip("Open automatically when the game starts. If false, the window " +
             "starts closed and is opened via desktop / start-menu / taskbar.")]
    [SerializeField] bool startOpen = false;

    [Tooltip("Fills the usable area and cannot be dragged, resized or " +
             "fullscreened. Minimise and close still work. Use for apps that " +
             "own the screen (e.g. Solitaire).")]
    [SerializeField] bool locked = false;

    [Tooltip("Window is always exactly at its minimum size. Can still be " +
             "dragged, minimised and closed, but not resized or fullscreened.")]
    [SerializeField] bool lockSize = false;

    [Tooltip("Excluded from focus calculations. Use for overlays that should " +
             "never steal focus (tooltips, HUD, etc.).")]
    [SerializeField] bool ignoreForFocus = false;

    // ──────────────────────────────────────────────────────────────────
    //  TOP BAR
    // ──────────────────────────────────────────────────────────────────
    [Header("Top Bar")]
    [Tooltip("Drag handle and button container.")]
    [SerializeField] RectTransform topBar;
    [SerializeField] Button minimiseButton;
    [SerializeField] Button fullscreenButton;
    [SerializeField] Button closeButton;

    // ──────────────────────────────────────────────────────────────────
    //  LAUNCHING
    // ──────────────────────────────────────────────────────────────────
    [Header("Launching")]
    [Tooltip("Optional desktop icon. Double-click to open.")]
    [SerializeField] Button desktopShortcut;
    [Tooltip("Optional start-menu entry. Click to open.")]
    [SerializeField] Button startMenuShortcut;
    [Tooltip("Prefab used for this window's taskbar icon.")]
    [SerializeField] Button taskbarButtonPrefab;
    [Tooltip("Max seconds between clicks to count as a double-click on the " +
             "desktop shortcut.")]
    [SerializeField] float doubleClickTime = 0.4f;

    // ──────────────────────────────────────────────────────────────────
    //  SIZING
    // ──────────────────────────────────────────────────────────────────
    [Header("Sizing")]
    [SerializeField] Vector2 minSize = new Vector2(300, 200);
    [Tooltip("Start at minSize instead of the size saved in the scene.")]
    [SerializeField] bool openAtMinSize = true;
    [Tooltip("Thickness (canvas units) of the invisible resize edges.")]
    [SerializeField] float edgeThickness = 8f;

    // ──────────────────────────────────────────────────────────────────
    //  PLAY AREA & SNAPPING
    // ──────────────────────────────────────────────────────────────────
    [Header("Play Area & Snapping")]
    [Tooltip("Optional area the window is clamped to. Empty = whole canvas " +
             "minus the taskbar.")]
    [SerializeField] RectTransform boundsArea;
    [SerializeField] bool snapToPixelGrid = true;
    [Tooltip("How close to an edge (screen pixels) the window must be to snap.")]
    [SerializeField] float snapMargin = 8f;

    // ──────────────────────────────────────────────────────────────────
    //  LOOK
    // ──────────────────────────────────────────────────────────────────
    [Header("Look")]
    [Tooltip("Leave empty: uses the Image on this GameObject.")]
    [SerializeField] Image background;
    [Tooltip("Sprite shown when the window does not have focus.")]
    [SerializeField] Sprite normalSprite;
    [Tooltip("Sprite shown when the window has focus.")]
    [SerializeField] Sprite selectedSprite;

    // ──────────────────────────────────────────────────────────────────
    //  SCROLL VIEWS
    // ──────────────────────────────────────────────────────────────────
    [Header("Scroll Views")]
    [Tooltip("When true, ScrollRect vertical scrollbars are always visible " +
             "and the viewport is shrunk to fit them.")]
    [SerializeField] bool permanentScrollbars = true;

    // ──────────────────────────────────────────────────────────────────
    //  CONTENT CLIPPING
    // ──────────────────────────────────────────────────────────────────
    [Header("Content Clipping")]
    [Tooltip("Optional. The object that holds everything inside the window frame " +
             "(e.g. WindowContent, or the Solitaire board). A RectMask2D is added " +
             "to it so nothing inside can be drawn or clicked outside its rect. " +
             "Size it to the inside of the frame. Tweak the mask's Padding if needed.")]
    [SerializeField] RectTransform contentArea;
    [Tooltip("Grows (negative) or shrinks (positive) the clip edges, in canvas pixels. " +
             "X = left, Y = bottom, Z = right, W = top. Use -1 on the sides if the clip cuts off an edge pixel.")]
    [SerializeField] Vector4 clipPadding = Vector4.zero;

    // ──────────────────────────────────────────────────────────────────
    //  FIRST OPEN LOADING
    // ──────────────────────────────────────────────────────────────────
    [Header("First Open Loading")]
    [Tooltip("Seconds the loading cursor shows and clicks are blocked the " +
             "first time this window is opened. 0 disables it.")]
    [SerializeField] float firstOpenLoadDuration = 0.5f;

    // ──────────────────────────────────────────────────────────────────
    //  DEFERRED INIT  (internal — do not change unless you have a reason)
    // ──────────────────────────────────────────────────────────────────
    [Header("Deferred Init")]
    [Tooltip("When a closed window is initialised so its scripts can run, " +
             "hide it for one frame to avoid a flash. Adds a temporary " +
             "CanvasGroup if one is not already present.")]
    [SerializeField] bool hideDuringDeferredInit = true;

    // ──────────────────────────────────────────────────────────────────
    //  DEBUG
    // ──────────────────────────────────────────────────────────────────
    [Header("Debug")]
    [SerializeField] bool showDebugOutlines = true;

    // ──────────────────────────────────────────────────────────────────
    //  Runtime
    // ──────────────────────────────────────────────────────────────────

    public bool IsLocked => locked;
    public bool IsSizeLocked => lockSize;
    public bool IsFullscreen => isFullscreen;

    public bool IgnoreForFocus
    {
        get => ignoreForFocus;
        set => ignoreForFocus = value;
    }

    public RectTransform BoundsArea
    {
        get => boundsArea;
        set => boundsArea = value;
    }

    static WindowController current;
    static WindowController previous;
    static readonly List<WindowController> all = new List<WindowController>();
    static readonly List<WindowController> mru = new List<WindowController>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void InitStatics()
    {
        all.Clear();
        mru.Clear();
        ShortcutManager.OnSwitchWindow -= SwitchToPrevious;
        ShortcutManager.OnSwitchWindow += SwitchToPrevious;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ActivateStartOpenWindows()
    {
        WindowController[] windows = FindObjectsByType<WindowController>(FindObjectsInactive.Include);

        foreach (WindowController w in windows)
        {
            if (w != null && w.startOpen && !w.awakeHasRun)
                w.gameObject.SetActive(true);
        }
    }

    RectTransform rt;
    Canvas canvas;
    Taskbar taskbar;
    bool isOpen;
    bool isMinimised;
    bool isFullscreen;
    enum Dock { None, Left, Right }
    Dock dock;
    bool isSnapped;
    Vector2 savedPos, savedSize;
    Vector2 grabOffset;
    float baseMinWidth;
    float lastDesktopClick = -10f;
    Vector2 dragSize, dragPos;

    bool awakeHasRun;
    bool firstOpenHandled;
    Coroutine firstOpenLoading;

    // Deferred init state
    CanvasGroup hiddenCanvasGroup;
    float hiddenCanvasGroupOriginalAlpha;

    readonly Vector3[] cornerBuffer = new Vector3[4];

    void Awake()
    {
        awakeHasRun = true;
        all.Add(this);

        rt = (RectTransform)transform;
        baseMinWidth = minSize.x;

        if (background == null) background = GetComponent<Image>();
        if (background == null) background = GetComponentInChildren<Image>();

        Canvas parentCanvas = GetComponentInParent<Canvas>();
        canvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
        if (canvas == null)
            Debug.LogWarning("WindowController: no parent Canvas found. " +
                             "Snapping and pixel-grid alignment are disabled.", this);

        taskbar = FindAnyObjectByType<Taskbar>();

        ClipContent(contentArea);

        RectTransform parent = rt.parent as RectTransform;
        if (parent == null)
        {
            Debug.LogError("WindowController: parent is not a RectTransform. " +
                           "Move the window under a UI Canvas.", this);
            return;
        }

        Vector2 size = rt.rect.size;
        Vector2 oldPivotPos = (Vector2)parent.InverseTransformPoint(rt.position)
                              - (new Vector2(0.5f, 0.5f) - parent.pivot) * parent.rect.size;
        Vector2 newPivot = new Vector2(0, 1);
        oldPivotPos += (newPivot - rt.pivot) * size;

        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = newPivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = oldPivotPos;

        if (openAtMinSize) rt.sizeDelta = minSize;
        else ClampToMinSize();

        if (lockSize)
        {
            rt.sizeDelta = minSize;
            if (fullscreenButton != null) fullscreenButton.interactable = false;
        }

        // Buttons
        if (minimiseButton != null) minimiseButton.onClick.AddListener(Minimise);
        else Debug.LogWarning("WindowController: minimiseButton is not assigned.", this);

        if (fullscreenButton != null) fullscreenButton.onClick.AddListener(ToggleFullscreen);
        else Debug.LogWarning("WindowController: fullscreenButton is not assigned.", this);

        if (closeButton != null) closeButton.onClick.AddListener(Close);
        else Debug.LogWarning("WindowController: closeButton is not assigned.", this);

        if (desktopShortcut != null) desktopShortcut.onClick.AddListener(DesktopShortcutClicked);
        if (startMenuShortcut != null) startMenuShortcut.onClick.AddListener(Open);

        // Top bar graphics / drag handle
        if (topBar != null)
        {
            if (topBar.GetComponent<Graphic>() == null)
            {
                Image img = topBar.gameObject.AddComponent<Image>();
                img.color = Color.clear;
                img.raycastTarget = true;
            }
            AddHandle(topBar.gameObject, Edge.None);
        }
        else Debug.LogWarning("WindowController: topBar is not assigned. " +
                              "The window cannot be dragged.", this);

        float barH = topBar != null ? topBar.rect.height : 0f;
        float t = edgeThickness;
        MakeEdge("Left", Edge.Left, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0), new Vector2(t, -barH));
        MakeEdge("Right", Edge.Right, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-t, 0), new Vector2(0, -barH));
        MakeEdge("Bottom", Edge.Bottom, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, t));
        MakeEdge("BottomLeft", Edge.Left | Edge.Bottom, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(t * 2, t * 2));
        MakeEdge("BottomRight", Edge.Right | Edge.Bottom, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-t * 2, 0), new Vector2(0, t * 2));

        if (startOpen)
        {
            isOpen = true;
            if (taskbar != null) taskbar.AddApp(this, taskbarButtonPrefab);
            if (!ignoreForFocus) TrackFocus();

            Vector2 p = rt.anchoredPosition;
            ClampPositionToArea(ref p, rt.sizeDelta);
            rt.anchoredPosition = p;

            BeginFirstOpenLoading();
            if (locked) ApplyLockedState();
        }
        else
        {
            // IMPORTANT: do NOT call gameObject.SetActive(false) here.
            // Doing so inside Awake interrupts the initialisation cycle and
            // can skip sibling components' Awake/Start (this is what broke
            // Solitaire in a build). Defer one frame instead.
            BeginDeferredDeactivation();
        }
    }

    // Stops everything inside 'area' from showing outside its rect (adds a RectMask2D).
    // Safe to call more than once. Other scripts can call it for their own areas.
    public void ClipContent(RectTransform area)
    {
        if (area == null) return;
        if (!area.TryGetComponent(out RectMask2D mask))
        {
            mask = area.gameObject.AddComponent<RectMask2D>();
            if (area == contentArea) mask.padding = clipPadding;
        }
    }

    // Creates a clip object with the same rect and sibling position as 'like', under the
    // same parent. Re-parent anything that should be clipped to the returned object.
    public static RectTransform CreateClipArea(RectTransform like, string name = "Clip")
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(RectMask2D));
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(like.parent, false);
        r.anchorMin = like.anchorMin;
        r.anchorMax = like.anchorMax;
        r.pivot = like.pivot;
        r.anchoredPosition = like.anchoredPosition;
        r.sizeDelta = like.sizeDelta;
        r.SetSiblingIndex(like.GetSiblingIndex());
        return r;
    }

    void BeginDeferredDeactivation()
    {
        if (hideDuringDeferredInit)
        {
            hiddenCanvasGroup = GetComponent<CanvasGroup>();
            if (hiddenCanvasGroup == null)
                hiddenCanvasGroup = gameObject.AddComponent<CanvasGroup>();
            hiddenCanvasGroupOriginalAlpha = hiddenCanvasGroup.alpha;
            hiddenCanvasGroup.alpha = 0f;
        }

        StartCoroutine(DeactivateDeferred());
    }

    IEnumerator DeactivateDeferred()
    {
        // Wait one frame so every Awake and Start on this object has run.
        yield return null;

        if (hiddenCanvasGroup != null)
            hiddenCanvasGroup.alpha = hiddenCanvasGroupOriginalAlpha;

        // Open() may have been called during that first frame (e.g. by a
        // sibling's Start). If so, leave the window alone.
        if (!isOpen)
            gameObject.SetActive(false);
    }

    void ApplyLockedState()
    {
        if (rt == null) return;

        Vector2 areaSize = UsableArea(out Vector2 areaTopLeft);
        rt.anchoredPosition = areaTopLeft;
        rt.sizeDelta = areaSize;
        isFullscreen = true;
        isSnapped = false;
        dock = Dock.None;
    }

    void OnDestroy()
    {
        all.Remove(this);
        mru.Remove(this);
    }

    void OnDisable()
    {
        if (firstOpenLoading != null)
        {
            StopCoroutine(firstOpenLoading);
            firstOpenLoading = null;
            MouseController.Loading = false;
        }
    }

    void Start()
    {
        RefreshScrollbarLayout();
    }

    public void RefreshScrollbarLayout()
    {
        if (!permanentScrollbars) return;
        foreach (ScrollRect sr in GetComponentsInChildren<ScrollRect>(true))
            KeepScrollbarVisible(sr);
    }

    public static void KeepScrollbarVisible(ScrollRect sr)
    {
        if (sr == null || sr.verticalScrollbar == null || sr.viewport == null) return;

        sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        RectTransform bar = (RectTransform)sr.verticalScrollbar.transform;
        float barWidth = Mathf.Approximately(bar.anchorMin.x, bar.anchorMax.x)
            ? bar.sizeDelta.x
            : bar.rect.width;

        RectTransform view = sr.viewport;
        view.anchorMin = Vector2.zero;
        view.anchorMax = Vector2.one;
        view.offsetMin = Vector2.zero;
        view.offsetMax = new Vector2(-(barWidth + sr.verticalScrollbarSpacing), 0f);
    }

    void Update()
    {
        if (background == null) return;
        Sprite want = IsFocused ? selectedSprite : normalSprite;
        if (want != null && background.sprite != want) background.sprite = want;
    }

    void LateUpdate()
    {
        if (!snapToPixelGrid) return;
        if (canvas == null || canvas.renderMode != RenderMode.ScreenSpaceOverlay) return;

        Vector2 size = rt.sizeDelta;
        Vector2 whole = new Vector2(Mathf.Round(size.x), Mathf.Round(size.y));
        if ((whole - size).sqrMagnitude > 0.0001f) rt.sizeDelta = whole;

        float s = Mathf.Max(0.0001f, canvas.scaleFactor);
        Vector3 w = rt.position;
        Vector3 g = new Vector3(Mathf.Round(w.x / s) * s, Mathf.Round(w.y / s) * s, w.z);
        if (((Vector2)(g - w)).sqrMagnitude > 0.0001f) rt.position = g;
    }

    public bool IsFocused
    {
        get
        {
            Transform parent = transform.parent;
            if (parent == null) return true;

            for (int i = transform.GetSiblingIndex() + 1; i < parent.childCount; i++)
            {
                Transform sibling = parent.GetChild(i);
                if (!sibling.gameObject.activeSelf) continue;
                WindowController w = sibling.GetComponent<WindowController>();
                if (w != null && w.ignoreForFocus) continue;
                return false;
            }
            return true;
        }
    }

    // NEW: true once the window has been "opened" (via startOpen, or via Open()),
    // and still true while minimised. False only after Close(). Other scripts use
    // this to tell a real open apart from WindowStartup's deferred initialisation.
    public bool IsOpen => isOpen;
    public bool IsMinimised => isMinimised;

    // NEW: cancel the generic "first open" loading indicator. Used by apps whose
    // own opening animation *is* the loading state, so the two don't fight over
    // MouseController.Loading.
    public void DisableFirstOpenLoading()
    {
        firstOpenLoadDuration = 0f;
        firstOpenHandled = true;
        if (firstOpenLoading != null)
        {
            StopCoroutine(firstOpenLoading);
            firstOpenLoading = null;
            MouseController.Loading = false;
        }
    }

    void DesktopShortcutClicked()
    {
        if (Time.unscaledTime - lastDesktopClick <= doubleClickTime)
        {
            lastDesktopClick = -10f;
            Open();
        }
        else
        {
            lastDesktopClick = Time.unscaledTime;
        }
    }

    public void Open()
    {
        if (!awakeHasRun) gameObject.SetActive(true);

        if (!isOpen)
        {
            isOpen = true;
            if (taskbar != null) taskbar.AddApp(this, taskbarButtonPrefab);
        }
        isMinimised = false;
        ClampToMinSize();
        gameObject.SetActive(true);
        BringToFront();

        Vector2 p = rt.anchoredPosition;
        ClampPositionToArea(ref p, rt.sizeDelta);
        rt.anchoredPosition = p;

        BeginFirstOpenLoading();
        if (locked) ApplyLockedState();
    }

    void BeginFirstOpenLoading()
    {
        if (firstOpenHandled || firstOpenLoadDuration <= 0f) return;
        firstOpenHandled = true;

        if (firstOpenLoading != null) StopCoroutine(firstOpenLoading);
        firstOpenLoading = StartCoroutine(FlashFirstOpenLoading());
    }

    IEnumerator FlashFirstOpenLoading()
    {
        yield return null;
        MouseController.Loading = true;
        yield return new WaitForSecondsRealtime(firstOpenLoadDuration);
        MouseController.Loading = false;
        firstOpenLoading = null;
    }

    public void Minimise()
    {
        if (mru.Count > 0 && mru[0] == this)
        {
            LeaveFront();

            int at = (mru.Count > 0 && !mru[0].isMinimised) ? 1 : 0;
            mru.Insert(Mathf.Min(at, mru.Count), this);
        }

        isMinimised = true;
        gameObject.SetActive(false);
    }

    public void Close()
    {
        LeaveFront();
        isOpen = false;
        isMinimised = false;
        gameObject.SetActive(false);
        if (taskbar != null) taskbar.RemoveApp(this);
    }

    public void TaskbarClicked()
    {
        if (isMinimised) Open();
        else if (IsFocused) Minimise();
        else BringToFront();
    }

    public void ToggleFullscreen()
    {
        if (locked || lockSize) return;

        if (!isFullscreen)
        {
            if (!isSnapped)
            {
                savedPos = rt.anchoredPosition;
                savedSize = rt.sizeDelta;
            }
            isSnapped = false;
            dock = Dock.None;

            Vector2 areaSize = UsableArea(out Vector2 areaTopLeft);
            rt.anchoredPosition = areaTopLeft;
            rt.sizeDelta = areaSize;
        }
        else
        {
            rt.anchoredPosition = savedPos;
            rt.sizeDelta = savedSize;

            Vector2 p = rt.anchoredPosition;
            ClampPositionToArea(ref p, rt.sizeDelta);
            rt.anchoredPosition = p;
        }
        isFullscreen = !isFullscreen;
    }

    public void BringToFront()
    {
        rt.SetAsLastSibling();

        Transform parent = rt.parent;
        int overlays = 0;
        for (int i = parent.childCount - 2; i >= 0; i--)
        {
            WindowController w = parent.GetChild(i).GetComponent<WindowController>();
            if (w != null && w.ignoreForFocus) overlays++;
            else break;
        }
        if (overlays > 0) rt.SetSiblingIndex(parent.childCount - 1 - overlays);

        if (!ignoreForFocus) TrackFocus();
    }

    void TrackFocus()
    {
        if (mru.Count > 0 && mru[0] == this) return;
        mru.Remove(this);
        mru.Insert(0, this);
    }

    void LeaveFront()
    {
        mru.Remove(this);
        int front = mru.FindIndex(w => w != null && !w.isMinimised);
        if (front > 0)
        {
            WindowController w = mru[front];
            mru.RemoveAt(front);
            mru.Insert(0, w);
        }
    }

    static void SwitchToPrevious()
    {
        if (mru.Count == 0) return;

        if (mru[0].isMinimised)
        {
            mru[0].Open();
            return;
        }

        for (int i = 1; i < mru.Count; i++)
        {
            WindowController w = mru[i];
            if (w != null && w.isOpen)
            {
                w.Open();
                return;
            }
        }
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (!ignoreForFocus) BringToFront();
    }

    void ClampToMinSize()
    {
        if (isFullscreen) return;
        if (lockSize) { rt.sizeDelta = minSize; return; }

        Vector2 size = rt.sizeDelta;
        size.x = Mathf.Max(size.x, minSize.x);
        size.y = Mathf.Max(size.y, minSize.y);
        rt.sizeDelta = size;
    }

    public void SetMinWidth(float width)
    {
        if (rt == null) rt = (RectTransform)transform;
        minSize.x = Mathf.Max(baseMinWidth, width);

        if (lockSize)
            rt.sizeDelta = minSize;
        else if (!isFullscreen && rt.sizeDelta.x < minSize.x)
            rt.sizeDelta = new Vector2(minSize.x, rt.sizeDelta.y);
    }

    Vector2 UsableArea(out Vector2 topLeft)
    {
        RectTransform parent = (RectTransform)rt.parent;

        if (boundsArea != null)
        {
            boundsArea.GetWorldCorners(cornerBuffer);
            Vector2 offset = (new Vector2(0.5f, 0.5f) - parent.pivot) * parent.rect.size;

            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector2 local = (Vector2)parent.InverseTransformPoint(cornerBuffer[i]) - offset;
                if (local.x < min.x) min.x = local.x;
                if (local.y < min.y) min.y = local.y;
                if (local.x > max.x) max.x = local.x;
                if (local.y > max.y) max.y = local.y;
            }

            topLeft = new Vector2(min.x, max.y);
            return max - min;
        }

        Vector2 size = parent.rect.size;
        if (taskbar != null) size.y -= taskbar.Height;
        topLeft = new Vector2(-parent.rect.width / 2f, parent.rect.height / 2f);
        return size;
    }

    void ClampPositionToArea(ref Vector2 pos, Vector2 size)
    {
        Vector2 areaSize = UsableArea(out Vector2 areaTopLeft);
        float areaLeft = areaTopLeft.x;
        float areaTop = areaTopLeft.y;
        float areaRight = areaLeft + areaSize.x;
        float areaBottom = areaTop - areaSize.y;

        float maxX = areaRight - size.x;
        pos.x = maxX < areaLeft ? areaLeft : Mathf.Clamp(pos.x, areaLeft, maxX);

        float minY = areaBottom + size.y;
        pos.y = minY > areaTop ? areaTop : Mathf.Clamp(pos.y, minY, areaTop);
    }

    void SnapTo(Vector2 topLeft, Vector2 size)
    {
        if (!isSnapped && !isFullscreen)
        {
            savedPos = rt.anchoredPosition;
            savedSize = rt.sizeDelta;
        }
        isSnapped = true;
        rt.anchoredPosition = topLeft;
        rt.sizeDelta = size;
    }

    void SnapHalf(bool right)
    {
        Vector2 area = UsableArea(out Vector2 topLeft);
        float areaLeft = topLeft.x;
        float areaRight = topLeft.x + area.x;

        float split = areaLeft + Mathf.Floor(area.x / 2f);
        WindowController other = DockedWindow(right ? Dock.Left : Dock.Right);
        if (other != null)
            split = right ? other.rt.anchoredPosition.x + other.rt.sizeDelta.x
                          : other.rt.anchoredPosition.x;

        float width = right ? areaRight - split : split - areaLeft;
        Vector2 size = Vector2.Max(new Vector2(width, area.y), minSize);
        float x = right ? areaRight - size.x : areaLeft;

        SnapTo(new Vector2(x, topLeft.y), size);
        dock = right ? Dock.Right : Dock.Left;
    }

    WindowController DockedWindow(Dock side)
    {
        foreach (WindowController w in all)
            if (w != this && w.dock == side && w.gameObject.activeSelf && !w.isFullscreen)
                return w;
        return null;
    }

    void SnapFullHeight()
    {
        Vector2 area = UsableArea(out Vector2 topLeft);
        SnapTo(new Vector2(rt.anchoredPosition.x, topLeft.y),
               new Vector2(rt.sizeDelta.x, area.y));
    }

    Vector2 PointerInParent(Vector2 screenPoint)
    {
        RectTransform parent = (RectTransform)rt.parent;
        Camera cam = (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            ? null : canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, cam, out Vector2 local);
        return local - (new Vector2(0.5f, 0.5f) - parent.pivot) * parent.rect.size;
    }

    public void BeginDrag(Edge edge, Vector2 pressScreen)
    {
        if (locked) return;
        if (lockSize && edge != Edge.None) return;

        if (edge != Edge.None)
        {
            isSnapped = false;
            dragSize = rt.sizeDelta;
            dragPos = rt.anchoredPosition;
            return;
        }

        dock = Dock.None;

        if (isFullscreen || isSnapped)
        {
            Vector2 p = PointerInParent(pressScreen);
            float fraction = Mathf.Clamp01((p.x - rt.anchoredPosition.x) / Mathf.Max(1f, rt.sizeDelta.x));

            isFullscreen = false;
            isSnapped = false;
            rt.sizeDelta = savedSize;
            rt.anchoredPosition = new Vector2(
                p.x - fraction * savedSize.x,
                p.y + (topBar != null ? topBar.rect.height : 0f) / 2f);
        }

        grabOffset = PointerInParent(pressScreen) - rt.anchoredPosition;
    }

    public void EndDrag(Edge edge, Vector2 pointerScreen)
    {
        if (locked || isFullscreen || lockSize) return;
        if (canvas == null) return;

        Vector2 areaSize = UsableArea(out Vector2 areaTopLeft);
        float areaLeft = areaTopLeft.x;
        float areaTop = areaTopLeft.y;
        float areaRight = areaLeft + areaSize.x;
        float areaBottom = areaTop - areaSize.y;
        float margin = snapMargin / Mathf.Max(0.0001f, canvas.scaleFactor);

        if (edge == Edge.None)
        {
            Vector2 pos = rt.anchoredPosition;
            Vector2 size = rt.sizeDelta;

            if (pos.y >= areaTop - margin) ToggleFullscreen();
            else if (pos.x <= areaLeft + margin) SnapHalf(false);
            else if (pos.x + size.x >= areaRight - margin) SnapHalf(true);
        }
        else if ((edge & Edge.Bottom) != 0)
        {
            float windowBottom = rt.anchoredPosition.y - rt.sizeDelta.y;
            if (windowBottom <= areaBottom + margin) SnapFullHeight();
        }
    }

    public void Drag(Edge edge, Vector2 screenDelta, Vector2 pointerScreen)
    {
        if (locked || isFullscreen) return;
        if (lockSize && edge != Edge.None) return;
        if (canvas == null) return;

        if (edge == Edge.None)
        {
            Vector2 newPos = PointerInParent(pointerScreen) - grabOffset;
            ClampPositionToArea(ref newPos, rt.sizeDelta);
            rt.anchoredPosition = newPos;
            return;
        }

        Vector2 d = screenDelta / canvas.scaleFactor;
        Vector2 size = dragSize;
        Vector2 pos = dragPos;

        if ((edge & Edge.Right) != 0)
            size.x = Mathf.Max(minSize.x, size.x + d.x);

        if ((edge & Edge.Left) != 0)
        {
            float newW = Mathf.Max(minSize.x, size.x - d.x);
            pos.x += size.x - newW;
            size.x = newW;
        }

        if ((edge & Edge.Bottom) != 0)
            size.y = Mathf.Max(minSize.y, size.y - d.y);

        dragSize = size;
        dragPos = pos;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    void MakeEdge(string name, Edge edge, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(rt, false);
        r.anchorMin = aMin;
        r.anchorMax = aMax;
        r.offsetMin = oMin;
        r.offsetMax = oMax;

        go.GetComponent<Image>().color = Color.clear;
        AddHandle(go, edge);
    }

    void AddHandle(GameObject go, Edge edge)
    {
        WindowHandle h = go.AddComponent<WindowHandle>();
        h.window = this;
        h.edge = edge;

        if (showDebugOutlines) AddDebugOverlay(go.transform);
    }

    void AddDebugOverlay(Transform target)
    {
        GameObject go = new GameObject("DebugOverlay", typeof(RectTransform), typeof(Image));
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(target, false);
        r.SetAsFirstSibling();
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;

        Image img = go.GetComponent<Image>();
        img.color = new Color(1f, 0f, 0f, 0.35f);
        img.raycastTarget = false;
    }
}

public class WindowHandle : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler,
                            IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [HideInInspector] public WindowController window;
    [HideInInspector] public WindowController.Edge edge;

    bool inside, dragging;

    CursorKind Kind()
    {
        if (edge == (WindowController.Edge.Left | WindowController.Edge.Bottom)) return CursorKind.ResizeDiagonalBL;
        if (edge == (WindowController.Edge.Right | WindowController.Edge.Bottom)) return CursorKind.ResizeDiagonalBR;
        if (edge == WindowController.Edge.Bottom) return CursorKind.ResizeVertical;
        if (edge == WindowController.Edge.Left || edge == WindowController.Edge.Right) return CursorKind.ResizeHorizontal;
        return CursorKind.Default;
    }

    public void OnPointerEnter(PointerEventData e)
    {
        inside = true;
        if (window == null) return;
        if (!window.IsLocked && !window.IsSizeLocked && !window.IsFullscreen)
            MouseController.Hover = Kind();
    }

    public void OnPointerExit(PointerEventData e)
    {
        inside = false;
        if (!dragging) MouseController.Hover = CursorKind.Default;
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (window == null || window.IsLocked) return;

        dragging = true;
        if (e.button == PointerEventData.InputButton.Left)
            window.BeginDrag(edge, e.pressPosition);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (window == null || window.IsLocked) return;

        dragging = false;
        if (!inside) MouseController.Hover = CursorKind.Default;
        if (e.button == PointerEventData.InputButton.Left)
            window.EndDrag(edge, e.position);
    }

    void OnDisable()
    {
        if (inside || dragging) MouseController.Hover = CursorKind.Default;
        inside = dragging = false;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (window != null && !window.IgnoreForFocus)
            window.BringToFront();
    }

    public void OnDrag(PointerEventData e)
    {
        if (window == null || window.IsLocked) return;
        if (e.button == PointerEventData.InputButton.Left)
            window.Drag(edge, e.delta, e.position);
    }
}