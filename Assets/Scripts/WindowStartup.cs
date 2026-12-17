using System.Collections.Generic;
using UnityEngine;

// Put this on the GameManager object.
//
// Purpose: keep the scene easy to edit by leaving closed windows inactive in
// the Editor. At play time (including in a build) this script runs first and
// ensures every WindowController's Awake/Start actually runs, regardless of
// the Editor's active state. Each WindowController then decides whether its
// own window opens or stays closed.
//
// Activation is deferred one frame inside WindowController.Awake, so sibling
// scripts (like SolitaireController) are also given a chance to initialise
// before the GameObject is switched off again.
[DefaultExecutionOrder(-300)]
public class WindowStartup : MonoBehaviour
{
    [Header("Auto Discovery")]
    [Tooltip("If true, every WindowController in the scene is activated at " +
             "play time even when its GameObject is inactive in the Editor. " +
             "This is the safest way to make windows work in a build; you no " +
             "longer need to list them below.")]
    [SerializeField] bool autoDiscoverWindows = true;

    [Header("Explicit Activation")]
    [Tooltip("Additional objects to activate. Use this for non-window UI " +
             "(e.g. the Taskbar) that you keep inactive in the Editor, or for " +
             "windows when autoDiscoverWindows is disabled.")]
    [SerializeField] List<GameObject> objectsToActivate = new List<GameObject>();

    [Header("Start Menu")]
    [Tooltip("Optional. Activated in Awake() so its scripts initialise, then " +
             "hidden again in Start() so the game starts with the menu closed.")]
    [SerializeField] GameObject startMenu;

    void Awake()
    {
        if (autoDiscoverWindows)
            ActivateAllWindows();

        foreach (GameObject go in objectsToActivate)
        {
            if (go == null)
            {
                Debug.LogWarning("WindowStartup: an entry in 'objectsToActivate' is null.", this);
                continue;
            }
            if (!go.activeSelf) go.SetActive(true);
        }

        if (startMenu != null && !startMenu.activeSelf)
            startMenu.SetActive(true);
    }

    void ActivateAllWindows()
    {
        WindowController[] windows = FindObjectsByType<WindowController>(FindObjectsInactive.Include);

        foreach (WindowController w in windows)
        {
            if (w == null) continue;

            GameObject go = w.gameObject;
            if (go.activeSelf) continue;

            if (!AllParentsActive(go.transform))
            {
                Debug.LogWarning(
                    $"WindowStartup: cannot activate '{go.name}' because one of " +
                    "its parents is inactive. Activate the parent first (add it " +
                    "to objectsToActivate, or enable it in the Editor).", w);
                continue;
            }

            go.SetActive(true);
        }
    }

    static bool AllParentsActive(Transform t)
    {
        t = t.parent;
        while (t != null)
        {
            if (!t.gameObject.activeSelf) return false;
            t = t.parent;
        }
        return true;
    }

    void Start()
    {
        if (startMenu != null && startMenu.activeSelf)
            startMenu.SetActive(false);
    }
}