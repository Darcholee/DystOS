using System.Collections.Generic;

[System.Serializable]
public class ArticleToken
{
    public bool isWord;
    public int wordSpriteIndex = -1;
    public string text;
    public bool isNegative;
    public TermPair pair;
}

[System.Serializable]
public class ArticleData
{
    public string headline;
    public string theme;
    public int startingNegatives;
    public List<ArticleToken> tokens = new List<ArticleToken>();
    public List<TermPair> activePairs = new List<TermPair>();
}