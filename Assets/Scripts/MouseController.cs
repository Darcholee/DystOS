using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum CursorKind { Default, Loading, ResizeHorizontal, ResizeVertical, ResizeDiagonalBL, ResizeDiagonalBR }

[System.Serializable]
public class CursorStyle
{
    public Sprite sprite;
    [Tooltip("Optional. If set, these sprites play in order (looping) instead of the single sprite above.")]
    public Sprite[] frames;
    public float fps = 12f;
    public Vector2 pivot = new Vector2(0, 1);

    public bool HasArt { get { return sprite != null || (frames != null && frames.Length > 0); } }

    public Sprite Current(float time)
    {
        if (frames == null || frames.Length == 0) return sprite;
        int i = fps > 0f ? Mathf.FloorToInt(time * fps) % frames.Length : 0;
        return frames[i] != null ? frames[i] : sprite;
    }
}

public class MouseController : MonoBehaviour
{
    public static CursorKind Hover = CursorKind.Default;

    static bool loading;
    static MouseController instance;

    public static bool Loading
    {
        get { return loading; }
        set
        {
            loading = value;
            if (instance != null && instance.clickBlocker != null)
                instance.clickBlocker.raycastTarget = value;
        }
    }

    [Header("Cursors")]
    [SerializeField] CursorStyle defaultCursor = new CursorStyle();
    [SerializeField] CursorStyle loadingCursor = new CursorStyle { pivot = new Vector2(0.5f, 0.5f) };
    [SerializeField] CursorStyle resizeHorizontal = new CursorStyle { pivot = new Vector2(0.5f, 0.5f) };
    [SerializeField] CursorStyle resizeVertical = new CursorStyle { pivot = new Vector2(0.5f, 0.5f) };
    [SerializeField] CursorStyle resizeDiagonalBR = new CursorStyle { pivot = new Vector2(0.5f, 0.5f) };
    [SerializeField] Canvas gameCanvas;
    [SerializeField] bool confineMouse = true;
    [SerializeField] float pixelScale = 1f;

    [Header("Confine Area")]
    [SerializeField] RectTransform confineArea;

    [Header("Movement")]
    [Tooltip("How many times per second the cursor's drawn position is updated. Lower = choppier. 0 or less = update every frame.")]
    [SerializeField] float cursorUpdateFPS = 30f;

    [Header("Trail")]
    [SerializeField] bool trailEnabled = false;
    [SerializeField] int trailLength = 5;
    [SerializeField] float trailInterval = 0.03f;
    [SerializeField] bool trailFade = true;

    Transform canvasTransform;
    Image cursorImage;
    Image clickBlocker;
    readonly List<Image> trailImages = new List<Image>();
    readonly List<Vector2> history = new List<Vector2>();
    CursorStyle shown;
    Sprite shownSprite;
    bool shownFlip;
    float animTime;
    float scale = 1f;
    float timer;
    float cursorUpdateTimer;

    readonly Vector3[] cornerBuffer = new Vector3[4];

    public void SetTrailEnabled(bool on) { trailEnabled = on; }
    public void SetTrailLength(int length) { trailLength = Mathf.Max(0, length); }
    public void SetConfineArea(RectTransform area) { confineArea = area; }

    void Awake()
    {
        loading = false;
        Hover = CursorKind.Default;

        GameObject canvasObject = new GameObject("MouseCursorCanvas", typeof(Canvas), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;
        canvasTransform = canvasObject.transform;

        clickBlocker = MakeImage("ClickBlocker");
        RectTransform blockerRt = clickBlocker.rectTransform;
        blockerRt.anchorMin = Vector2.zero;
        blockerRt.anchorMax = Vector2.one;
        blockerRt.offsetMin = Vector2.zero;
        blockerRt.offsetMax = Vector2.zero;
        clickBlocker.color = new Color(0f, 0f, 0f, 0f);
        clickBlocker.raycastTarget = false;

        cursorImage = MakeImage("Cursor");

        if (gameCanvas == null)
        {
            foreach (Canvas c in FindObjectsByType<Canvas>())
            {
                if (c != canvas && c.isRootCanvas) { gameCanvas = c; break; }
            }
        }

        if (confineMouse) Cursor.lockState = CursorLockMode.Confined;
        if (defaultCursor.sprite != null) Cursor.visible = false;

        instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    void OnApplicationFocus(bool focus)
    {
        if (focus && defaultCursor.sprite != null) Cursor.visible = false;
        if (focus && confineMouse) Cursor.lockState = CursorLockMode.Confined;
    }

    void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        Vector2 pos = mouse.position.ReadValue();
        pos = ClampToArea(mouse, pos);

        CursorKind kind = Hover != CursorKind.Default ? Hover : (Loading ? CursorKind.Loading : CursorKind.Default);
        CursorStyle style = StyleFor(kind);
        bool flip = kind == CursorKind.ResizeDiagonalBL && style == resizeDiagonalBR;

        float newScale = gameCanvas != null ? gameCanvas.rootCanvas.scaleFactor : 1f;
        bool scaleChanged = !Mathf.Approximately(newScale, scale);
        scale = newScale;

        // Animation restarts from the first frame whenever the cursor style changes.
        if (style != shown) animTime = 0f;
        else animTime += Time.unscaledDeltaTime;
        Sprite sprite = style.Current(animTime);

        if (style != shown || flip != shownFlip || scaleChanged || sprite != shownSprite)
        {
            shown = style;
            shownFlip = flip;
            shownSprite = sprite;
            ApplyStyle(cursorImage, style, sprite, flip);
            foreach (Image t in trailImages) ApplyStyle(t, style, sprite, flip);
        }

        float interval = cursorUpdateFPS > 0f ? 1f / cursorUpdateFPS : 0f;
        cursorUpdateTimer += Time.unscaledDeltaTime;
        if (cursorUpdateTimer < interval) return;

        float accumulated = cursorUpdateTimer;
        cursorUpdateTimer = 0f;

        cursorImage.rectTransform.anchoredPosition = pos;
        UpdateTrail(pos, accumulated);
    }

    Vector2 ClampToArea(Mouse mouse, Vector2 pos)
    {
        if (confineArea == null) return pos;

        confineArea.GetWorldCorners(cornerBuffer);

        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = RectTransformUtility.WorldToScreenPoint(null, cornerBuffer[i]);
            if (p.x < minX) minX = p.x;
            if (p.y < minY) minY = p.y;
            if (p.x > maxX) maxX = p.x;
            if (p.y > maxY) maxY = p.y;
        }

        Vector2 clamped = new Vector2(
            Mathf.Clamp(pos.x, minX, maxX),
            Mathf.Clamp(pos.y, minY, maxY));

        if (clamped != pos)
            mouse.WarpCursorPosition(clamped);

        return clamped;
    }

    CursorStyle StyleFor(CursorKind kind)
    {
        CursorStyle s;
        switch (kind)
        {
            case CursorKind.Loading: s = loadingCursor; break;
            case CursorKind.ResizeHorizontal: s = resizeHorizontal; break;
            case CursorKind.ResizeVertical: s = resizeVertical; break;
            case CursorKind.ResizeDiagonalBL:
            case CursorKind.ResizeDiagonalBR: s = resizeDiagonalBR; break;
            default: s = defaultCursor; break;
        }
        return s.HasArt ? s : defaultCursor;
    }

    void ApplyStyle(Image img, CursorStyle s, Sprite sp, bool flip)
    {
        img.sprite = sp;
        img.enabled = sp != null;
        if (sp == null) return;

        RectTransform r = img.rectTransform;
        r.pivot = s.pivot;
        r.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
        r.sizeDelta = sp.rect.size * scale * pixelScale;
    }

    void UpdateTrail(Vector2 pos, float delta)
    {
        int want = trailEnabled ? Mathf.Max(0, trailLength) : 0;

        while (trailImages.Count < want)
        {
            Image img = MakeImage("Trail");
            img.transform.SetAsFirstSibling();
            ApplyStyle(img, shown, shownSprite, shownFlip);
            trailImages.Add(img);
        }
        while (trailImages.Count > want)
        {
            int last = trailImages.Count - 1;
            Destroy(trailImages[last].gameObject);
            trailImages.RemoveAt(last);
        }

        if (want == 0)
        {
            history.Clear();
            return;
        }

        timer += delta;
        if (timer >= trailInterval)
        {
            timer = 0f;
            history.Insert(0, pos);
            while (history.Count > want) history.RemoveAt(history.Count - 1);
        }

        for (int k = 0; k < trailImages.Count; k++)
        {
            Image img = trailImages[k];
            bool has = k < history.Count && shownSprite != null;
            img.enabled = has;
            if (!has) continue;

            img.rectTransform.anchoredPosition = history[k];
            float alpha = trailFade ? 1f - (k + 1f) / (trailImages.Count + 1f) : 1f;
            img.color = new Color(1f, 1f, 1f, alpha);
        }
    }

    Image MakeImage(string objectName)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvasTransform, false);

        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = Vector2.zero;

        Image img = go.GetComponent<Image>();
        img.raycastTarget = false;
        return img;
    }
}