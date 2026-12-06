using System;

namespace Taskinator
{
    internal enum ReminderKind
    {
        None,
        Advance,
        Main
    }

    internal static class ReminderSchedule
    {
        public static readonly int[] MinutesPerUnit = { 1, 60, 1440 };
        private static readonly TextId[] Units = { TextId.Minutes, TextId.Hours, TextId.Days };

        // Returns the localized labels for the available advance-reminder units.
        public static string[] GetUnitNames()
        {
            return Array.ConvertAll(Units, L10n.Get);
        }

        // Updates the reminder schedule and resets delivery flags when the schedule changes.
        public static void Update(TodoItem task, DateTime? utc, int advanceMinutes)
        {
            bool timeChanged = task.ReminderUtc != utc;
            if (timeChanged)
            {
                task.MainReminderDelivered = false;
            }
            if (timeChanged || task.ReminderAdvanceMinutes != advanceMinutes)
            {
                task.AdvanceReminderDelivered = false;
            }

            task.ReminderUtc = utc;
            task.ReminderAdvanceMinutes = advanceMinutes;
        }

        // Determines whether an undelivered main or advance reminder is due.
        public static ReminderKind GetDue(TodoItem task, DateTime nowUtc)
        {
            if (task.IsComplete || !task.ReminderUtc.HasValue || task.MainReminderDelivered)
            {
                return ReminderKind.None;
            }

            TimeSpan remaining = task.ReminderUtc.Value - nowUtc;
            if (remaining <= TimeSpan.Zero)
            {
                return ReminderKind.Main;
            }
            if (!task.AdvanceReminderDelivered && task.ReminderAdvanceMinutes > 0 &&
                remaining.TotalMinutes <= task.ReminderAdvanceMinutes)
            {
                return ReminderKind.Advance;
            }
            return ReminderKind.None;
        }

        // Chooses the largest advance-reminder unit that represents the interval exactly.
        public static int GetUnitIndex(int minutes)
        {
            for (int i = MinutesPerUnit.Length - 1; i > 0; i--)
            {
                if (minutes > 0 && minutes % MinutesPerUnit[i] == 0)
                {
                    return i;
                }
            }
            return 0;
        }

        // Converts a UTC reminder time to local time and formats it for display.
        public static string FormatLocalTime(DateTime utc)
        {
            DateTime local = utc.ToLocalTime();
            return local.ToString("d", L10n.Culture) + local.ToString(" HH:mm", L10n.Culture);
        }

        // Formats the advance interval using its corresponding unit.
        public static string FormatAdvance(int minutes)
        {
            int unit = GetUnitIndex(minutes);
            return (minutes / MinutesPerUnit[unit]).ToString(L10n.Culture) + " " + L10n.Get(Units[unit]);
        }
    }
}
