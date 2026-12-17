using UnityEngine;

[RequireComponent(typeof(Canvas))]
public class PixelPerfectCanvas : MonoBehaviour
{
    public int refWidth = 480, refHeight = 270;
    Canvas canvas;
    int lastW, lastH;

    void Awake() { canvas = GetComponent<Canvas>(); Apply(); }

    void Update()
    {
        if (Screen.width != lastW || Screen.height != lastH) Apply();
    }

    void Apply()
    {
        lastW = Screen.width; lastH = Screen.height;
        int scale = Mathf.Max(1, Mathf.Min(Screen.width / refWidth, Screen.height / refHeight));
        canvas.scaleFactor = scale;
    }
}