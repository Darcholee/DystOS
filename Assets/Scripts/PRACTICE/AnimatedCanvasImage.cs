using UnityEngine;
using UnityEngine.UI;

public class AnimatedCanvasImage : MonoBehaviour
{
    public Sprite[] frames;
    public float fps;

    Image image;

    void Start()
    {
        image = GetComponant<image>();
    }

    void Update()
    {
        image.sprite = frames[(int)(Time.time * fps) % frames.Length  
    }
}
