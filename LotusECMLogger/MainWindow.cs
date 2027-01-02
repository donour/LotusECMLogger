using LotusECMLogger.Services;
using LotusECMLogger.Services.Broker;
using LotusECMLogger.Services.Ccp;
using LotusECMLogger.Controls;
using System.Diagnostics;

namespace LotusECMLogger
{
    public partial class MainWindow : Form
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer? components = null;

        private OBDLoggerControl? obdLoggerControl;
        private PerformanceHistoryControl? performanceHistoryControl;

        // One CCP session (and J2534 adapter) shared by the Live Tuning tab, the high-speed logger, Snapshots, Erase Model
        // Info and the Vehicle Info probe; it opens on first use and closes when the last of them lets go.
        private readonly CcpSessionHost ccpHost = HighSpeedLogService.CreateJ2534Host();
        private readonly TabPage ccpTab = new("Live Tuning") { Name = "ccpTab", UseVisualStyleBackColor = true };
        private CcpControl? ccpControl;

        // Passive raw CAN capture; it holds the whole adapter while it runs.
        private readonly TabPage canMonitorTab = new("CAN Monitor") { Name = "canMonitorTab", UseVisualStyleBackColor = true };
        private CanMonitorControl? canMonitorControl;

        // Erase Model Info needs a CCP session: off while someone else holds the whole adapter (it used to be
        // switched off by the logger's state; the controls follow the broker the same way, Phase 7).
        private readonly AdapterAvailability adapter;

        public MainWindow()
        {
            InitializeComponent();
            adapter = AdapterAvailability.Track(this, UpdateAdapterMenus);

            // The Live Tuning tab sits beside Snapshots, the other direct ECU-memory tool.
            mainTabControl.TabPages.Insert(mainTabControl.TabPages.IndexOf(snapshotsTab) + 1, ccpTab);
            mainTabControl.TabPages.Add(canMonitorTab);

            // Handle form closing to ensure logger is stopped
            this.FormClosing += MainWindow_FormClosing;
            this.FormClosed += (_, _) =>
            {
                ccpHost.Dispose();
                J2534Broker.Shared.Dispose();
            };

            // Wire up logging config editor event (references obdLoggerControl, must be done in code)
            loggingConfigEditorControl.ConfigurationSaved += configName => obdLoggerControl?.RefreshAvailableConfigurations(configName);

            // Add OBD Logger control to Live Data tab
            try
            {
                obdLoggerControl = new OBDLoggerControl
                {
                    Dock = DockStyle.Fill
                };
                obdLoggerControl.RefreshRateUpdated += OnRefreshRateUpdated;
                loggerTab.Controls.Clear();
                loggerTab.Controls.Add(obdLoggerControl);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to initialize Logger tab: {ex.Message}", "Startup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // Add the persistent Mode 22 performance-history reader.
            try
            {
                performanceHistoryControl = new PerformanceHistoryControl
                {
                    Dock = DockStyle.Fill
                };
                performanceHistoryTab.Controls.Add(performanceHistoryControl);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to initialize Performance History tab: {ex.Message}", "Startup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // Replace ECU Coding tab content with modular control
            try
            {
                var ecuService = new J2534EcuCodingService();
                var ecuControl = new EcuCodingControl(ecuService)
                {
                    Dock = DockStyle.Fill
                };
                codingDataTab.Controls.Clear();
                codingDataTab.Controls.Add(ecuControl);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to initialize ECU Coding tab: {ex.Message}", "Startup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // Add the Snapshots tab: flash downloads over the shared CCP session.
            try
            {
                var snapshotsControl = new SnapshotsControl(ccpHost)
                {
                    Dock = DockStyle.Fill
                };
                snapshotsTab.Controls.Clear();
                snapshotsTab.Controls.Add(snapshotsControl);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to initialize Snapshots tab: {ex.Message}", "Startup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // Add high-speed CAN channel logging control
            try
            {
                var hsService = new HighSpeedLogService(ccpHost);
                vehicleInfoControl.HighSpeedProbeService = hsService;
                var hsControl = new HighSpeedLogControl(hsService)
                {
                    Dock = DockStyle.Fill
                };
                highSpeedLogTab.Controls.Clear();
                highSpeedLogTab.Controls.Add(hsControl);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to initialize High-Speed Log tab: {ex.Message}", "Startup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // Add the Live Tuning tab (connect, identify, read and checksum ECU memory over the shared session)
            try
            {
                ccpControl = new CcpControl(ccpHost) { Dock = DockStyle.Fill };
                ccpTab.Controls.Clear();
                ccpTab.Controls.Add(ccpControl);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to initialize Live Tuning tab: {ex.Message}", "Startup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // Add ABS/ESP diagnostics control
            try
            {
                var absService = new J2534AbsService();
                var absControl = new AbsControl(absService)
                {
                    Dock = DockStyle.Fill
                };
                absTab.Controls.Clear();
                absTab.Controls.Add(absControl);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to initialize ABS tab: {ex.Message}", "Startup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // Add the raw CAN bus monitor
            try
            {
                canMonitorControl = new CanMonitorControl { Dock = DockStyle.Fill };
                canMonitorTab.Controls.Clear();
                canMonitorTab.Controls.Add(canMonitorControl);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to initialize CAN Monitor tab: {ex.Message}", "Startup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // Add the OBD-II emissions (inspection readiness) check
            try
            {
                var emissionsControl = new EmissionsControl(new J2534EmissionsService())
                {
                    Dock = DockStyle.Fill
                };
                emissionsTab.Controls.Clear();
                emissionsTab.Controls.Add(emissionsControl);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to initialize Emissions tab: {ex.Message}", "Startup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            BuildPages();
            InstallSidebar();
        }

        /// <summary>
        /// Handle refresh rate updates from the logger control
        /// </summary>
        private void OnRefreshRateUpdated(float refreshRate)
        {
            refreshRateLabel.Text = $"Refresh Rate: {refreshRate:F1} hz";
        }

        /// <summary>
        /// Handle form closing event to ensure logger is safely stopped
        /// </summary>
        private void MainWindow_FormClosing(object? sender, FormClosingEventArgs e)
        {
            // Stop the logger before the form closes
            obdLoggerControl?.StopLogger();
            canMonitorControl?.StopMonitor();
        }

        private void AboutLotusECMLoggerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var ab = new AboutBox1();
            ab.ShowDialog(this);
        }

        private void CLIRunnerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var t6eFlasher = new T6EFlasher();
            t6eFlasher.ShowDialog(this);
        }

        private void UpdateAdapterMenus() => eraseModelInfoToolStripMenuItem.Enabled = !adapter.Blocked;

        private void EraseModelInfoToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using var dialog = new EraseModelInfoDialog(ccpHost);
            dialog.ShowDialog(this);
        }

        private void UnpackCrpToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using var dialog = new CrpUnpackerDialog();
            dialog.ShowDialog(this);
        }

        private void CreateCrpToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using var dialog = new CrpCreatorDialog();
            dialog.ShowDialog(this);
        }

        private void Hc08TpsPatchToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using var dialog = new Hc08TpsPatchDialog();
            dialog.ShowDialog(this);
        }

        private void UserGuideToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var helpDialog = new HelpDialog();
            helpDialog.ShowDialog(this);
        }
    }
}
