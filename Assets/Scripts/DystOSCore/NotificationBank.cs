using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class ScheduledNotification
{
    [TextArea(2, 8)] public string message;

    [Header("Scheduled Delivery")]
    [InspectorName("Year")] public int year = 2000;
    [InspectorName("Month")] public int month = 1;
    [InspectorName("Day")] public int day = 1;
    [InspectorName("Hour")] public int hour = 9;
    [InspectorName("Minute")] public int minute = 0;

    public System.DateTime DeliveryTime
    {
        get
        {
            int y = Mathf.Clamp(year, 1, 9999);
            int mo = Mathf.Clamp(month, 1, 12);
            int d = Mathf.Clamp(day, 1, System.DateTime.DaysInMonth(y, mo));
            int h = Mathf.Clamp(hour, 0, 23);
            int mi = Mathf.Clamp(minute, 0, 59);
            return new System.DateTime(y, mo, d, h, mi, 0);
        }
    }
}

[CreateAssetMenu(fileName = "NotificationBank", menuName = "DystOS/Notification Bank")]
public class NotificationBank : ScriptableObject
{
    public List<ScheduledNotification> scheduled = new List<ScheduledNotification>();
}