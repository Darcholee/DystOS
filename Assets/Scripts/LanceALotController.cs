using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Put on the LanceALot window (next to its WindowController).
// Flow: pick Match or Training -> opponent appears -> "ENTER TO START" -> Enter ->
// 3-2-1 -> CHARGE! -> round result -> next countdown (no Enter needed) ...
public class LanceALotController : MonoBehaviour
{
    enum State { Idle, WaitStart, Countdown, Charging, RoundOver }

    [Header("Riders")]
    [SerializeField] LanceALotRider player;
    [SerializeField] LanceALotRider botRider;      // has LanceALotBot on it
    [SerializeField] LanceALotRider dummyRider;    // isDummy = true

    [Header("Menu Buttons")]
    [SerializeField] Button matchButton;
    [SerializeField] Button trainingButton;

    [Header("Win Flags (one turns on for each round won)")]
    [Tooltip("Drag the player's side flags in order: the first one turns on at 1 win, and so on.")]
    [SerializeField] GameObject[] playerFlags;
    [SerializeField] GameObject[] botFlags;

    [Header("UI")]
    [SerializeField] TMP_Text speedText;       // optional
    [Tooltip("Shows ENTER TO START, 3-2-1, CHARGE! and who scored. Hidden otherwise.")]
    [SerializeField] TMP_Text countdownText;

    [Header("Match")]
    [Tooltip("First to this many round wins takes the match.")]
    [SerializeField] int winsToWin = 3;
    [SerializeField] float countdownStep = 1f;
    [SerializeField] float chargeShowTime = 1f;   // how long CHARGE! stays on screen
    [SerializeField] float resultDelay = 2.5f;
    [SerializeField] float botAimError = 6f;      // random aim error in canvas units

    [Header("Hit detection")]
    [Tooltip("Frames to wait after a chest touch, in case the head is touched right after " +
             "(the head is harder to reach, so the chest usually registers first).")]
    [SerializeField] int chestWaitFrames = 1;

    [Header("Debug")]
    [SerializeField] bool logDebug = true;

    WindowController window;
    LanceALotBot bot;
    LanceALotRider opponent;
    State state = State.Idle;
    bool training;
    int playerScore, botScore;
    float timer, chargeTimer;
    HitZone seenP, seenB;   // best zone each rider has touched this round
    int waitFrames;

    void Awake()
    {
        window = GetComponent<WindowController>();
        if (botRider != null) bot = botRider.GetComponent<LanceALotBot>();
        if (matchButton != null) matchButton.onClick.AddListener(StartMatch);
        if (trainingButton != null) trainingButton.onClick.AddListener(StartTraining);

        Log("Match Button = " + Describe(matchButton));
        Log("Training Button = " + Describe(trainingButton));
    }

    static string Describe(Button b)
    {
        if (b == null) return "NOT ASSIGNED";
        string path = b.name;
        for (Transform t = b.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
        return path + (b.gameObject.scene.IsValid() ? "" : "  <-- THIS IS A PROJECT ASSET (prefab), NOT A SCENE OBJECT")
                    + (b.interactable ? "" : "  <-- not interactable");
    }

    // Debug: on every left click, logs the top UI object under the mouse.
    void LogClickTarget()
    {
        Mouse m = Mouse.current;
        if (m == null || !m.leftButton.wasPressedThisFrame || EventSystem.current == null) return;
        var data = new PointerEventData(EventSystem.current) { position = m.position.ReadValue() };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(data, hits);
        if (hits.Count == 0) { Log("click hit nothing"); return; }
        Button b = hits[0].gameObject.GetComponentInParent<Button>();
        Log("click hit: " + hits[0].gameObject.name + (b != null ? "  (button: " + Describe(b) + ")" : ""));
    }

    void OnDestroy()
    {
        if (matchButton != null) matchButton.onClick.RemoveListener(StartMatch);
        if (trainingButton != null) trainingButton.onClick.RemoveListener(StartTraining);
    }

    void OnEnable()
    {
        ShortcutManager.OnConfirm += HandleConfirm;
        ResetFlags();
        ShowIdle();
    }

    void OnDisable()
    {
        ShortcutManager.OnConfirm -= HandleConfirm;
        ShowCountdown(false);
        player.Stop();
        if (opponent != null) opponent.Stop();
    }

    bool IsFocused() { return window == null || window.IsFocused; }

    void Log(string s) { if (logDebug) Debug.Log("LanceALot: " + s, this); }

    public void StartMatch()
    {
        Log("Match pressed");
        training = false;
        playerScore = botScore = 0;
        ResetFlags();
        Prepare();
    }

    public void StartTraining()
    {
        Log("Training pressed. dummyRider = " + (dummyRider != null ? dummyRider.name : "NOT ASSIGNED"));
        training = true;
        ResetFlags();
        Prepare();
    }

    // Opponent appears and the game waits for Enter.
    void Prepare()
    {
        // Stops the Enter key from also "clicking" the menu button that was just used.
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        LanceALotRider want = training ? dummyRider : botRider;
        if (want == null)
        {
            Debug.LogError("LanceALotController: '" + (training ? "Dummy Rider" : "Bot Rider") +
                           "' is not assigned. Add a LanceALotRider to that object and drag it into the field.", this);
            return;
        }

        SetActiveOpponent(want);
        Log("Opponent '" + want.name + "' active in hierarchy: " + want.gameObject.activeInHierarchy +
            (want.gameObject.activeInHierarchy ? "" : " (a parent of it is switched off - it must not be a child of the other rider)"));
        player.ResetRider();
        opponent.ResetRider();
        state = State.WaitStart;
        SetMessage("ENTER TO START");
    }

    void HandleConfirm()
    {
        if (!IsFocused()) return;
        switch (state)
        {
            case State.WaitStart: BeginRound(); break;
            case State.RoundOver: timer = 0f; break;
        }
    }

    void ShowIdle()
    {
        state = State.Idle;
        ShowCountdown(false);
        SetActiveOpponent(null);   // nobody opposite until Match or Training is chosen
        player.ResetRider();
    }

    void SetActiveOpponent(LanceALotRider r)
    {
        opponent = r;
        if (botRider != null) botRider.gameObject.SetActive(r == botRider);
        if (dummyRider != null) dummyRider.gameObject.SetActive(r == dummyRider);
    }

    void BeginRound()
    {
        player.ResetRider();
        opponent.ResetRider();
        if (bot != null && !training)
            bot.SetTargetY(player.ChestCenterY + Random.Range(-botAimError, botAimError) * player.UnitScale);

        seenP = seenB = HitZone.None;
        waitFrames = 0;
        state = State.Countdown;
        timer = 0f;
        ShowCountdown(true);
    }

    void Update()
    {
        if (logDebug) LogClickTarget();

        switch (state)
        {
            case State.Countdown:
                timer += Time.deltaTime;
                int step = Mathf.FloorToInt(timer / countdownStep);
                if (step >= 3)
                {
                    SetMessage("CHARGE!");
                    chargeTimer = chargeShowTime;
                    player.Begin();
                    opponent.Begin();
                    state = State.Charging;
                }
                else if (countdownText != null) countdownText.text = (3 - step).ToString();
                break;

            case State.Charging:
                if (chargeTimer > 0f)
                {
                    chargeTimer -= Time.deltaTime;
                    if (chargeTimer <= 0f) ShowCountdown(false);
                }
                if (IsFocused()) ReadInput();
                if (speedText != null) speedText.text = "Speed " + Mathf.RoundToInt(player.Speed01 * 100f) + "%";
                CheckHits();
                break;

            case State.RoundOver:
                if (IsFocused()) ReadInput();   // riders still moving can be pressed on
                timer -= Time.deltaTime;
                if (timer <= 0f) NextRound();
                break;
        }
    }

    void ReadInput()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb.spaceKey.wasPressedThisFrame) player.Tap();
        if (kb.upArrowKey.wasPressedThisFrame) player.NudgeUp();
        if (kb.downArrowKey.wasPressedThisFrame) player.NudgeDown();
    }

    static int Quality(HitZone z) { return z == HitZone.Head ? 2 : z == HitZone.Chest ? 1 : 0; }
    static HitZone Better(HitZone a, HitZone b) { return Quality(b) > Quality(a) ? b : a; }

    void CheckHits()
    {
        seenP = Better(seenP, opponent.GetContact(player));
        if (!training) seenB = Better(seenB, player.GetContact(opponent));

        bool any = seenP != HitZone.None || seenB != HitZone.None;
        if (any)
        {
            bool head = seenP == HitZone.Head || seenB == HitZone.Head;
            // A head touch resolves at once. A chest touch waits a few frames for a head touch.
            if (head || waitFrames >= chestWaitFrames) Resolve(seenP, seenB);
            else waitFrames++;
            return;
        }

        // Nobody touched anything: judge by lance height when the riders pass each other.
        if (player.Distance + opponent.Distance >= 1f)
            Resolve(opponent.GetHit(player), training ? HitZone.None : player.GetHit(opponent));
    }

    // pz = zone the player hit on the opponent, bz = zone the bot hit on the player.
    // One point per round: better zone wins (head > chest); same zone = the faster rider wins.
    void Resolve(HitZone pz, HitZone bz)
    {
        chargeTimer = 0f;

        int pq = Quality(pz), bq = Quality(bz);
        int winner = 0;   // 0 none, 1 player, 2 bot
        if (pq > bq) winner = 1;
        else if (bq > pq) winner = 2;
        else if (pq > 0) winner = player.Speed01 >= opponent.Speed01 ? 1 : 2;

        if (!training)
        {
            if (winner == 1) { playerScore++; SetFlags(playerFlags, playerScore); }
            else if (winner == 2) { botScore++; SetFlags(botFlags, botScore); }
        }

        // The loser dies only if they were hit in the head. Everyone else keeps moving.
        if (winner == 1 && pz == HitZone.Head) opponent.PlayDie(); else opponent.Coast();
        if (winner == 2 && bz == HitZone.Head) player.PlayDie(); else player.Coast();

        if (training) SetMessage(pz == HitZone.Head ? "HIT" : "MISS");   // ring = head box, anything else = miss
        else SetMessage(winner == 1 ? "PLAYER SCORES" : winner == 2 ? "BOT SCORES" : "NO SCORE");

        state = State.RoundOver;
        timer = resultDelay;
    }

    void NextRound()
    {
        if (!training && (playerScore >= winsToWin || botScore >= winsToWin))
        {
            ShowIdle();   // match finished
            return;
        }
        BeginRound();
    }

    void ResetFlags() { SetFlags(playerFlags, 0); SetFlags(botFlags, 0); }

    // Turns on the first 'count' flags and turns the rest off.
    static void SetFlags(GameObject[] flags, int count)
    {
        if (flags == null) return;
        for (int i = 0; i < flags.Length; i++)
            if (flags[i] != null) flags[i].SetActive(i < count);
    }

    void ShowCountdown(bool on) { if (countdownText != null) countdownText.gameObject.SetActive(on); }

    void SetMessage(string s)
    {
        if (countdownText == null) return;
        countdownText.text = s;
        countdownText.gameObject.SetActive(true);
    }
}