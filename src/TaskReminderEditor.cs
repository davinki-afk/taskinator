using System;
using System.Drawing;
using System.Windows.Forms;

namespace Taskinator
{
    internal sealed class TaskReminderEditor : Panel
    {
        private readonly DateTime? originalUtc;
        private readonly CheckBox reminderCheckBox;
        private readonly DateTimePicker datePicker;
        private readonly DateTimePicker timePicker;
        private readonly CheckBox advanceCheckBox;
        private readonly NumericUpDown advanceAmount;
        private readonly ComboBox advanceUnit;

        // Builds the reminder controls and populates them from the task.
        public TaskReminderEditor(TodoItem item, bool compact = false)
        {
            AccessibleName = L10n.Get(TextId.Reminder);
            AccessibleRole = AccessibleRole.Grouping;
            Height = compact ? 116 : 67;
            Controls.Add(new Label { AutoSize = true, Text = AccessibleName });
            originalUtc = item == null ? null : item.ReminderUtc;
            int minutes = originalUtc.HasValue ? item.ReminderAdvanceMinutes : 0;
            DateTime local = originalUtc.HasValue ? originalUtc.Value.ToLocalTime() : DateTime.Now.AddHours(1);

            reminderCheckBox = new CheckBox
            {
                AutoSize = true,
                Location = new Point(8, 19),
                Text = L10n.Get(TextId.DateAndTime),
                Checked = originalUtc.HasValue
            };
            Controls.Add(reminderCheckBox);

            datePicker = new DateTimePicker
            {
                AccessibleName = L10n.Get(TextId.ReminderDate),
                Format = DateTimePickerFormat.Custom,
                CustomFormat = L10n.Culture.DateTimeFormat.ShortDatePattern,
                Location = compact ? new Point(8, 39) : new Point(148, 16),
                Width = compact ? 86 : 92,
                Value = local
            };
            Controls.Add(datePicker);

            timePicker = new DateTimePicker
            {
                AccessibleName = L10n.Get(TextId.ReminderTime),
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "HH:mm",
                ShowUpDown = true,
                Location = compact ? new Point(98, 39) : new Point(246, 16),
                Width = compact ? 68 : 72,
                Value = local
            };
            Controls.Add(timePicker);

            advanceCheckBox = new CheckBox
            {
                AutoSize = true,
                Location = new Point(8, compact ? 65 : 43),
                Text = L10n.Get(TextId.RemindEarly),
                Checked = minutes > 0
            };
            Controls.Add(advanceCheckBox);

            int unit = ReminderSchedule.GetUnitIndex(minutes);
            advanceAmount = new NumericUpDown
            {
                AccessibleName = L10n.Get(TextId.ReminderInterval),
                Location = compact ? new Point(8, 85) : new Point(148, 40),
                Width = compact ? 86 : 92,
                Minimum = 1,
                Maximum = Int32.MaxValue / ReminderSchedule.MinutesPerUnit[unit],
                Value = minutes > 0 ? minutes / ReminderSchedule.MinutesPerUnit[unit] : 15
            };
            Controls.Add(advanceAmount);

            advanceUnit = new ComboBox
            {
                AccessibleName = L10n.Get(TextId.ReminderUnit),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = compact ? new Point(98, 85) : new Point(246, 40),
                Width = compact ? 68 : 72
            };
            advanceUnit.Items.AddRange(ReminderSchedule.GetUnitNames());
            advanceUnit.SelectedIndex = unit;
            advanceUnit.SelectedIndexChanged += AdvanceUnit_Changed;
            Controls.Add(advanceUnit);

            reminderCheckBox.CheckedChanged += UpdateControls;
            advanceCheckBox.CheckedChanged += UpdateControls;
            UpdateControls(this, EventArgs.Empty);
        }

        // Validates the selected local time and returns the UTC schedule or a validation error.
        public string ReadSchedule(out DateTime? utc, out int advanceMinutes)
        {
            utc = null;
            advanceMinutes = 0;
            if (!reminderCheckBox.Checked)
            {
                return null;
            }

            DateTime local = datePicker.Value.Date.AddMinutes(timePicker.Value.Hour * 60 + timePicker.Value.Minute);
            if (originalUtc.HasValue && local == AtMinute(originalUtc.Value.ToLocalTime()))
            {
                utc = originalUtc;
            }
            else
            {
                local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
                if (TimeZoneInfo.Local.IsInvalidTime(local))
                {
                    return L10n.Get(TextId.InvalidReminderTime);
                }

                utc = TimeZoneInfo.ConvertTimeToUtc(local);
                if (utc.Value <= DateTime.UtcNow)
                {
                    return L10n.Get(TextId.FutureReminderTime);
                }
            }

            if (advanceCheckBox.Checked)
            {
                advanceMinutes = (int)advanceAmount.Value * ReminderSchedule.MinutesPerUnit[advanceUnit.SelectedIndex];
            }
            return null;
        }

        // Truncates a date and time to minute precision.
        private static DateTime AtMinute(DateTime time)
        {
            return time.Date.AddMinutes(time.Hour * 60 + time.Minute);
        }

        // Refreshes the advance controls when the selected unit changes.
        private void AdvanceUnit_Changed(object sender, EventArgs e)
        {
            advanceAmount.Maximum = Int32.MaxValue / ReminderSchedule.MinutesPerUnit[advanceUnit.SelectedIndex];
        }

        // Updates which reminder fields can be edited.
        private void UpdateControls(object sender, EventArgs e)
        {
            bool enabled = reminderCheckBox.Checked;
            datePicker.Enabled = timePicker.Enabled = advanceCheckBox.Enabled = enabled;
            advanceAmount.Enabled = advanceUnit.Enabled = enabled && advanceCheckBox.Checked;
        }
    }
}
