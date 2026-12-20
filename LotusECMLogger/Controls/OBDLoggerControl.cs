using SAE.J2534;
using LotusECMLogger.Services;
using LotusECMLogger.Services.Broker;
using LotusECMLogger.Services.Logging;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace LotusECMLogger.Controls
{
    public partial class OBDLoggerControl : UserControl
    {
        // Used to prevent system sleep while logging is active
        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint esFlags);
        private const uint ES_CONTINUOUS = 0x80000000u;
        private const uint ES_SYSTEM_REQUIRED = 0x00000001u;

        public const int LogFileToUIRatio = 8; // UI update every 8th log entry

        /// <summary>
        /// Event fired when refresh rate is updated
        /// </summary>
        public event Action<float>? RefreshRateUpdated;

        // Holds the latest value along with the running min/max for a parameter.
        // These statistics are display-only and are never written to the log file.
        private sealed class LiveDataStat
        {
            public float Current;
            public float Min;
            public float Max;
        }

        private J2534LoggingService? logger;
        private readonly ConcurrentDictionary<string, LiveDataStat> liveData = new();
        private DateTime lastUpdateTime = DateTime.Now;
        private DateTime lastListViewUpdate = DateTime.MinValue;
        private string selectedObdConfigName = "NO CONFIG";

        // The grid is updated in place rather than rebuilt. Clearing and re-adding every row threw
        // away the scroll position and selection several times a second, and the row order came from
        // enumerating a ConcurrentDictionary, which guarantees none — so rows visibly reshuffled
        // while being read. These two keep a stable, sorted row per parameter for the whole run.
        private readonly List<string> displayOrder = new();
        private readonly Dictionary<string, ListViewItem> rowsByName = new();

        // Whether someone else (the ABS probe or sniff, the T6 flasher) holds the whole adapter, which refuses the
        // logger's own whole-adapter lease; logging itself does not count (J2534-session-broker-plan.md, Phase 7).
        private readonly AdapterAvailability adapter;

        private bool _isLogging = false;
        public bool IsLogging
        {
            get => _isLogging;
            private set
            {
                if (_isLogging != value)
                {
                    _isLogging = value;
                    UpdateButtons();
                }
            }
        }

        /// <summary>
        /// Start is off while logging and while someone else holds the whole adapter. A CCP session or another shared
        /// use also refuses the start, but only when it is tried, with the holder's name: greying the button for every
        /// shared lease would hide why.
        /// </summary>
        private void UpdateButtons()
        {
            startLoggerButton.Enabled = !_isLogging && !adapter.Blocked;
            stopLoggerButton.Enabled = _isLogging;
        }

        /// <summary>The adapter's broker; null means the app's <see cref="J2534Broker.Shared"/>.</summary>
        private readonly J2534Broker? broker;

        /// <summary>Tells the user about a failure (message, title, icon). Replaceable so UI tests can read it.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal Action<string, string, MessageBoxIcon> Notify { get; set; } =
            (text, title, icon) => MessageBox.Show(text, title, MessageBoxButtons.OK, icon);

        /// <summary>Names each run's log file. Replaceable so UI tests stay out of the user's Documents.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal Func<string> NextLogPath { get; set; } = () => LoggerPaths.TimestampedCsvPath("LiveData");

        /// <summary>Wraps each run's CSV sink; see <see cref="J2534LoggingService.WrapSink"/>.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal Func<ISampleSink, ISampleSink> WrapSink { get; set; } = sink => sink;

        public OBDLoggerControl() : this(null) { }

        internal OBDLoggerControl(J2534Broker? broker)
        {
            this.broker = broker;
            InitializeComponent();
            adapter = AdapterAvailability.Track(this, UpdateButtons, broker, J2534LoggingService.LeaseHolder);

            // Enable double buffering for smoother scrolling
            liveDataView.GetType().GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(liveDataView, true, null);

            // Initialize ListView columns
            InitializeListView();

            GuiIcons.ApplyToButton(startLoggerButton, GuiIcons.Play);
            GuiIcons.ApplyToButton(stopLoggerButton, GuiIcons.Stop);

            // Populate OBD config menu
            RefreshAvailableConfigurations();

            // Initial button state
            IsLogging = false;

            Dock = DockStyle.Fill;
        }

        private void InitializeListView()
        {
            liveDataView.Columns.Add("Parameter", 200);
            liveDataView.Columns.Add("Value", 100);
            liveDataView.Columns.Add("Minimum", 100);
            liveDataView.Columns.Add("Maximum", 100);
        }

        public void RefreshAvailableConfigurations(string? preferredConfigName = null)
        {
            obdConfigComboBox.Items.Clear();
            var configs = MultiECUConfigurationLoader.GetAvailableConfigurations();
            if (configs.Count == 0)
            {
                obdConfigComboBox.Items.Add("No configs found");
                obdConfigComboBox.SelectedIndex = 0;
                obdConfigComboBox.Enabled = false;
                selectedObdConfigName = "NO CONFIG";
                return;
            }
            foreach (var config in configs)
            {
                obdConfigComboBox.Items.Add(config);
            }

            var selectedConfig = preferredConfigName;
            if (string.IsNullOrWhiteSpace(selectedConfig) || !configs.Contains(selectedConfig))
            {
                selectedConfig = configs.Contains(selectedObdConfigName) ? selectedObdConfigName : configs[0];
            }

            obdConfigComboBox.SelectedItem = selectedConfig;
            selectedObdConfigName = selectedConfig;
        }

        private void ObdConfigComboBox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (obdConfigComboBox.SelectedItem == null) return;
            selectedObdConfigName = obdConfigComboBox.SelectedItem.ToString() ?? "NO CONFIG";
        }

        private void StartLoggerButton_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(selectedObdConfigName))
            {
                Notify("Please select an OBD configuration before starting the logger.", "Configuration Required", MessageBoxIcon.Warning);
                return;
            }

            MultiECUConfiguration config;
            try
            {
                // Load configuration (supports both legacy single-ECU and new multi-ECU formats)
                config = MultiECUConfiguration.LoadFromConfig(selectedObdConfigName);
            }
            catch (Exception ex)
            {
                Notify($"Failed to load OBD configuration: {ex.Message}", "Config Error", MessageBoxIcon.Error);
                return;
            }

            try
            {
                ResetLiveDataView();
                ShowDroppedRows(0);
                IsLogging = true;
                var outfn = NextLogPath();
                // The callbacks name the run they come from: they are queued to the UI thread, so one can arrive
                // after its run was stopped, or even after the next one started.
                J2534LoggingService? run = null;
                run = new J2534LoggingService(outfn, data => Logger_DataLogged(run, data),
                    ex => Logger_ExceptionOccurred(run, ex), config, broker) { WrapSink = WrapSink };
                logger = run;
                run.Start();
                currentLogfileName.Text = outfn;
            }
            // The broker refused (another feature holds the adapter), the adapter is missing or busy, or it
            // refused the logger's channel or filters. Start has already given the adapter back.
            catch (Exception ex) when (ex is BrokerBusyException or IOException)
            {
                logger?.Dispose();
                logger = null;
                Notify(ex.Message, "Cannot Start Logging", MessageBoxIcon.Error);
                IsLogging = false;
            }
        }

        private void StopLoggerButton_Click(object? sender, EventArgs e)
        {
            StopLogger();
        }

        /// <summary>
        /// Stops the logger. Can be called externally when form is closing.
        /// </summary>
        public void StopLogger()
        {
            // Dispose rather than just Stop, so each run releases its worker-thread resources
            // instead of abandoning them until the control itself is torn down. Dispose calls
            // Stop internally and is safe to call more than once.
            if (logger is { } stopped)
            {
                stopped.Dispose();
                // Left on screen until the next run starts: the log just closed has gaps.
                ShowDroppedRows(stopped.DroppedRows);
            }
            logger = null;
            IsLogging = false;
            currentLogfileName.Text = "No Log File";
            SetThreadExecutionState(ES_CONTINUOUS);
        }

        /// <summary>Warns that the log is missing rows because the disk fell behind. Hidden while there are none.</summary>
        private void ShowDroppedRows(long dropped)
        {
            droppedRowsLabel.Text = $"Dropped rows: {dropped}";
            droppedRowsLabel.Visible = dropped > 0;
        }

        // Queues an action to the UI thread, silently dropping it if the control is disposed or the window
        // handle is gone. It must not wait for the action to run (Invoke): stopping a run makes the UI thread
        // wait for the logger thread, which would then be waiting here for the UI thread.
        private void SafeUIInvoke(Action action)
        {
            if (IsDisposed || Disposing)
                return;

            if (InvokeRequired)
            {
                try { BeginInvoke(action); }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
                return;
            }

            if (IsDisposed || Disposing)
                return;

            action();
        }

        private void Logger_DataLogged(J2534LoggingService? run, List<LiveDataReading> data)
        {
            SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED);

            // Taken here, not on the UI thread: updates that queued up behind a busy UI then run back to back,
            // which would show as an absurd refresh rate.
            DateTime now = DateTime.Now;
            SafeUIInvoke(() =>
            {
                if (run != logger) return; // stopped, or replaced by a later run
                float refreshRate = LogFileToUIRatio * 1000 / (float)(now - lastUpdateTime).TotalMilliseconds;
                lastUpdateTime = now;

                foreach (var r in data)
                {
                    float value = (float)r.value_f;
                    if (liveData.TryGetValue(r.name, out var stat))
                    {
                        stat.Current = value;
                        // A channel with no value now (NaN) keeps its range, and takes its first from the first value.
                        if (value < stat.Min || float.IsNaN(stat.Min)) stat.Min = value;
                        if (value > stat.Max || float.IsNaN(stat.Max)) stat.Max = value;
                    }
                    else
                    {
                        liveData[r.name] = new LiveDataStat { Current = value, Min = value, Max = value };
                    }
                }

                UpdateListView();
                RefreshRateUpdated?.Invoke(refreshRate);
            });
        }

        private void UpdateListView()
        {
            DateTime now = DateTime.Now;
            if ((now - lastListViewUpdate).TotalMilliseconds < 66)
                return;
            lastListViewUpdate = now;

            // Parameters only ever appear (the first time the ECU answers for one) and never go
            // away mid-run, so a count change is a reliable and cheap signal that rows are missing.
            if (liveData.Count != displayOrder.Count)
                AddMissingRows();

            liveDataView.BeginUpdate();
            foreach (var name in displayOrder)
            {
                if (liveData.TryGetValue(name, out var stat) && rowsByName.TryGetValue(name, out var item))
                {
                    SetCell(item, 1, stat.Current);
                    SetCell(item, 2, stat.Min);
                    SetCell(item, 3, stat.Max);
                }
            }
            liveDataView.EndUpdate();
            ShowDroppedRows(logger?.DroppedRows ?? 0);
        }

        /// <summary>
        /// Writes a cell only when its text actually changed — assigning <c>Text</c> invalidates the
        /// row whether or not the value differs, and most parameters are steady between refreshes.
        /// </summary>
        private static void SetCell(ListViewItem item, int index, float value)
        {
            string text = float.IsNaN(value) ? "—" : value.ToString("F2");
            if (item.SubItems[index].Text != text)
                item.SubItems[index].Text = text;
        }

        /// <summary>
        /// Splices newly-seen parameters into their sorted position, leaving existing rows — and the
        /// user's scroll position and selection — untouched.
        /// </summary>
        private void AddMissingRows()
        {
            displayOrder.Clear();
            displayOrder.AddRange(liveData.Keys);
            displayOrder.Sort(StringComparer.OrdinalIgnoreCase);

            // Every name before index i is already present at that index, so inserting a missing
            // name at i keeps the grid in the same order as displayOrder.
            for (int i = 0; i < displayOrder.Count; i++)
            {
                string name = displayOrder[i];
                if (rowsByName.ContainsKey(name))
                    continue;

                var item = new ListViewItem([name, "", "", ""]);
                rowsByName[name] = item;
                liveDataView.Items.Insert(i, item);
            }
        }

        /// <summary>Drops every row. Only used when a new run starts, never during one.</summary>
        private void ResetLiveDataView()
        {
            liveData.Clear();
            displayOrder.Clear();
            rowsByName.Clear();
            liveDataView.Items.Clear();
            lastListViewUpdate = DateTime.MinValue;
        }

        private void Logger_ExceptionOccurred(J2534LoggingService? run, Exception ex)
        {
            SafeUIInvoke(() =>
            {
                if (run != logger) return; // stopped, or replaced by a later run
                StopLogger();

                string errorMessage = ex switch
                {
                    J2534AdapterException j2534Ex => $"J2534 Interface Error: {j2534Ex.Message}",
                    TimeoutException => "Communication timeout with ECM. Please check connections.",
                    UnauthorizedAccessException => "Unable to access log file. Check file permissions.",
                    IOException ioEx => $"File I/O Error: {ioEx.Message}",
                    _ => $"Unexpected error: {ex.Message}"
                };

                Notify(errorMessage, "Logger Error", MessageBoxIcon.Error);
            });
        }
    }
}
