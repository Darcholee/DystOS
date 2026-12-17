using System.Collections.Generic;
using UnityEngine;

// Put this on an object that is always active (e.g. the same one as ScoreManager).
// When the in-game clock reaches a scheduled notification's time, the
// notification window opens (if closed) and comes to the front.
public class NotificationScheduler : MonoBehaviour
{
    [SerializeField] NotificationBank bank;
    [SerializeField] NotificationController notification;
    [SerializeField] ClockController clock;

    struct Pending
    {
        public string message;
        public System.DateTime time;
    }

    readonly List<Pending> pending = new List<Pending>();
    bool warnedNoClock;

    void Awake()
    {
        if (notification == null) notification = FindAnyObjectByType<NotificationController>(FindObjectsInactive.Include);
        if (clock == null) clock = FindAnyObjectByType<ClockController>(FindObjectsInactive.Include);

        if (bank == null) return;
        foreach (ScheduledNotification s in bank.scheduled)
            if (s != null && !string.IsNullOrEmpty(s.message))
                pending.Add(new Pending { message = s.message, time = s.DeliveryTime });
        pending.Sort((a, b) => a.time.CompareTo(b.time));
    }

    void Update()
    {
        if (pending.Count == 0 || notification == null) return;

        if (clock == null)
        {
            if (!warnedNoClock)
            {
                Debug.LogWarning("NotificationScheduler: no ClockController found. Scheduled notifications will not be delivered.");
                warnedNoClock = true;
            }
            return;
        }

        System.DateTime now = clock.Now;
        while (pending.Count > 0 && pending[0].time <= now)
        {
            notification.ShowText(pending[0].message, true);   // opens the window if closed, otherwise brings it to front
            pending.RemoveAt(0);
        }
    }
}