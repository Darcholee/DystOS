using System.Collections.Generic;
using UnityEngine;

// One paired term: the "negative" (red) that appears in an article, and the
// "positive" (green) approved replacement for it.
[System.Serializable]
public class TermPair
{
    public string negative;
    public string positive;
}

// One theme (e.g. "Military") and the pairs inside it.
[System.Serializable]
public class TermTheme
{
    public string name;
    public List<TermPair> pairs = new List<TermPair>();
}

// Right-click in the Project window: Create > DystOS > Term Bank.
// Assign the same asset to the ApprovedTermsController and the ArticleController.
[CreateAssetMenu(fileName = "TermBank", menuName = "DystOS/Term Bank")]
public class TermBank : ScriptableObject
{
    public List<TermTheme> themes = new List<TermTheme>();

    // All pairs in a theme (empty list if there's no such theme)
    public List<TermPair> PairsForTheme(string themeName)
    {
        foreach (TermTheme t in themes)
            if (string.Equals(t.name, themeName, System.StringComparison.OrdinalIgnoreCase))
                return t.pairs;
        return new List<TermPair>();
    }

    // A random pair from the theme (null if there's no such theme or it's empty)
    public TermPair RandomPair(string themeName)
    {
        List<TermPair> list = PairsForTheme(themeName);
        return list.Count == 0 ? null : list[Random.Range(0, list.Count)];
    }

    // A random pair from any theme (null if the bank is empty)
    public TermPair RandomPair()
    {
        int total = 0;
        foreach (TermTheme t in themes) total += t.pairs.Count;
        if (total == 0) return null;

        int n = Random.Range(0, total);
        foreach (TermTheme t in themes)
        {
            if (n < t.pairs.Count) return t.pairs[n];
            n -= t.pairs.Count;
        }
        return null;
    }
}