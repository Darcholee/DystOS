using System.Collections.Generic;
using UnityEngine;

// One theme (e.g. "Military") and the headlines inside it.
[System.Serializable]
public class HeadlineTheme
{
    public string name;
    public List<string> headlines = new List<string>();
}

// Right-click in the Project window: Create > DystOS > Headline Bank.
// Assign the asset to the ArticleController.
[CreateAssetMenu(fileName = "HeadlineBank", menuName = "DystOS/Headline Bank")]
public class HeadlineBank : ScriptableObject
{
    public List<HeadlineTheme> themes = new List<HeadlineTheme>();

    // The name of a random theme that has at least one headline ("" if none)
    public string RandomThemeName()
    {
        List<HeadlineTheme> usable = themes.FindAll(t => t.headlines.Count > 0);
        return usable.Count == 0 ? "" : usable[Random.Range(0, usable.Count)].name;
    }

    // A random headline from the theme with this name ("" if there is no such theme or it's empty)
    public string RandomHeadline(string themeName)
    {
        foreach (HeadlineTheme t in themes)
            if (string.Equals(t.name, themeName, System.StringComparison.OrdinalIgnoreCase) && t.headlines.Count > 0)
                return t.headlines[Random.Range(0, t.headlines.Count)];
        return "";
    }

    // A random headline from any theme ("" if there are none)
    public string RandomHeadline()
    {
        int total = 0;
        foreach (HeadlineTheme t in themes) total += t.headlines.Count;
        if (total == 0) return "";

        int n = Random.Range(0, total);
        foreach (HeadlineTheme t in themes)
        {
            if (n < t.headlines.Count) return t.headlines[n];
            n -= t.headlines.Count;
        }
        return "";
    }
}