using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Put on the deck object. Plays the frames forward while the mouse is over this object
// (or any of its children), and backwards when the mouse leaves.
// Code driven like LanceALotRider: the sprite on the Image is swapped directly, no Animator.
[DisallowMultipleComponent]
[DefaultExecutionOrder(1000)]   // LateUpdate runs after WindowController has moved / snapped the window
public class SolitaireDeck : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Header("Animation (code driven)")]
    [Tooltip("The Image that shows the deck. Leave empty to use the Image on this object, or the first one on a child.")]
    [SerializeField] Image image;
    [Tooltip("Select all the frame sprites in the Project window and drag them onto the array name.")]
    [SerializeField] Sprite[] frames;
    [SerializeField] float fps = 20f;

    [Header("Selection")]
    [Tooltip("The Image holding the deck art (CardBackArt). Its sprite becomes the card back when this deck is clicked. " +
             "Leave empty to use the first child Image that is not the animated one.")]
    [SerializeField] Image backArt;

    [Header("Pixel Grid")]
    [Tooltip("Every frame, moves the Image so its bottom-left corner sits on a whole canvas unit. " +
             "Fixes a half-pixel offset coming from parents with odd sizes or centred pivots. " +
             "Only the position changes, never the size.")]
    [SerializeField] bool snapToPixelGrid = true;
    public enum SnapMode { Nearest, Up, Down }
    [Tooltip("Which way a half-pixel offset is pushed. Up = towards the top of the screen / right for X.")]
    [SerializeField] SnapMode snapX = SnapMode.Nearest;
    [SerializeField] SnapMode snapY = SnapMode.Up;

    bool hovering;
    float frame;      // 0 = first sprite, frames.Length - 1 = last sprite
    int shown = -1;   // index of the sprite currently displayed
    Canvas canvas;
    readonly Vector3[] corners = new Vector3[4];

    void Awake()
    {
        ResolveImages();
        if (image != null)
        {
            image.raycastTarget = true;   // needed so the mouse can hover it
            Canvas c = image.GetComponentInParent<Canvas>();
            canvas = c != null ? c.rootCanvas : null;
        }
        Show(0f);
    }

    // Safe to call before Awake (e.g. while the selection panel is still switched off).
    void ResolveImages()
    {
        if (image == null) image = GetComponent<Image>();
        if (image == null) image = GetComponentInChildren<Image>(true);
        if (backArt == null)
            foreach (Image im in GetComponentsInChildren<Image>(true))
                if (im != image) { backArt = im; break; }
    }

    // The deck art. It becomes the card back when this deck is picked.
    public Sprite CardBack
    {
        get { ResolveImages(); return backArt != null ? backArt.sprite : null; }
    }

    void OnDisable()
    {
        // No pointer-exit arrives when the object is switched off (e.g. window closed).
        hovering = false;
        Show(0f);
    }

    public void OnPointerEnter(PointerEventData e) { hovering = true; }
    public void OnPointerExit(PointerEventData e) { hovering = false; }

    // Picks this deck: closes the selection panel and re-deals with this deck's art as the card back.
    public void OnPointerClick(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        Sprite back = CardBack;
        if (back == null)
        {
            Debug.LogWarning("SolitaireDeck: no deck art sprite found on '" + name + "'.", this);
            return;
        }
        SolitaireController.Instance?.SelectDeck(back);
    }

    void Update()
    {
        if (frames == null || frames.Length < 2) return;

        float target = hovering ? frames.Length - 1 : 0f;
        if (Mathf.Approximately(frame, target)) return;

        // Reverses from wherever it currently is, so quick in/out doesn't jump.
        Show(Mathf.MoveTowards(frame, target, fps * Time.unscaledDeltaTime));
    }

    void LateUpdate()
    {
        if (!snapToPixelGrid || image == null || canvas == null) return;
        if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) return;

        float s = Mathf.Max(0.0001f, canvas.scaleFactor);
        RectTransform rt = image.rectTransform;
        rt.GetWorldCorners(corners);
        Vector3 bl = corners[0];

        Vector3 d = new Vector3(Snap(bl.x, s, snapX) - bl.x, Snap(bl.y, s, snapY) - bl.y, 0f);
        if (d.sqrMagnitude > 0.0001f) rt.position += d;
    }

    static float Snap(float v, float s, SnapMode mode)
    {
        float u = v / s;
        if (mode == SnapMode.Up) u = Mathf.Ceil(u - 0.001f);
        else if (mode == SnapMode.Down) u = Mathf.Floor(u + 0.001f);
        else u = Mathf.Round(u);
        return u * s;
    }

    void Show(float f)
    {
        frame = f;
        if (image == null || frames == null || frames.Length == 0) return;

        int idx = Mathf.Clamp(Mathf.RoundToInt(f), 0, frames.Length - 1);
        if (idx == shown) return;

        Sprite sp = frames[idx];
        if (sp == null) return;

        shown = idx;
        image.sprite = sp;
    }
}