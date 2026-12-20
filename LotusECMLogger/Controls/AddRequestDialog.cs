namespace LotusECMLogger.Controls
{
    internal partial class AddRequestDialog : Form
    {
        public AddRequestDialog()
        {
            InitializeComponent();
            typeComboBox.SelectedIndex = 0;
            UpdateTypeSpecificFields();
        }

        public EditableRequestRow BuildRow()
        {
            return new EditableRequestRow
            {
                Type = typeComboBox.SelectedItem?.ToString() ?? "Mode01",
                Name = nameTextBox.Text.Trim(),
                Description = descriptionTextBox.Text.Trim(),
                Category = categoryTextBox.Text.Trim(),
                Unit = unitTextBox.Text.Trim(),
                PidsText = pidsTextBox.Text.Trim(),
                PidHighText = pidHighTextBox.Text.Trim(),
                PidLowText = pidLowTextBox.Text.Trim(),
                RecordIdText = IsType("Mode21") ? recordIdTextBox.Text.Trim() : string.Empty,
                IntervalMsText = IsType("Mode21") ? intervalMsTextBox.Text.Trim() : string.Empty
            };
        }

        private bool IsType(string type) =>
            string.Equals(typeComboBox.SelectedItem?.ToString(), type, StringComparison.OrdinalIgnoreCase);

        private void TypeComboBox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            UpdateTypeSpecificFields();
        }

        private void UpdateTypeSpecificFields()
        {
            var isMode01 = IsType("Mode01");
            var isMode22 = IsType("Mode22");
            var isMode21 = IsType("Mode21");
            pidsTextBox.Enabled = isMode01;
            pidsLabel.Enabled = isMode01;
            pidHighTextBox.Enabled = isMode22;
            pidLowTextBox.Enabled = isMode22;
            pidHighLabel.Enabled = isMode22;
            pidLowLabel.Enabled = isMode22;
            recordIdTextBox.Enabled = isMode21;
            recordIdLabel.Enabled = isMode21;
            intervalMsTextBox.Enabled = isMode21;
            intervalMsLabel.Enabled = isMode21;

            if (string.IsNullOrWhiteSpace(nameTextBox.Text) || nameTextBox.Text.StartsWith("New Mode", StringComparison.Ordinal))
            {
                nameTextBox.Text = $"New {typeComboBox.SelectedItem} Request";
                nameTextBox.SelectionStart = nameTextBox.TextLength;
            }
        }

        private void AddButton_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(nameTextBox.Text))
            {
                MessageBox.Show(this, "Request name cannot be empty.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (IsType("Mode21"))
            {
                if (string.IsNullOrWhiteSpace(recordIdTextBox.Text))
                {
                    MessageBox.Show(this, "Mode21 requests need a Record ID.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            else if (IsType("Mode01"))
            {
                if (string.IsNullOrWhiteSpace(pidsTextBox.Text))
                {
                    MessageBox.Show(this, "Mode01 requests need one or more PIDs.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            else if (string.IsNullOrWhiteSpace(pidHighTextBox.Text) || string.IsNullOrWhiteSpace(pidLowTextBox.Text))
            {
                MessageBox.Show(this, "Mode22 requests need PID High and PID Low values.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
