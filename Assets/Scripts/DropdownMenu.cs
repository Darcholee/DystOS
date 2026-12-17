using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class DropdownMenu : MonoBehaviour
{
    [Header("Wiring")]
    [Tooltip("The button that toggles this menu. Leave empty: the Button on " +
             "this GameObject is used.")]
    [SerializeField] Button toggleButton;

    [Tooltip("The GameObject to show/hide. Its child Buttons close the menu " +
             "when clicked (see Close On Child Click).")]
    [SerializeField] GameObject menu;

    [Header("Behaviour")]
    [Tooltip("Close the menu when any Button inside it is clicked.")]
    [SerializeField] bool closeOnChildClick = true;

    [Tooltip("Close the menu when Escape is pressed.")]
    [SerializeField] bool closeOnEscape = true;

    [Tooltip("Opening this menu closes any other DropdownMenu that is " +
             "currently open.")]
    [SerializeField] bool closeOtherMenusOnOpen = true;

    [Tooltip("Start with the menu hidden.")]
    [SerializeField] bool startClosed = true;

    static readonly List<DropdownMenu> openMenus = new List<DropdownMenu>();

    Canvas canvas;
    bool menuActive;

    void Reset()
    {
        // Convenience: pre-fill the reference when added to a Button.
        toggleButton = GetComponent<Button>();
    }

    void Awake()
    {
        if (toggleButton == null) toggleButton = GetComponent<Button>();
        if (toggleButton == null)
        {
            Debug.LogError("DropdownMenu: no toggle button assigned, and no " +
                           "Button on this GameObject.", this);
            enabled = false;
            return;
        }

        if (menu == null)
        {
            Debug.LogError("DropdownMenu: no menu assigned.", this);
            enabled = false;
            return;
        }

        Canvas parent = menu.GetComponentInParent<Canvas>();
        canvas = parent != null ? parent.rootCanvas : null;

        toggleButton.onClick.AddListener(Toggle);

        if (closeOnChildClick)
        {
            foreach (Button b in menu.GetComponentsInChildren<Button>(true))
            {
                if (b == toggleButton) continue;
                b.onClick.AddListener(Close);
            }
        }

        menu.SetActive(!startClosed);
        menuActive = !startClosed;
        if (menuActive) openMenus.Add(this);
    }

    void OnDestroy()
    {
        openMenus.Remove(this);
    }

    public void Toggle()
    {
        if (menuActive) Close();
        else Open();
    }

    public void Open()
    {
        if (menuActive) return;

        if (closeOtherMenusOnOpen)
        {
            // Snapshot: Close() removes from the list.
            for (int i = openMenus.Count - 1; i >= 0; i--)
            {
                DropdownMenu other = openMenus[i];
                if (other != null && other != this) other.Close();
            }
        }

        menuActive = true;
        menu.SetActive(true);
        if (!openMenus.Contains(this)) openMenus.Add(this);
    }

    public void Close()
    {
        if (!menuActive) return;
        menuActive = false;
        menu.SetActive(false);
        openMenus.Remove(this);
    }

    void Update()
    {
        if (!menuActive) return;

        if (closeOnEscape && Keyboard.current != null
            && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;

        Vector2 screenPos = mouse.position.ReadValue();
        Camera cam = null;
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            cam = canvas.worldCamera;

        // Clicks on the toggle button are handled by its onClick (Toggle).
        if (RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)toggleButton.transform, screenPos, cam))
            return;

        // Clicks inside the menu keep it open (child buttons close it via
        // their own listener). Nothing else needed here.
        if (RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)menu.transform, screenPos, cam))
            return;

        // The menu's own rect can be smaller than its items (e.g. no layout/size fitter),
        // so also count a click on any visible child as inside the menu.
        foreach (RectTransform r in menu.GetComponentsInChildren<RectTransform>(false))
            if (RectTransformUtility.RectangleContainsScreenPoint(r, screenPos, cam))
                return;

        Close();
    }
}