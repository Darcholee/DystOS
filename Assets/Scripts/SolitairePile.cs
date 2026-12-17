using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class SolitairePile : MonoBehaviour, IPointerClickHandler
{
    public enum PileType { Stock, Waste, Foundation, Tableau }

    [Header("Type")]
    [SerializeField] PileType pileType = PileType.Tableau;

    [Header("Layout Offsets (tableau)")]
    [Tooltip("Vertical offset between face-down cards in a tableau pile.")]
    [SerializeField] Vector2 faceDownOffset = new Vector2(0f, -10f);
    [Tooltip("Vertical offset between face-up cards in a tableau pile.")]
    [SerializeField] Vector2 faceUpOffset = new Vector2(0f, -25f);
    [Tooltip("Horizontal spacing for waste pile fanning.")]
    [SerializeField] float wasteFanSpacing = 10f;

    public PileType Type => pileType;
    public List<SolitaireCard> cards = new List<SolitaireCard>();
    public RectTransform Rect => (RectTransform)transform;
    public SolitaireCard TopCard => cards != null && cards.Count > 0 ? cards[cards.Count - 1] : null;

    void Awake()
    {
        Image img = GetComponent<Image>();
        if (img == null) img = gameObject.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0f);
        img.raycastTarget = true;
    }

    public void SetCardSize(Vector2 size)
    {
        if (size.x < 1f || size.y < 1f) return;
        Rect.sizeDelta = size;
    }

    public void AddCard(SolitaireCard card)
    {
        if (card == null) return;
        card.transform.SetParent(transform, false);
        cards.Add(card);
        card.Pile = this;
    }

    public void RemoveCard(SolitaireCard card)
    {
        if (card == null) return;
        if (cards.Remove(card)) card.Pile = null;
    }

    public void Layout()
    {
        if (cards == null) return;

        foreach (SolitaireCard c in cards)
        {
            if (c == null) continue;
            c.Rect.anchorMin = c.Rect.anchorMax = new Vector2(0.5f, 1f);
            c.Rect.pivot = new Vector2(0.5f, 1f);
        }

        switch (pileType)
        {
            case PileType.Waste: LayoutWaste(); break;
            case PileType.Tableau: LayoutStacked(true); break;
            default: LayoutStacked(false); break;
        }
        RefreshInteractability();
    }

    void LayoutStacked(bool useOffsets)
    {
        Vector2 pos = Vector2.zero;
        for (int i = 0; i < cards.Count; i++)
        {
            SolitaireCard c = cards[i];
            if (c == null) continue;
            c.Rect.anchoredPosition = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y));
            if (useOffsets)
                pos += c.faceUp ? faceUpOffset : faceDownOffset;
        }
    }

    void LayoutWaste()
    {
        int n = cards.Count;

        if (n == 1)
        {
            SolitaireCard c = cards[0];
            if (c != null)
            {
                c.Rect.anchoredPosition = Vector2.zero;
                c.SetFaceVisible(true);
            }
            return;
        }

        for (int i = 0; i < n; i++)
        {
            bool isTop = i == n - 1;
            SolitaireCard c = cards[i];
            if (c == null) continue;
            Vector2 p = isTop ? new Vector2(wasteFanSpacing, 0f) : Vector2.zero;
            c.Rect.anchoredPosition = new Vector2(Mathf.Round(p.x), Mathf.Round(p.y));
            c.SetFaceVisible(isTop);
        }
    }

    void RefreshInteractability()
    {
        int n = cards.Count;
        for (int i = 0; i < n; i++)
        {
            SolitaireCard c = cards[i];
            if (c == null) continue;
            bool on = false;
            switch (pileType)
            {
                case PileType.Stock: on = false; break;
                case PileType.Waste:
                case PileType.Foundation: on = (i == n - 1); break;
                case PileType.Tableau: on = c.faceUp; break;
            }
            c.SetInteractable(on);
        }
    }

    public bool ContainsScreenPoint(Vector2 screenPos, Camera cam)
    {
        if (RectTransformUtility.RectangleContainsScreenPoint(Rect, screenPos, cam)) return true;
        foreach (SolitaireCard c in cards)
            if (c != null && RectTransformUtility.RectangleContainsScreenPoint(c.Rect, screenPos, cam))
                return true;
        return false;
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (pileType == PileType.Stock)
            SolitaireController.Instance?.OnStockClicked();
    }
}