using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Taskbar : MonoBehaviour
{
    [Header("Running Apps")]
    [Tooltip("Container for the icons of running apps.")]
    [SerializeField] Transform runningApps;

    readonly Dictionary<WindowController, GameObject> icons = new Dictionary<WindowController, GameObject>();

    public float Height => ((RectTransform)transform).rect.height;

    public void AddApp(WindowController window, Button buttonPrefab)
    {
        if (icons.ContainsKey(window) || buttonPrefab == null) return;

        Button b = Instantiate(buttonPrefab, runningApps);
        b.onClick.AddListener(window.TaskbarClicked);
        icons[window] = b.gameObject;
    }

    public void RemoveApp(WindowController window)
    {
        if (icons.TryGetValue(window, out GameObject icon))
        {
            Destroy(icon);
            icons.Remove(window);
        }
    }
}