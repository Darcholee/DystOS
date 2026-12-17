using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class ShortcutManager : MonoBehaviour
{
    public static event Action OnNext;
    public static event Action OnPrevious;
    public static event Action OnSwitchWindow;
    public static event Action OnCopy;
    public static event Action OnPaste;
    public static event Action OnSave;
    public static event Action OnConfirm;

    public static event Action OnUndo;
    public static event Action OnRedo;
    public static event Action OnNewGame;

    public static string Clipboard = "";

    // NEW: while true, Update() returns immediately and no shortcuts fire.
    // Used by SolitaireController during the deal, so the rest of the
    // "computer" is frozen alongside MouseController.Loading (which blocks
    // pointer input).
    public static bool InputBlocked { get; set; }

    bool swapChordWasHeld;

    public static void RaiseSwitchWindow() { OnSwitchWindow?.Invoke(); }

    void Update()
    {
        if (InputBlocked) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
        bool alt = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
        bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;

        bool swapChord = ctrl && alt;
        if (swapChord && !swapChordWasHeld)
            OnSwitchWindow?.Invoke();
        swapChordWasHeld = swapChord;

        if (kb.tabKey.wasPressedThisFrame && !ctrl && !alt)
        {
            if (shift) OnPrevious?.Invoke();
            else OnNext?.Invoke();
        }

        if (ctrl && kb.cKey.wasPressedThisFrame) OnCopy?.Invoke();
        if (ctrl && kb.vKey.wasPressedThisFrame) OnPaste?.Invoke();
        if (ctrl && kb.sKey.wasPressedThisFrame) OnSave?.Invoke();

        if (!ctrl && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            OnConfirm?.Invoke();

        if (ctrl && kb.zKey.wasPressedThisFrame) OnUndo?.Invoke();
        if (ctrl && kb.yKey.wasPressedThisFrame) OnRedo?.Invoke();
        if (ctrl && kb.nKey.wasPressedThisFrame) OnNewGame?.Invoke();
    }
}