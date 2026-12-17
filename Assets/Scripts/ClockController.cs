using System.Globalization;
using TMPro;
using UnityEngine;

// Put this on the clock BUTTON object (not the text child). It finds the TMP text inside the button and shows a 12-hour clock and the date in it.
public class ClockController : MonoBehaviour
{
    [SerializeField] TMP_Text label;                 // leave empty: it uses the TMP text on a child of this button

    [Header("Speed")]
    [SerializeField] float secondsPerMinute = 10f;   // real seconds per in-game minute. 10 = the clock goes up a minute every 10 seconds
    [SerializeField] bool paused = false;

    [Header("Start time (hour is 0-23)")]
    [SerializeField] int startYear = 2084;
    [SerializeField] int startMonth = 3;
    [SerializeField] int startDay = 14;
    [SerializeField] int startHour = 8;
    [SerializeField] int startMinute = 0;

    [Header("Display")]
    [SerializeField] bool showDate = true;
    [SerializeField] string timeFormat = "h:mm tt";  // 12-hour, e.g. 8:05 AM
    [SerializeField] string dateFormat = "dd/MM/yyyy";

    System.DateTime now;
    float timer;

    // Other scripts (countdown, service report) can read the in-game time
    public System.DateTime Now => now;

    void Awake()
    {
        if (label == null) label = GetComponentInChildren<TMP_Text>(true);   // the button's text child (also found if it is switched off)
        if (label == null) Debug.LogWarning("ClockController: no TMP text found on or under " + name, this);
        SetTime(startYear, startMonth, startDay, startHour, startMinute);
    }

    void Update()
    {
        if (paused) return;

        float step = Mathf.Max(0.01f, secondsPerMinute);   // can be changed while the game runs
        timer += Time.unscaledDeltaTime;
        if (timer < step) return;

        int minutes = Mathf.FloorToInt(timer / step);      // more than one if the frame took long
        timer -= minutes * step;
        now = now.AddMinutes(minutes);                     // handles midnight, month ends and leap years
        Refresh();
    }

    // Shows the settings changes straight away while tuning in Play Mode
    void OnValidate()
    {
        if (Application.isPlaying && label != null && now.Year > 1) Refresh();
    }

    public void SetTime(int year, int month, int day, int hour, int minute)
    {
        year = Mathf.Clamp(year, 1, 9999);
        month = Mathf.Clamp(month, 1, 12);
        day = Mathf.Clamp(day, 1, System.DateTime.DaysInMonth(year, month));
        now = new System.DateTime(year, month, day, Mathf.Clamp(hour, 0, 23), Mathf.Clamp(minute, 0, 59), 0);
        timer = 0f;
        Refresh();
    }

    // For skipping time, e.g. speeding up the countdown between days
    public void AddMinutes(int minutes)
    {
        now = now.AddMinutes(minutes);
        Refresh();
    }

    void Refresh()
    {
        if (label == null) return;
        string text = now.ToString(timeFormat, CultureInfo.InvariantCulture);
        if (showDate) text += " " + now.ToString(dateFormat, CultureInfo.InvariantCulture);
        label.text = text;
    }
}