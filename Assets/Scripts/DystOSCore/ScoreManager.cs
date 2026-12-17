using UnityEngine;

public class ScoreManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] ArticleController article;
    [SerializeField] NotificationController notification;
    [SerializeField] TermBank termBank;

    int replacementScore;
    int dayTotalScore;
    int dayTotalMax;

    public int CurrentScore => replacementScore - (article != null ? article.RemainingNegatives : 0);
    public int CurrentMax => article != null ? article.MaxPossibleScore : 0;
    public int DayTotalScore => dayTotalScore;
    public int DayTotalMax => dayTotalMax;
    public int RemainingNegatives => article != null ? article.RemainingNegatives : 0;

    void Awake()
    {
        if (article == null) article = FindAnyObjectByType<ArticleController>(FindObjectsInactive.Include);
        if (notification == null) notification = FindAnyObjectByType<NotificationController>(FindObjectsInactive.Include);
    }

    void OnEnable()
    {
        ArticleController.OnTermReplaced += HandleTermReplaced;
        ArticleController.OnArticleChanged += HandleNewArticle;
        ArticleController.OnArticleConfirmed += HandleArticleConfirmed;
    }

    void OnDisable()
    {
        ArticleController.OnTermReplaced -= HandleTermReplaced;
        ArticleController.OnArticleChanged -= HandleNewArticle;
        ArticleController.OnArticleConfirmed -= HandleArticleConfirmed;
    }

    public void StartNewDay(int dayMax)
    {
        dayTotalScore = 0;
        dayTotalMax = dayMax;
        replacementScore = 0;
    }

    void HandleArticleConfirmed()
    {
        int articleScore = CurrentScore;
        int articleMax = CurrentMax;

        dayTotalScore += articleScore;

        DisplayScore(articleScore, articleMax);
    }

    void HandleNewArticle()
    {
        replacementScore = 0;
    }

    void HandleTermReplaced(bool wasNegative, TermPair oldPair, string newTerm)
    {
        replacementScore += ScoreFor(wasNegative, oldPair, newTerm);
    }

    int ScoreFor(bool wasNegative, TermPair oldPair, string newTerm)
    {
        if (!wasNegative) return -1;
        if (oldPair != null && oldPair.positive == newTerm) return 2;
        if (IsApprovedInTheme(newTerm, article != null ? article.CurrentTheme : null)) return 1;
        return 0;
    }

    bool IsApprovedInTheme(string term, string theme)
    {
        if (termBank == null || string.IsNullOrEmpty(theme)) return false;
        foreach (TermPair p in termBank.PairsForTheme(theme))
            if (p.positive == term) return true;
        return false;
    }

    public void DisplayScore(int articleScore, int articleMax)
    {
        if (notification == null) return;

        int remaining = RemainingNegatives;
        string headline = article != null ? article.CurrentHeadline : "";

        string text = "";
        if (!string.IsNullOrEmpty(headline)) text += headline + "\n";
        text += "Score: " + articleScore + (articleMax > 0 ? "/" + articleMax : "");
        text += "\nDay total: " + dayTotalScore + (dayTotalMax > 0 ? "/" + dayTotalMax : "");
        if (remaining > 0)
            text += "\n" + remaining + (remaining == 1 ? " red term left" : " red terms left");

        notification.ShowText(text, true);
    }

    public void DisplayScore()
    {
        DisplayScore(CurrentScore, CurrentMax);
    }
}