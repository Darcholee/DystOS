using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class Email
{
    public string subject;
    [TextArea(3, 10)] public string body;

    [Header("Schedualed Delivery")]
    [InspectorName("Year")] public int scheduledYear = 2000;
    [InspectorName("Month")] public int scheduledMonth = 1;
    [InspectorName("Day")] public int scheduledDay = 1;
    [InspectorName("Hour")] public int scheduledHour = 9;
    [InspectorName("Minute")] public int scheduledMinute = 0;

    [HideInInspector] public string sender;
    [HideInInspector] public bool read;

    public System.DateTime DeliveryTime
    {
        get
        {
            int y = Mathf.Clamp(scheduledYear, 1, 9999);
            int mo = Mathf.Clamp(scheduledMonth, 1, 12);
            int d = Mathf.Clamp(scheduledDay, 1, System.DateTime.DaysInMonth(y, mo));
            int h = Mathf.Clamp(scheduledHour, 0, 23);
            int mi = Mathf.Clamp(scheduledMinute, 0, 59);
            return new System.DateTime(y, mo, d, h, mi, 0);
        }
    }
}

[System.Serializable]
public class EmailSender
{
    public string sender;
    public List<Email> emails = new List<Email>();
}

[CreateAssetMenu(fileName = "EmailBank", menuName = "DystOS/Email Bank")]
public class EmailBank : ScriptableObject
{
    public List<EmailSender> senders = new List<EmailSender>();

    public int Count
    {
        get
        {
            int n = 0;
            foreach (EmailSender s in senders) n += s.emails.Count;
            return n;
        }
    }

    public Email Get(int index)
    {
        if (index < 0) return null;
        int i = index;
        foreach (EmailSender s in senders)
        {
            if (i < s.emails.Count)
                return Copy(s.emails[i], s.sender);
            i -= s.emails.Count;
        }
        return null;
    }

    public Email RandomEmail()
    {
        int total = Count;
        return total == 0 ? null : Get(Random.Range(0, total));
    }

    static Email Copy(Email e, string sender)
    {
        return new Email
        {
            subject = e.subject,
            body = e.body,
            scheduledYear = e.scheduledYear,
            scheduledMonth = e.scheduledMonth,
            scheduledDay = e.scheduledDay,
            scheduledHour = e.scheduledHour,
            scheduledMinute = e.scheduledMinute,
            sender = sender,
            read = false
        };
    }
}