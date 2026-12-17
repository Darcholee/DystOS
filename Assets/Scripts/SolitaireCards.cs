using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class SolitaireCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    public enum Suit { Hearts, Diamonds, Clubs, Spades }

    [Header("Identity (set at runtime)")]
    public Suit suit;
    public int rank = 1;          // 1 = Ace … 13 = King
    public bool faceUp;

    Image image;
    Sprite frontSprite;
    Sprite backSprite;

    public RectTransform Rect => (RectTransform)transform;
    public bool IsRed => suit == Suit.Hearts || suit == Suit.Diamonds;
    public SolitairePile Pile { get; set; }

    void Awake()
    {
        image = GetComponent<Image>();
        if (image == null) image = gameObject.AddComponent<Image>();
        image.raycastTarget = false;
    }

    public void Setup(Suit s, int r, Sprite front, Sprite back)
    {
        suit = s;
        rank = r;
        frontSprite = front;
        backSprite = back;
        SetFaceUp(false);
    }

    public void SetFaceUp(bool up)
    {
        faceUp = up;
        if (image == null) return;
        image.sprite = faceUp ? frontSprite : backSprite;
        image.enabled = image.sprite != null;
    }

    // Changes only the sprite shown, not the logical faceUp state.
    // Used by the waste pile, and by the deal / draw animations.
    public void SetFaceVisible(bool showFront)
    {
        if (image == null) return;
        image.sprite = showFront ? frontSprite : backSprite;
        image.enabled = image.sprite != null;
    }

    // Swaps the card back art. Only affects cards currently showing the back
    // (or nothing yet); face-up cards keep their face sprite.
    public void SetBackSprite(Sprite back)
    {
        Sprite oldBack = backSprite;
        backSprite = back;
        if (image == null) return;
        if (image.sprite == oldBack || image.sprite == null)
        {
            image.sprite = backSprite;
            image.enabled = image.sprite != null;
        }
    }

    public void SetInteractable(bool on)
    {
        if (image != null) image.raycastTarget = on;
    }

    public void OnBeginDrag(PointerEventData e) => SolitaireController.Instance?.BeginDragCard(this, e);
    public void OnDrag(PointerEventData e) => SolitaireController.Instance?.DragCards(e);
    public void OnEndDrag(PointerEventData e) => SolitaireController.Instance?.EndDragCard(e);

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left && e.clickCount == 2 && !e.dragging)
            SolitaireController.Instance?.TryAutoFoundation(this);
    }
}