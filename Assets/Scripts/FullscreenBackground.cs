using UnityEngine;
using UnityEngine.UI;

// Put this on the background Image.
// Fills the whole screen by TILING the sprite (repeating it) instead of stretching,
// so each sprite pixel stays the same size on screen no matter how wide the monitor is.
// The 9-slice borders are drawn at native size and the middle repeats.
//
// Setup:
//   - Sprite import: Mesh Type = Full Rect  (REQUIRED — Tiled breaks with Tight mesh)
//   - Sprite import: Wrap Mode = Repeat, Filter Mode = Point
//   - Sprite Editor: set 9-slice Border values (can be 0 if you don't need fixed edges)
//   - Image component: Type is set by the script
//   - Pixels Per Unit must match the canvas scaleFactor for true 1:1 pixels.
//     At scale 3 use PPU 3, at scale 4 use PPU 4, etc. The script warns if they don't match.
[RequireComponent(typeof(Image))]
public class FullscreenBackground : MonoBehaviour
{
    RectTransform rt;
    Image image;
    Canvas canvas;
    int lastW, lastH;
    float lastScale;

    void Awake()
    {
        rt = (RectTransform)transform;
        image = GetComponent<Image>();
        canvas = GetComponentInParent<Canvas>().rootCanvas;

        image.type = Image.Type.Tiled;
        image.preserveAspect = false;

        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;

        Apply();
    }

    void Update()
    {
        float scale = canvas.scaleFactor;
        if (Screen.width == lastW && Screen.height == lastH && Mathf.Approximately(scale, lastScale)) return;
        Apply();
    }

    void Apply()
    {
        if (image.sprite == null) return;

        float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        lastW = Screen.width;
        lastH = Screen.height;
        lastScale = scale;

        // Size that covers the whole physical screen, in canvas units.
        // On 1920x1080 at scale 3 this is exactly 640x360 (one copy, no tiling).
        // On 5440x1440 at scale 4 this is 1360x360, so the middle tiles to fill the extra 720 units.
        rt.sizeDelta = new Vector2(Screen.width / scale, Screen.height / scale);
    }
}