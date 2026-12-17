using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public class ArticleCycleManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] ArticleController article;
    [SerializeField] ApprovedTermsController approvedTerms;
    [SerializeField] ScoreManager scoreManager;

    [Header("Day")]
    [SerializeField] int articlesPerDay = 5;
    [SerializeField] bool startFirstDayOnPlay = true;

    public static ArticleCycleManager Instance { get; private set; }

    readonly List<ArticleData> dayArticles = new List<ArticleData>();
    int currentIndex = 0;
    bool advancing;

    public int ArticlesPerDay => articlesPerDay;
    public int CurrentIndex => currentIndex;
    public int ArticlesRemaining => Mathf.Max(0, dayArticles.Count - currentIndex);
    public bool DayComplete => dayArticles.Count > 0 && currentIndex >= dayArticles.Count;

    void Awake()
    {
        Instance = this;

        if (article == null)
            article = FindAnyObjectByType<ArticleController>(FindObjectsInactive.Include);
        if (approvedTerms == null)
            approvedTerms = FindAnyObjectByType<ApprovedTermsController>(FindObjectsInactive.Include);
        if (scoreManager == null)
            scoreManager = FindAnyObjectByType<ScoreManager>(FindObjectsInactive.Include);

        if (article != null) article.AutoAdvanceOnConfirm = false;

        if (article != null) GenerateDayArticles();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnEnable()
    {
        ArticleController.OnArticleConfirmed += HandleArticleConfirmed;
    }

    void OnDisable()
    {
        ArticleController.OnArticleConfirmed -= HandleArticleConfirmed;
    }

    void Start()
    {
        if (startFirstDayOnPlay) BeginDay();
    }

    void GenerateDayArticles()
    {
        dayArticles.Clear();
        for (int i = 0; i < articlesPerDay; i++)
            dayArticles.Add(article.GenerateRandomArticleData());
        currentIndex = 0;
    }

    public void StartNewDay()
    {
        GenerateDayArticles();
        BeginDay();
    }

    void BeginDay()
    {
        advancing = false;
        currentIndex = 0;

        List<TermPair> allPairs = new List<TermPair>();
        foreach (ArticleData d in dayArticles)
            allPairs.AddRange(d.activePairs);

        if (approvedTerms != null)
            approvedTerms.RequestPairs(allPairs);

        if (scoreManager != null)
        {
            int dayMax = 0;
            foreach (ArticleData d in dayArticles) dayMax += d.startingNegatives * 2;
            scoreManager.StartNewDay(dayMax);
        }

        if (article != null && dayArticles.Count > 0)
            article.RequestArticle(dayArticles[0]);
    }

    public ArticleData PeekCurrentArticle()
    {
        if (currentIndex < dayArticles.Count) return dayArticles[currentIndex];
        return null;
    }

    void HandleArticleConfirmed()
    {
        if (advancing) return;
        advancing = true;
        StartCoroutine(AdvanceNextFrame());
    }

    IEnumerator AdvanceNextFrame()
    {
        yield return null;

        currentIndex++;

        if (currentIndex < dayArticles.Count)
        {
            if (article != null) article.LoadArticle(dayArticles[currentIndex]);
        }

        advancing = false;
    }
}