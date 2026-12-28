using System.ComponentModel;
using System.Globalization;
using LotusECMLogger.Services;

namespace LotusECMLogger.Controls
{
    public partial class LoggingConfigEditorControl : UserControl
    {
        public event Action<string>? ConfigurationSaved;

        private readonly BindingList<EditableRequestRow> requestRows = new();
        private MultiECUConfigurationJson currentConfig = LoggingConfigFileService.CreateDefaultConfig();
        private string? currentFilePath;
        private string? currentLoadedConfigName;
        private int currentEcuIndex = -1;
        private bool isDirty;
        private bool suppressDirtyTracking;
        private bool suppressSelectionEvents;
        private Form? hostForm;
        private bool isResizeOptimizationActive;
        private bool requestHelpWasVisible;
        private bool requestsGridWasVisible;

        public LoggingConfigEditorControl()
        {
            InitializeComponent();
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            UpdateStyles();
            ConfigureLayoutBehavior();
            InitializeRequestGrid();
            Dock = DockStyle.Fill;
            LoadAvailableConfigurations();
            LoadInitialConfiguration();
        }

        private void ConfigureLayoutBehavior()
        {
            editorSplitContainer.Panel1MinSize = 220;
            // Both sides must fit the smallest window, or the split container stops laying out its panels.
            editorSplitContainer.Panel2MinSize = 340;

            EnableDoubleBuffering(requestsDataGridView);
            EnableDoubleBuffering(editorLayout);
            EnableDoubleBuffering(metadataLayout);
            EnableDoubleBuffering(requestEditorLayout);
            EnableDoubleBuffering(editorSplitContainer);
            AutoScroll = true;
        }

        /// <summary>
        /// The rows are docked, so the editor scrolls only past a minimum height: the fixed rows plus a request list
        /// with its header and four rows. A shorter window scrolls to the list instead of squeezing it away.
        /// </summary>
        protected override void OnLayout(LayoutEventArgs e)
        {
            var grid = requestsDataGridView;
            int gridMin = grid.ColumnHeadersHeight + 4 * grid.RowTemplate.Height + 2 * SystemInformation.BorderSize.Height + 4;
            int groupChrome = requestsGroupBox.Height - requestsGroupBox.DisplayRectangle.Height;
            int requests = requestsGroupBox.Margin.Vertical + groupChrome + requestsLayout.Padding.Vertical
                + (int)(requestsLayout.RowStyles[0].Height + requestsLayout.RowStyles[2].Height) + grid.Margin.Vertical + gridMin;
            int split = (int)requestEditorLayout.RowStyles[0].Height + requestEditorLayout.Padding.Vertical + requests;
            int minimum = editorLayout.Padding.Vertical + topButtonPanel.Height + topButtonPanel.Margin.Vertical
                + (int)editorLayout.RowStyles[1].Height + editorSplitContainer.Margin.Vertical + split;
            int width = editorLayout.Padding.Horizontal + editorSplitContainer.Margin.Horizontal
                + editorSplitContainer.Panel1MinSize + editorSplitContainer.SplitterWidth + editorSplitContainer.Panel2MinSize;
            if (AutoScrollMinSize != new Size(width, minimum)) AutoScrollMinSize = new Size(width, minimum);
            base.OnLayout(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            AttachHostFormHandlers();
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            AttachHostFormHandlers();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            DetachHostFormHandlers();
            base.OnHandleDestroyed(e);
        }

        private void AttachHostFormHandlers()
        {
            var form = FindForm();
            if (ReferenceEquals(hostForm, form))
            {
                return;
            }

            DetachHostFormHandlers();
            hostForm = form;

            if (hostForm != null)
            {
                hostForm.ResizeBegin += HostForm_ResizeBegin;
                hostForm.ResizeEnd += HostForm_ResizeEnd;
            }
        }

        private void DetachHostFormHandlers()
        {
            if (hostForm == null)
            {
                return;
            }

            hostForm.ResizeBegin -= HostForm_ResizeBegin;
            hostForm.ResizeEnd -= HostForm_ResizeEnd;
            hostForm = null;
        }

        private void HostForm_ResizeBegin(object? sender, EventArgs e)
        {
            if (!Visible || isResizeOptimizationActive)
            {
                return;
            }

            isResizeOptimizationActive = true;
            requestsGridWasVisible = requestsDataGridView.Visible;
            requestHelpWasVisible = requestHelpLabel.Visible;

            SuspendHeavyLayout();
            requestsDataGridView.Visible = false;
            requestHelpLabel.Visible = false;
        }

        private void HostForm_ResizeEnd(object? sender, EventArgs e)
        {
            if (!isResizeOptimizationActive)
            {
                return;
            }

            requestsDataGridView.Visible = requestsGridWasVisible;
            requestHelpLabel.Visible = requestHelpWasVisible;
            ResumeHeavyLayout();
            isResizeOptimizationActive = false;
        }

        private void SuspendHeavyLayout()
        {
            SuspendLayout();
            editorLayout.SuspendLayout();
            metadataLayout.SuspendLayout();
            editorSplitContainer.SuspendLayout();
            requestEditorLayout.SuspendLayout();
            ecuDetailsLayout.SuspendLayout();
            requestsGroupBox.SuspendLayout();
        }

        private void ResumeHeavyLayout()
        {
            requestsGroupBox.ResumeLayout(true);
            ecuDetailsLayout.ResumeLayout(true);
            requestEditorLayout.ResumeLayout(true);
            editorSplitContainer.ResumeLayout(true);
            metadataLayout.ResumeLayout(true);
            editorLayout.ResumeLayout(true);
            ResumeLayout(true);
            Invalidate(true);
            Update();
        }

        private void InitializeRequestGrid()
        {
            requestsDataGridView.DataSource = requestRows;
        }

        private void LoadInitialConfiguration()
        {
            if (configPickerComboBox.Items.Count > 0)
            {
                LoadConfigurationByName(configPickerComboBox.Items[0]?.ToString());
                return;
            }

            BeginNewConfiguration();
        }

        private void LoadAvailableConfigurations(string? preferredConfigName = null)
        {
            suppressSelectionEvents = true;

            var existingSelection = preferredConfigName ?? configPickerComboBox.SelectedItem?.ToString();
            configPickerComboBox.Items.Clear();

            foreach (var config in MultiECUConfigurationLoader.GetAvailableConfigurations())
            {
                configPickerComboBox.Items.Add(config);
            }

            if (configPickerComboBox.Items.Count > 0)
            {
                var preferredIndex = existingSelection == null
                    ? 0
                    : configPickerComboBox.Items.IndexOf(existingSelection);
                configPickerComboBox.SelectedIndex = preferredIndex >= 0 ? preferredIndex : 0;
            }

            suppressSelectionEvents = false;
        }

        private void LoadConfigurationByName(string? configName)
        {
            if (string.IsNullOrWhiteSpace(configName))
            {
                return;
            }

            try
            {
                currentConfig = LoggingConfigFileService.LoadEditableConfigFromName(configName);
                currentFilePath = LoggingConfigFileService.TryGetConfigPath(configName);
                currentLoadedConfigName = configName;
                UpdateConfigPickerSelection(configName);
                BindConfigurationToUi();
                SetDirty(false);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load configuration '{configName}': {ex.Message}", "Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BindConfigurationToUi()
        {
            suppressDirtyTracking = true;

            configNameTextBox.Text = currentConfig.Name;
            configDescriptionTextBox.Text = currentConfig.Description;
            filePathValueTextBox.Text = currentFilePath ?? "Unsaved";

            RebuildEcuList();

            suppressDirtyTracking = false;
            UpdateTitleState();
            UpdateButtonState();
        }

        private void RebuildEcuList(int preferredIndex = 0)
        {
            suppressSelectionEvents = true;
            ecuListBox.Items.Clear();

            foreach (var group in currentConfig.Ecus ?? Enumerable.Empty<ECUGroupJson>())
            {
                ecuListBox.Items.Add(FormatEcuListItem(group));
            }

            if (ecuListBox.Items.Count > 0)
            {
                ecuListBox.SelectedIndex = Math.Clamp(preferredIndex, 0, ecuListBox.Items.Count - 1);
            }
            else
            {
                currentEcuIndex = -1;
                requestRows.Clear();
                ecuNameTextBox.Clear();
                requestIdTextBox.Clear();
                responseIdTextBox.Clear();
            }

            suppressSelectionEvents = false;

            if (ecuListBox.Items.Count > 0)
            {
                LoadEcuIntoEditor(ecuListBox.SelectedIndex);
            }

            UpdateButtonState();
        }

        private void LoadEcuIntoEditor(int index)
        {
            if (currentConfig.Ecus == null || index < 0 || index >= currentConfig.Ecus.Count)
            {
                currentEcuIndex = -1;
                return;
            }

            currentEcuIndex = index;
            var selectedGroup = currentConfig.Ecus[index];

            suppressDirtyTracking = true;
            ecuNameTextBox.Text = selectedGroup.Name;
            requestIdTextBox.Text = FormatUInt(selectedGroup.RequestId);
            responseIdTextBox.Text = FormatUInt(selectedGroup.ResponseId);

            requestRows.RaiseListChangedEvents = false;
            requestRows.Clear();
            foreach (var request in selectedGroup.Requests)
            {
                requestRows.Add(EditableRequestRow.FromRequest(request));
            }
            requestRows.RaiseListChangedEvents = true;
            requestRows.ResetBindings();
            suppressDirtyTracking = false;

            UpdateButtonState();
        }

        private void BeginNewConfiguration()
        {
            currentConfig = LoggingConfigFileService.CreateDefaultConfig();
            currentFilePath = null;
            currentLoadedConfigName = null;
            UpdateConfigPickerSelection(null);
            BindConfigurationToUi();
            SetDirty(false);
        }

        private bool ConfirmDiscardUnsavedChanges()
        {
            if (!isDirty)
            {
                return true;
            }

            var result = MessageBox.Show(
                "You have unsaved logging config changes. Discard them?",
                "Unsaved Changes",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            return result == DialogResult.Yes;
        }

        private void RefreshConfigsButton_Click(object? sender, EventArgs e)
        {
            LoadAvailableConfigurations(currentLoadedConfigName);
        }

        private void ConfigPickerComboBox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (suppressSelectionEvents)
            {
                return;
            }

            var selectedConfigName = configPickerComboBox.SelectedItem?.ToString();
            if (string.IsNullOrWhiteSpace(selectedConfigName) || string.Equals(selectedConfigName, currentLoadedConfigName, StringComparison.Ordinal))
            {
                return;
            }

            if (!ConfirmDiscardUnsavedChanges())
            {
                UpdateConfigPickerSelection(currentLoadedConfigName);
                return;
            }

            LoadConfigurationByName(selectedConfigName);
        }

        private void NewConfigButton_Click(object? sender, EventArgs e)
        {
            if (!ConfirmDiscardUnsavedChanges())
            {
                return;
            }

            BeginNewConfiguration();
        }

        private void SaveConfigButton_Click(object? sender, EventArgs e)
        {
            SaveCurrentConfiguration(saveAs: false);
        }

        private void SaveAsConfigButton_Click(object? sender, EventArgs e)
        {
            SaveCurrentConfiguration(saveAs: true);
        }

        private void SaveCurrentConfiguration(bool saveAs)
        {
            requestsDataGridView.EndEdit();

            if (!PersistSelectedEcuEdits(out var validationError))
            {
                MessageBox.Show(validationError, "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            currentConfig.Name = configNameTextBox.Text.Trim();
            currentConfig.Description = configDescriptionTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(currentConfig.Name))
            {
                MessageBox.Show("Please enter a configuration name before saving.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string? filePath = currentFilePath;
            if (saveAs || string.IsNullOrWhiteSpace(filePath))
            {
                filePath = PromptForSavePath();
                if (string.IsNullOrWhiteSpace(filePath))
                {
                    return;
                }
            }
            else
            {
                // A shipped configuration is saved as a copy in the user's folder, which then replaces it.
                filePath = LoggingConfigFileService.GetSavePath(filePath, LoggingConfigFileService.GetPreferredConfigDirectory());
            }

            try
            {
                LoggingConfigFileService.SaveEditableConfig(currentConfig, filePath);
                currentFilePath = filePath;

                var savedConfigName = Path.GetFileNameWithoutExtension(filePath);
                currentLoadedConfigName = savedConfigName;
                LoadAvailableConfigurations(savedConfigName);
                filePathValueTextBox.Text = filePath;
                SetDirty(false);
                ConfigurationSaved?.Invoke(savedConfigName);

                MessageBox.Show($"Saved logging configuration to:\n{filePath}", "Configuration Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save configuration: {ex.Message}", "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private string? PromptForSavePath()
        {
            using var dialog = new SaveFileDialog
            {
                Filter = "JSON files (*.json)|*.json",
                DefaultExt = "json",
                AddExtension = true,
                InitialDirectory = LoggingConfigFileService.GetPreferredConfigDirectory(),
                FileName = BuildSuggestedFileName()
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return null;
            }

            var selectedPath = Path.GetFullPath(dialog.FileName);
            var configDirectory = Path.GetFullPath(LoggingConfigFileService.GetPreferredConfigDirectory());
            var selectedDirectory = Path.GetDirectoryName(selectedPath);
            var isInsideConfigDirectory = !string.IsNullOrWhiteSpace(selectedDirectory)
                && (string.Equals(Path.GetFullPath(selectedDirectory), configDirectory, StringComparison.OrdinalIgnoreCase)
                    || Path.GetFullPath(selectedDirectory).StartsWith($"{configDirectory}{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));

            if (!isInsideConfigDirectory)
            {
                MessageBox.Show(
                    $"Please save logging configs inside:\n{configDirectory}",
                    "Save Location Required",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return null;
            }

            return selectedPath;
        }

        private string BuildSuggestedFileName()
        {
            var nameSource = string.IsNullOrWhiteSpace(configNameTextBox.Text)
                ? "custom-logging-config"
                : configNameTextBox.Text.Trim().ToLowerInvariant();

            var invalidChars = Path.GetInvalidFileNameChars();
            var sanitized = new string(nameSource
                .Select(ch => invalidChars.Contains(ch) ? '-' : ch)
                .ToArray());

            sanitized = string.Join("-", sanitized
                .Split([' ', '_', '-'], StringSplitOptions.RemoveEmptyEntries));

            return string.IsNullOrWhiteSpace(sanitized) ? "custom-logging-config.json" : $"{sanitized}.json";
        }

        private void EditorField_TextChanged(object? sender, EventArgs e)
        {
            SetDirty();
        }

        private void AddEcuButton_Click(object? sender, EventArgs e)
        {
            if (!PersistSelectedEcuEdits(out var error))
            {
                MessageBox.Show(error, "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            currentConfig.Ecus ??= new List<ECUGroupJson>();
            currentConfig.Ecus.Add(new ECUGroupJson
            {
                Name = $"ECU {currentConfig.Ecus.Count + 1}",
                RequestId = ECUDefinition.ECM.RequestId,
                ResponseId = ECUDefinition.ECM.ResponseId,
                Requests = new List<OBDRequestJson>()
            });

            RebuildEcuList(currentConfig.Ecus.Count - 1);
            SetDirty();
        }

        private void RemoveEcuButton_Click(object? sender, EventArgs e)
        {
            if (currentConfig.Ecus == null || currentEcuIndex < 0 || currentEcuIndex >= currentConfig.Ecus.Count)
            {
                return;
            }

            if (currentConfig.Ecus.Count == 1)
            {
                MessageBox.Show("A logging configuration needs at least one ECU.", "Cannot Remove", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            currentConfig.Ecus.RemoveAt(currentEcuIndex);
            RebuildEcuList(Math.Max(0, currentEcuIndex - 1));
            SetDirty();
        }

        private void EcuListBox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (suppressSelectionEvents)
            {
                return;
            }

            var requestedIndex = ecuListBox.SelectedIndex;
            if (requestedIndex == currentEcuIndex)
            {
                return;
            }

            if (!PersistSelectedEcuEdits(out var error))
            {
                suppressSelectionEvents = true;
                ecuListBox.SelectedIndex = currentEcuIndex;
                suppressSelectionEvents = false;
                MessageBox.Show(error, "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (requestedIndex >= 0)
            {
                LoadEcuIntoEditor(requestedIndex);
            }
        }

        private bool PersistSelectedEcuEdits(out string errorMessage)
        {
            errorMessage = string.Empty;

            if (currentConfig.Ecus == null || currentEcuIndex < 0 || currentEcuIndex >= currentConfig.Ecus.Count)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(ecuNameTextBox.Text))
            {
                errorMessage = "ECU name cannot be empty.";
                return false;
            }

            if (!TryParseUIntValue(requestIdTextBox.Text, out var requestId))
            {
                errorMessage = "Request ID must be a valid decimal or hex value like 0x7E0.";
                return false;
            }

            if (!TryParseUIntValue(responseIdTextBox.Text, out var responseId))
            {
                errorMessage = "Response ID must be a valid decimal or hex value like 0x7E8.";
                return false;
            }

            var convertedRequests = new List<OBDRequestJson>();
            for (int i = 0; i < requestRows.Count; i++)
            {
                var row = requestRows[i];
                if (!TryConvertRowToRequest(row, out var request, out errorMessage))
                {
                    errorMessage = $"Request {i + 1}: {errorMessage}";
                    return false;
                }

                convertedRequests.Add(request);
            }

            var targetGroup = currentConfig.Ecus[currentEcuIndex];
            targetGroup.Name = ecuNameTextBox.Text.Trim();
            targetGroup.RequestId = requestId;
            targetGroup.ResponseId = responseId;
            targetGroup.Requests = convertedRequests;

            suppressSelectionEvents = true;
            ecuListBox.Items[currentEcuIndex] = FormatEcuListItem(targetGroup);
            suppressSelectionEvents = false;
            ReloadOrderedRequestsIntoGrid(convertedRequests);
            return true;
        }

        private bool TryConvertRowToRequest(EditableRequestRow row, out OBDRequestJson request, out string errorMessage)
        {
            request = new OBDRequestJson();
            errorMessage = string.Empty;

            var normalizedType = row.Type?.Trim();
            if (normalizedType is null
                || (!string.Equals(normalizedType, "Mode01", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(normalizedType, "Mode22", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(normalizedType, "Mode21", StringComparison.OrdinalIgnoreCase)))
            {
                errorMessage = "Type must be Mode01, Mode22 or Mode21.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(row.Name))
            {
                errorMessage = "Request name cannot be empty.";
                return false;
            }

            request.Type = normalizedType;
            request.Name = row.Name.Trim();
            request.Description = row.Description?.Trim() ?? string.Empty;
            request.Category = row.Category?.Trim() ?? string.Empty;
            request.Unit = row.Unit?.Trim() ?? string.Empty;

            if (string.Equals(normalizedType, "Mode01", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryParseByteList(row.PidsText, out var pids))
                {
                    errorMessage = "Mode01 requests need one or more PIDs separated by commas.";
                    return false;
                }

                request.Pids = pids;
                request.PidHigh = null;
                request.PidLow = null;
                return true;
            }

            if (string.Equals(normalizedType, "Mode21", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryParseByteValue(row.RecordIdText, out var recordId))
                {
                    errorMessage = "Record ID must be a valid byte value.";
                    return false;
                }

                // Blank means the default. Decimal only: "200" must not be read as hex.
                int intervalMs = Mode21Request.DefaultIntervalMs;
                if (!string.IsNullOrWhiteSpace(row.IntervalMsText)
                    && (!int.TryParse(row.IntervalMsText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out intervalMs)
                        || intervalMs is < Mode21Request.MinIntervalMs or > Mode21Request.MaxIntervalMs))
                {
                    errorMessage = $"Interval must be {Mode21Request.MinIntervalMs} to {Mode21Request.MaxIntervalMs} ms.";
                    return false;
                }

                request.RecordId = recordId;
                request.IntervalMs = intervalMs;
                return true;
            }

            if (!TryParseByteValue(row.PidHighText, out var pidHigh))
            {
                errorMessage = "PID High must be a valid byte value.";
                return false;
            }

            if (!TryParseByteValue(row.PidLowText, out var pidLow))
            {
                errorMessage = "PID Low must be a valid byte value.";
                return false;
            }

            request.Pids = null;
            request.PidHigh = pidHigh;
            request.PidLow = pidLow;
            return true;
        }

        private void AddRequestButton_Click(object? sender, EventArgs e)
        {
            using var dialog = new AddRequestDialog();
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            requestRows.Add(dialog.BuildRow());

            var lastRowIndex = requestRows.Count - 1;
            if (lastRowIndex >= 0 && lastRowIndex < requestsDataGridView.Rows.Count)
            {
                requestsDataGridView.ClearSelection();
                var gridRow = requestsDataGridView.Rows[lastRowIndex];
                gridRow.Selected = true;
                if (gridRow.Cells.Count > 0)
                {
                    requestsDataGridView.CurrentCell = gridRow.Cells[Math.Min(1, gridRow.Cells.Count - 1)];
                }
            }

            SetDirty();
        }

        private void RemoveRequestButton_Click(object? sender, EventArgs e)
        {
            if (requestsDataGridView.CurrentRow?.DataBoundItem is not EditableRequestRow requestRow)
            {
                return;
            }

            requestRows.Remove(requestRow);
            SetDirty();
        }

        private void MoveRequestUpButton_Click(object? sender, EventArgs e)
        {
            MoveSelectedRequest(-1);
        }

        private void MoveRequestDownButton_Click(object? sender, EventArgs e)
        {
            MoveSelectedRequest(1);
        }

        private void MoveSelectedRequest(int direction)
        {
            if (requestsDataGridView.CurrentRow?.DataBoundItem is not EditableRequestRow requestRow)
            {
                return;
            }

            var currentIndex = requestRows.IndexOf(requestRow);
            if (currentIndex < 0)
            {
                return;
            }

            var newIndex = currentIndex + direction;
            if (newIndex < 0 || newIndex >= requestRows.Count)
            {
                return;
            }

            requestRows.RemoveAt(currentIndex);
            requestRows.Insert(newIndex, requestRow);
            requestsDataGridView.ClearSelection();
            var targetRow = requestsDataGridView.Rows[newIndex];
            targetRow.Selected = true;
            if (targetRow.Cells.Count > 0)
            {
                requestsDataGridView.CurrentCell = targetRow.Cells[Math.Min(1, targetRow.Cells.Count - 1)];
            }
            SetDirty();
        }

        private void RequestsDataGridView_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
        {
            if (requestsDataGridView.IsCurrentCellDirty)
            {
                requestsDataGridView.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        }

        private void RequestsDataGridView_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0)
            {
                SetDirty();
            }
        }

        private void RequestsDataGridView_UserDeletingRow(object? sender, DataGridViewRowCancelEventArgs e)
        {
            SetDirty();
        }

        private void SetDirty(bool dirty = true)
        {
            if (suppressDirtyTracking)
            {
                return;
            }

            isDirty = dirty;
            UpdateTitleState();
            UpdateButtonState();
        }

        private void UpdateTitleState()
        {
            metadataGroupBox.Text = isDirty ? "Configuration Details *" : "Configuration Details";
        }

        private void UpdateButtonState()
        {
            var hasEcuSelection = currentEcuIndex >= 0;
            removeEcuButton.Enabled = (currentConfig.Ecus?.Count ?? 0) > 1;
            addRequestButton.Enabled = hasEcuSelection;
            removeRequestButton.Enabled = hasEcuSelection && requestRows.Count > 0;
            moveRequestUpButton.Enabled = hasEcuSelection && requestRows.Count > 1;
            moveRequestDownButton.Enabled = hasEcuSelection && requestRows.Count > 1;
            saveConfigButton.Enabled = (currentConfig.Ecus?.Count ?? 0) > 0;
            saveAsConfigButton.Enabled = saveConfigButton.Enabled;
        }

        private static string FormatEcuListItem(ECUGroupJson group)
        {
            return $"{group.Name} [{FormatUInt(group.RequestId)}]";
        }

        private void ReloadOrderedRequestsIntoGrid(IReadOnlyCollection<OBDRequestJson> orderedRequests)
        {
            suppressDirtyTracking = true;
            requestRows.RaiseListChangedEvents = false;
            requestRows.Clear();
            foreach (var request in orderedRequests)
            {
                requestRows.Add(EditableRequestRow.FromRequest(request));
            }
            requestRows.RaiseListChangedEvents = true;
            requestRows.ResetBindings();
            suppressDirtyTracking = false;
            UpdateButtonState();
        }

        private static string FormatUInt(uint value)
        {
            return $"0x{value:X}";
        }

        private static bool TryParseUIntValue(string text, out uint value)
        {
            value = 0;

            var normalized = text.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return false;
            }

            if (normalized.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                return uint.TryParse(normalized[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
            }

            if (uint.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }

            return uint.TryParse(normalized, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryParseByteValue(string text, out byte value)
        {
            value = 0;

            if (!TryParseUIntValue(text, out var parsedValue) || parsedValue > byte.MaxValue)
            {
                return false;
            }

            value = (byte)parsedValue;
            return true;
        }

        private static bool TryParseByteList(string text, out byte[] values)
        {
            values = Array.Empty<byte>();
            var tokens = text
                .Split([',', ';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

            if (tokens.Length == 0)
            {
                return false;
            }

            var parsedValues = new List<byte>();
            foreach (var token in tokens)
            {
                if (!TryParseByteValue(token, out var value))
                {
                    return false;
                }

                parsedValues.Add(value);
            }

            values = parsedValues.ToArray();
            return true;
        }

        private void UpdateConfigPickerSelection(string? configName)
        {
            suppressSelectionEvents = true;
            configPickerComboBox.SelectedIndex = string.IsNullOrWhiteSpace(configName)
                ? -1
                : configPickerComboBox.Items.IndexOf(configName);
            suppressSelectionEvents = false;
        }

        private static void EnableDoubleBuffering(Control control)
        {
            typeof(Control)
                .GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(control, true, null);
        }
    }
}
