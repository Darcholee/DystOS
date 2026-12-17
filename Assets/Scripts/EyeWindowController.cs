using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Execution order 1000 so our LateUpdate runs after WindowController's pixel
// snap, which lets us override the position for a frame to produce the jitter.
[DefaultExecutionOrder(1000)]
public class EyeWindowController : MonoBehaviour
{
    [Header("Parts")]
    [SerializeField] RectTransform eyeball;      // the eye, as big as it likes
    [SerializeField] RectTransform eyelid;       // sets the visible eye area

    [Header("Layering")]
    [SerializeField] bool stayOnTop = true;

    [Header("Eye movement")]
    [SerializeField] float maxOffset = 20f;
    [SerializeField] float reachDistance = 400f;
    [SerializeField] float stiffness = 120f;
    [SerializeField] float damping = 12f;
    [SerializeField] bool onlyWhenFocused = false;

    // NEW ─────────────────────────────────────────────────────────────────
    [Header("Window Vibration")]
    [Tooltip("Shake the whole window for a moment each time it opens. " +
             "Adds to the jump-scare feel.")]
    [SerializeField] bool vibrateOnActivate = true;
    [Tooltip("How long the shake lasts, in real seconds. 0 disables it.")]
    [SerializeField] float vibrateDuration = 0.5f;
    [Tooltip("How far the window can jump from its rest position, in canvas pixels. " +
             "Larger = more intense. 3-5 reads as a proper shake.")]
    [SerializeField] int vibratePixels = 3;
    [Tooltip("Average seconds between re-rolls. Smaller = faster. 0.02 is frantic.")]
    [SerializeField] float vibrateInterval = 0.02f;
    [Tooltip("How much each interval can vary. 0 = fixed rate, 1 = up to double or half.")]
    [Range(0f, 1f)]
    [SerializeField] float vibrateVariation = 0.4f;
    // ─────────────────────────────────────────────────────────────────────

    [Header("Auto show / hide (in-game minutes)")]
    [Tooltip("Turn the automatic open/close cycle on or off.")]
    [SerializeField] bool autoShowHide = true;

    [Tooltip("When the eye window is closed, it stays closed for a random number of in-game minutes between these two values, then opens again.")]
    [SerializeField] int minClosedMinutes = 3;
    [SerializeField] int maxClosedMinutes = 8;

    [Tooltip("After opening, the eye window stays open for a random number of in-game minutes between these two values, then closes again.")]
    [SerializeField] int minOpenMinutes = 1;
    [SerializeField] int maxOpenMinutes = 3;

    [Tooltip("Leave empty: auto-found in the scene if possible.")]
    [SerializeField] ClockController clock;

    WindowController window;
    bool raiseOnce;
    RectTransform area;
    Canvas canvas;
    Vector2 restPos;
    Vector2 velocity;
    EyeWindowTimer timer;

    Vector3 vibrateBasePos;
    bool vibrateBaseCaptured;
    float vibrateEndTime;
    Vector2 vibrateOffset;
    float vibrateTimer;
    float vibrateNextInterval;

    void Awake()
    {
        window = GetComponent<WindowController>();
        canvas = GetComponentInParent<Canvas>().rootCanvas;

        area = WindowController.CreateClipArea(eyelid, "EyeClip");

        eyeball.SetParent(area, true);
        restPos = eyeball.anchoredPosition;
    }

    void OnEnable()
    {
        raiseOnce = true;

        // NEW: start the shake each time the window opens.
        if (vibrateOnActivate && vibrateDuration > 0f)
        {
            vibrateEndTime = Time.unscaledTime + vibrateDuration;
            vibrateBaseCaptured = false;
            vibrateOffset = Vector2.zero;
            vibrateTimer = 0f;
            vibrateNextInterval = 0f;
        }
    }

    void OnDisable()
    {
        // If the window closes mid-shake, put it back where it belongs.
        if (vibrateEndTime > 0f && vibrateBaseCaptured)
            transform.position = vibrateBasePos;
        vibrateEndTime = 0f;
        vibrateBaseCaptured = false;
    }

    void LateUpdate()
    {
        HandleRaise();
        ApplyVibration();
    }

    void HandleRaise()
    {
        if (!stayOnTop && !raiseOnce) return;
        raiseOnce = false;

        bool isTop = transform.GetSiblingIndex() == transform.parent.childCount - 1;
        if (isTop) return;

        if (window != null) window.BringToFront();
        else transform.SetAsLastSibling();
    }

    // NEW ─────────────────────────────────────────────────────────────────
    void ApplyVibration()
    {
        if (vibrateEndTime <= 0f) return;

        if (Time.unscaledTime >= vibrateEndTime)
        {
            if (vibrateBaseCaptured)
                transform.position = vibrateBasePos;
            vibrateEndTime = 0f;
            vibrateBaseCaptured = false;
            vibrateOffset = Vector2.zero;
            return;
        }

        // Capture the base position on the first frame of vibration. Our
        // LateUpdate runs after WindowController's pixel snap (execution order
        // 1000 vs 0), so this value is already on the grid.
        if (!vibrateBaseCaptured)
        {
            vibrateBasePos = transform.position;
            vibrateBaseCaptured = true;
        }

        vibrateTimer += Time.unscaledDeltaTime;
        if (vibrateTimer >= vibrateNextInterval)
        {
            vibrateTimer = 0f;
            vibrateNextInterval = PerVibrateInterval();
            vibrateOffset = new Vector2(
                Random.Range(-vibratePixels, vibratePixels + 1),
                Random.Range(-vibratePixels, vibratePixels + 1));
        }

        transform.position = vibrateBasePos + new Vector3(vibrateOffset.x, vibrateOffset.y, 0f);
    }

    float PerVibrateInterval()
    {
        if (vibrateVariation <= 0f) return Mathf.Max(0.005f, vibrateInterval);
        float scale = 1f + Random.Range(-vibrateVariation, vibrateVariation);
        return Mathf.Max(0.005f, vibrateInterval * scale);
    }
    // ─────────────────────────────────────────────────────────────────────

    void Update()
    {
        Vector2 target = Vector2.zero;

        Mouse mouse = Mouse.current;
        bool follow = mouse != null && (!onlyWhenFocused || window == null || window.IsFocused);
        if (follow)
        {
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 centre = RectTransformUtility.WorldToScreenPoint(cam, area.TransformPoint(area.rect.center));

            Vector2 away = mouse.position.ReadValue() - centre;
            float distance = away.magnitude;
            if (distance > 0.01f)
            {
                float amount = 1f - Mathf.Exp(-distance / reachDistance);
                target = away / distance * maxOffset * amount;
            }
        }

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
        Vector2 offset = eyeball.anchoredPosition - restPos;
        velocity += ((target - offset) * stiffness - velocity * damping) * dt;
        eyeball.anchoredPosition = restPos + offset + velocity * dt;
    }

    void OnValidate()
    {
        if (minClosedMinutes < 0) minClosedMinutes = 0;
        if (maxClosedMinutes < minClosedMinutes) maxClosedMinutes = minClosedMinutes;
        if (minOpenMinutes < 0) minOpenMinutes = 0;
        if (maxOpenMinutes < minOpenMinutes) maxOpenMinutes = minOpenMinutes;

        if (vibratePixels < 0) vibratePixels = 0;
        if (vibrateInterval < 0.005f) vibrateInterval = 0.005f;
        if (vibrateDuration < 0f) vibrateDuration = 0f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void SpawnTimersForAllEyes()
    {
        EyeWindowController[] eyes = FindObjectsByType<EyeWindowController>(FindObjectsInactive.Include);

        foreach (EyeWindowController eye in eyes)
            eye.CreateTimer();
    }

    void CreateTimer()
    {
        if (timer != null || !autoShowHide) return;

        WindowController w = GetComponent<WindowController>();
        if (w == null)
        {
            Debug.LogWarning("EyeWindowController: no WindowController on this object. Auto show/hide disabled.", this);
            return;
        }

        ClockController c = clock != null ? clock
                                          : FindAnyObjectByType<ClockController>(FindObjectsInactive.Include);
        if (c == null)
        {
            Debug.LogWarning("EyeWindowController: no ClockController found. Auto show/hide disabled.", this);
            return;
        }

        GameObject root = GameObject.Find("_EyeWindowTimers");
        if (root == null) root = new GameObject("_EyeWindowTimers");

        GameObject go = new GameObject(name + "_Timer");
        go.transform.SetParent(root.transform, false);

        timer = go.AddComponent<EyeWindowTimer>();
        timer.Setup(w, c, minClosedMinutes, maxClosedMinutes, minOpenMinutes, maxOpenMinutes, gameObject.activeSelf);
    }
}

// ────────────────────────────────────────────────────────────────────────
// EyeWindowTimer: unchanged from before — it drives open/close via the clock.
// ────────────────────────────────────────────────────────────────────────
public class EyeWindowTimer : MonoBehaviour
{
    WindowController window;
    ClockController clock;
    int minClosed, maxClosed, minOpen, maxOpen;
    System.DateTime target;
    bool isOpen;

    public void Setup(WindowController window, ClockController clock,
                      int minClosed, int maxClosed, int minOpen, int maxOpen, bool startsOpen)
    {
        this.window = window;
        this.clock = clock;
        this.minClosed = minClosed;
        this.maxClosed = maxClosed;
        this.minOpen = minOpen;
        this.maxOpen = maxOpen;
        isOpen = startsOpen;
        ScheduleNext();
    }

    void ScheduleNext()
    {
        if (clock == null) return;

        int min = isOpen ? minOpen : minClosed;
        int max = isOpen ? maxOpen : maxClosed;
        if (max < min) max = min;

        int minutes = min == max ? min : Random.Range(min, max + 1);
        target = clock.Now.AddMinutes(minutes);
    }

    void Update()
    {
        if (window == null || clock == null) return;

        bool actualOpen = window.gameObject.activeSelf;
        if (actualOpen != isOpen)
        {
            isOpen = actualOpen;
            ScheduleNext();
        }

        if (clock.Now < target) return;

        isOpen = !isOpen;
        if (isOpen) window.Open();
        else window.Close();

        ScheduleNext();
    }
}