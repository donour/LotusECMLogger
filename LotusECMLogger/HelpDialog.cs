using System.Text;

namespace LotusECMLogger
{
    public partial class HelpDialog : Form
    {
        private readonly TreeView navigationTree;
        private readonly RichTextBox contentBox;

        public HelpDialog()
        {
            InitializeComponent();

            // Set form properties
            Text = "LotusECMLogger - User Guide";
            Size = new Size(900, 600);
            MinimumSize = new Size(700, 400);
            StartPosition = FormStartPosition.CenterParent;

            // Create split container. SplitterDistance is assigned after the panels are populated
            // and the container is docked: setting it in the initializer applies it against the
            // control's default 150 px width, where it is clamped and then re-proportioned on the
            // first layout — which left the navigation tree occupying most of the dialog.
            var splitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.Fixed3D
            };

            // Navigation tree
            navigationTree = new TreeView
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10F)
            };
            navigationTree.AfterSelect += NavigationTree_AfterSelect;

            // Content box
            contentBox = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                Font = new Font("Segoe UI", 10F),
                Padding = new Padding(10),
                BackColor = Color.White,
                BorderStyle = BorderStyle.None
            };

            splitContainer.Panel1.Controls.Add(navigationTree);
            splitContainer.Panel2.Controls.Add(contentBox);
            Controls.Add(splitContainer);

            // Keep the navigation pane at a fixed width so resizing the dialog grows the content
            // pane, which is where the reading happens.
            splitContainer.SplitterDistance = 240;
            splitContainer.FixedPanel = FixedPanel.Panel1;
            splitContainer.Panel1MinSize = 180;

            // Populate navigation
            PopulateNavigation();

            // Select first item
            if (navigationTree.Nodes.Count > 0)
            {
                navigationTree.SelectedNode = navigationTree.Nodes[0];
            }
        }

        private void PopulateNavigation()
        {
            navigationTree.Nodes.Clear();

            // Create navigation structure
            var overview = navigationTree.Nodes.Add("overview", "Overview");
            var gettingStarted = navigationTree.Nodes.Add("gettingstarted", "Getting Started");
            var features = navigationTree.Nodes.Add("features", "Features");

            // Add feature sub-nodes
            features.Nodes.Add("vehicleinfo", "Extended Vehicle Information");
            features.Nodes.Add("performance", "Performance History");
            features.Nodes.Add("livedata", "OBD-II Logging");
            features.Nodes.Add("highspeed", "High-Speed Logging");
            features.Nodes.Add("ecucoding", "ECU Coding");
            features.Nodes.Add("setvin", "Set VIN");
            features.Nodes.Add("dynomode", "Dyno Mode");
            var dtc = features.Nodes.Add("dtc", "Diagnostic Trouble Codes");
            dtc.Nodes.Add("mode13", "Mode 0x13 - All Codes");
            features.Nodes.Add("emissions", "Emissions Check");
            features.Nodes.Add("learneddata", "Learned Data Reset");

            // ABS/ESP is a separate module with four distinct procedure groups, so it gets an
            // overview page plus one page per sub-tab rather than a single long topic.
            var abs = features.Nodes.Add("absdiag", "ABS/ESP Diagnostics");
            abs.Nodes.Add("absmodule", "ABS Module Info & Faults");
            abs.Nodes.Add("abslivestate", "ABS Live Internal State");
            abs.Nodes.Add("abstelemetry", "ABS Wheel Speed Telemetry");
            abs.Nodes.Add("absactuation", "ABS Pump & Valve Routines");

            // Live Tuning is one tab with several sub-pages, so it gets an overview plus a page each, like ABS/ESP.
            var ccp = features.Nodes.Add("ccp", "Live Tuning (CCP)");
            ccp.Nodes.Add("ccpmemory", "Memory & Calibration Writes");
            ccp.Nodes.Add("ccptuning", "Calibration & Live Sync");
            ccp.Nodes.Add("ccprecording", "Recording & Replay");
            ccp.Nodes.Add("ccpvariables", "Variables");
            ccp.Nodes.Add("ccptraffic", "Traffic");
            ccp.Nodes.Add("ccpselftest", "Self-Test");

            features.Nodes.Add("snapshots", "Snapshots");
            features.Nodes.Add("canmonitor", "CAN Monitor");
            features.Nodes.Add("flasher", "T6E Calibration Flasher");
            features.Nodes.Add("erasemodel", "Erase Model Info");
            features.Nodes.Add("crptools", "CRP Files (Unpack / Create)");
            features.Nodes.Add("hc08patch", "HC08 TPS Table Patch");

            var adapters = navigationTree.Nodes.Add("adapters", "Supported Adapters");
            var troubleshooting = navigationTree.Nodes.Add("troubleshooting", "Troubleshooting");

            features.Expand();
        }

        private void NavigationTree_AfterSelect(object? sender, TreeViewEventArgs e)
        {
            if (e.Node == null) return;

            contentBox.Clear();

            switch (e.Node.Name)
            {
                case "overview":
                    ShowOverview();
                    break;
                case "gettingstarted":
                    ShowGettingStarted();
                    break;
                case "vehicleinfo":
                    ShowVehicleInfoHelp();
                    break;
                case "performance":
                    ShowPerformanceHistoryHelp();
                    break;
                case "livedata":
                    ShowLiveDataHelp();
                    break;
                case "highspeed":
                    ShowHighSpeedHelp();
                    break;
                case "ecucoding":
                    ShowEcuCodingHelp();
                    break;
                case "setvin":
                    ShowSetVinHelp();
                    break;
                case "dynomode":
                    ShowDynoModeHelp();
                    break;
                case "dtc":
                    ShowDtcHelp();
                    break;
                case "mode13":
                    ShowMode13Help();
                    break;
                case "emissions":
                    ShowEmissionsHelp();
                    break;
                case "learneddata":
                    ShowLearnedDataHelp();
                    break;
                case "absdiag":
                    ShowAbsOverviewHelp();
                    break;
                case "absmodule":
                    ShowAbsModuleHelp();
                    break;
                case "abslivestate":
                    ShowAbsLiveStateHelp();
                    break;
                case "abstelemetry":
                    ShowAbsTelemetryHelp();
                    break;
                case "absactuation":
                    ShowAbsActuationHelp();
                    break;
                case "ccp":
                    ShowCcpOverviewHelp();
                    break;
                case "ccpmemory":
                    ShowCcpMemoryHelp();
                    break;
                case "ccptuning":
                    ShowCcpTuningHelp();
                    break;
                case "ccprecording":
                    ShowCcpRecordingHelp();
                    break;
                case "ccpvariables":
                    ShowCcpVariablesHelp();
                    break;
                case "ccptraffic":
                    ShowCcpTrafficHelp();
                    break;
                case "ccpselftest":
                    ShowCcpSelfTestHelp();
                    break;
                case "snapshots":
                    ShowSnapshotsHelp();
                    break;
                case "canmonitor":
                    ShowCanMonitorHelp();
                    break;
                case "flasher":
                    ShowFlasherHelp();
                    break;
                case "erasemodel":
                    ShowEraseModelHelp();
                    break;
                case "crptools":
                    ShowCrpToolsHelp();
                    break;
                case "hc08patch":
                    ShowHc08TpsPatchHelp();
                    break;
                case "adapters":
                    ShowAdaptersHelp();
                    break;
                case "troubleshooting":
                    ShowTroubleshooting();
                    break;
                default:
                    ShowOverview();
                    break;
            }

            contentBox.SelectionStart = 0;
            contentBox.ScrollToCaret();
        }

        private void AddHeading(string text, int level = 1)
        {
            contentBox.SelectionFont = new Font("Segoe UI", level == 1 ? 14F : 12F, FontStyle.Bold);
            contentBox.SelectionColor = Color.FromArgb(0, 102, 204);
            contentBox.AppendText(text + "\n\n");
        }

        private void AddSubheading(string text)
        {
            contentBox.SelectionFont = new Font("Segoe UI", 11F, FontStyle.Bold);
            contentBox.SelectionColor = Color.FromArgb(51, 51, 51);
            contentBox.AppendText(text + "\n");
        }

        private void AddParagraph(string text)
        {
            contentBox.SelectionFont = new Font("Segoe UI", 10F);
            contentBox.SelectionColor = Color.Black;
            contentBox.AppendText(text + "\n\n");
        }

        private void AddBulletPoint(string text)
        {
            contentBox.SelectionFont = new Font("Segoe UI", 10F);
            contentBox.SelectionColor = Color.Black;
            contentBox.AppendText("  • " + text + "\n");
        }

        private void ShowOverview()
        {
            AddHeading("LotusECMLogger - Overview");

            AddParagraph("LotusECMLogger is a free, open-source logging tool designed specifically for Lotus sports cars. It supports both standard OBD-II Mode 01 and manufacturer-specific OBD-II Mode 22, enabling you to capture a wide range of engine and vehicle data.");

            AddParagraph("With LotusECMLogger, you can log not only generic OBD-II parameters, but also Lotus-specific data such as variable cam control, knock control, and other advanced diagnostics. This makes it an invaluable tool for enthusiasts, tuners, and anyone interested in monitoring or troubleshooting their Lotus vehicle.");

            AddSubheading("Key Features:");
            AddBulletPoint("Supports OBD-II Mode 01: Standard parameters like RPM, speed, coolant temperature, etc.");
            AddBulletPoint("Supports OBD-II Mode 22: Manufacturer-specific channels, including advanced Lotus data.");
            AddBulletPoint("Capture Lotus-specific data: Log unique parameters such as variable cam control, knock control, and more.");
            AddBulletPoint("High-Speed Channel Logging: Stream internal ECU channels over CAN at up to 100 Hz - far faster than OBD-II - for tuning and transient analysis (needs a calibration with the ECU's high-speed logger enabled; see the High-Speed Logging topic).");
            AddBulletPoint("ECU Coding: Read and modify ECU configuration settings for Lotus T6e ECUs.");
            AddBulletPoint("Extended Vehicle Information: Retrieve VIN, ECU details, and calibration data.");
            AddBulletPoint("Performance History: Read the Evora ECU's stored usage histograms, standing-start times, top speeds and RPM, and low-oil-pressure and lateral-G events.");
            AddBulletPoint("Set VIN: Program a new VIN to the ECU using OBD-II Mode 0x3B.");
            AddBulletPoint("Dyno Mode: Enable the ECU's diagnostic override to inhibit faults from external systems (such as ABS) during dyno runs.");
            AddBulletPoint("Diagnostic Trouble Codes: Read and clear engine and transmission DTCs, including the Lotus-only Mode 0x13 service that returns the engine's current, confirmed, and (on Series 1 Evoras) TPMS codes in a single request.");
            AddBulletPoint("Emissions Check: Read every readiness monitor's support and status, the MIL, trouble codes, and the calibration ID and CVN, and judge them against California Smog Check or federal I/M rules before an inspection.");
            AddBulletPoint("Learned Data Reset: Clear adaptive learning values from the ECU.");
            AddBulletPoint("ABS/ESP Diagnostics: Read fault codes, identification, and live internal state from the Bosch ESP8 ABS module; log all four wheel speeds at 100 Hz; and run the pump/valve routines used for brake bleeding.");
            AddBulletPoint("Live Tuning: Connect to the T6 ECU's calibration interface to read, check and write its memory, watch internal variables, and edit calibration tables live with the engine running - with a cursor showing where the ECU is reading each table, and recordings you can replay to see which cells were used.");
            AddBulletPoint("Snapshots: Download the T6 ECU's learned data, calibration and program flash to files over CCP, each checked against the ECU's own checksum.");
            AddBulletPoint("CAN Monitor: Watch every frame on the CAN bus, as a scrolling log or one row per ID with its rate, filter by ID, and save what you captured to CSV. It only listens.");
            AddBulletPoint("T6E Calibration Flasher: Flash calibration files to the ECU (Tools menu).");
            AddBulletPoint("Erase Model Info: Clear stored model info after a firmware migration so the new firmware activates (Tools menu).");
            AddBulletPoint("CRP Files: Unpack a .CRP flash container to inspect or extract its contents, or build one from calibration and firmware files (Tools menu).");
            AddBulletPoint("HC08 TPS Table Patch: Raise the throttle monitor's copy of the TPS max table in a T6 firmware file to match a tuned calibration, and fix its checksum (Tools menu).");
            AddBulletPoint("Free and open source: No cost, no restrictions, and community-driven development.");
        }

        private void ShowGettingStarted()
        {
            AddHeading("Getting Started");

            AddSubheading("Requirements:");
            AddBulletPoint("A J2534-compliant pass-thru device (e.g., Tactrix OpenPort 2.0)");
            AddBulletPoint("USB connection to your computer");
            AddBulletPoint("OBD-II connection to your Lotus vehicle");
            AddBulletPoint("Windows operating system");

            AddParagraph("");

            AddSubheading("Quick Start:");
            AddParagraph("1. Connect your J2534 device to your computer via USB and to your vehicle's OBD-II port.");
            AddParagraph("2. Launch LotusECMLogger.");
            AddParagraph("3. Click OBD-II Logger in the sidebar's Logging group, and select an OBD configuration from the 'Config' dropdown.");
            AddParagraph("4. Click 'Start' to begin logging data. Data will be saved to a CSV file in the Documents\\LotusECMLogger folder.");
            AddParagraph("5. Click 'Stop' when you're done logging.");

            AddSubheading("Navigation:");
            AddParagraph("The sidebar on the left lists every page, grouped under Vehicle, Diagnostics, Logging and ECU memory. Click a page to open it; the strip above the page names it. The arrow keys move through the list, and Ctrl+Tab steps through the pages.");
            AddBulletPoint("Vehicle Information - Read VIN and ECU details, program a new VIN, enable Dyno Mode, and reset learned adaptations");
            AddBulletPoint("Performance History - The Evora ECU's stored usage histograms, standing-start times, top speeds and RPM, and retained events");
            AddBulletPoint("High-Speed Log - High-rate CAN channel logging (needs a calibration with the ECU's high-speed logger enabled)");
            AddBulletPoint("OBD-II Logger - Real-time parameter logging to CSV");
            AddBulletPoint("OBD-II Log Setup - Edit the OBD configurations the OBD-II Logger uses");
            AddBulletPoint("ECU Coding - Modify ECU configuration");
            AddBulletPoint("Diagnostic Trouble Codes - Read and clear engine and transmission fault codes, with a Mode 0x13 sub-tab that reads every code the engine ECU holds (including TPMS on Series 1 Evoras) in one request");
            AddBulletPoint("Emissions - An OBD-II smog check / I/M pre-check: readiness monitors, MIL, trouble codes, and a pass/fail verdict for the inspection program you choose");
            AddBulletPoint("Snapshots - Download the ECU's flash (learned data, calibration, program) to files over CCP");
            AddBulletPoint("Live Tuning - The T6 ECU's calibration interface: memory, variables, a table editor with live sync to the ECU, and recording and replay of tuning sessions");
            AddBulletPoint("ABS - Diagnostics for the ABS/ESP module, which is a separate computer from the engine ECU with its own fault memory (Evora; see the ABS/ESP Diagnostics topic)");
            AddBulletPoint("CAN Monitor - A passive view of the raw CAN traffic at the OBD-II port, with an ID filter and CSV export");

            AddSubheading("Output Files:");
            AddParagraph("All loggers write their output beneath a single folder: Documents\\LotusECMLogger. OBD-II logs are named LiveData_<timestamp>.csv, high-speed logs HighSpeed_<timestamp>.csv and ABS telemetry logs ABS_Telemetry_<timestamp>.csv. Snapshots default to the same folder. The Live Tuning tab saves a backup before every write in the ccp-backups subfolder, and tuning recordings in the recordings subfolder. The folder is created automatically the first time a log is written.");
            AddParagraph("Every log shares one CSV layout: a few '#' lines describing the session, then a header row of Timestamp, RelativeTime_ms, and one column per logged value. Timestamps are ISO 8601 to the microsecond and carry the UTC offset, so a log that spans a daylight-saving change stays unambiguous. Numbers always use a decimal point regardless of your Windows regional settings, and an empty cell means no value was available for that row. Columns holding raw ECU memory are written as hex (0x1F) rather than decimal.");

            AddParagraph("");
            AddParagraph("Some advanced, rarely-used operations live in the Tools menu rather than a tab:");
            AddBulletPoint("T6E Calibration Flasher - Flash a calibration file to the ECU");
            AddBulletPoint("Erase Model Info - Activate a newly flashed firmware version by clearing the stored model info");
            AddBulletPoint("Unpack CRP File and Create CRP File - Inspect a .CRP flash container, or build one from calibration and firmware files");
            AddBulletPoint("HC08 TPS Table Patch - Bring the HC08 throttle monitor's TPS max table in a firmware file up to your calibration's values before flashing");
        }

        private void ShowPerformanceHistoryHelp()
        {
            AddHeading("Performance History");

            AddParagraph("The Performance History tab reads the statistics the Evora engine ECU keeps about how the car has been used. They are stored permanently in the ECU and survive power cycles, so they describe the car's whole life since the ECU was fitted or last reset - not just the current drive. The data is read with Mode 22 requests (PIDs 0x0300 to 0x0361); nothing is written.");

            AddSubheading("How to Use:");
            AddParagraph("1. Switch the ignition on and stop any logging session.");
            AddParagraph("2. Click 'Read Performance History'. The status line shows which ECU variant was recognised and its calibration.");
            AddParagraph("3. Look through the three pages below.");

            AddSubheading("Overview:");
            AddBulletPoint("The ECU variant and calibration the read was decoded for.");
            AddBulletPoint("Total engine runtime, and the distance recorded where the firmware publishes it.");
            AddBulletPoint("Standing starts: how many, and the fastest and most recent 0-100 km/h and 0-160 km/h times. 'No valid run recorded' means the ECU holds none.");
            AddBulletPoint("The number of low-oil-pressure events.");

            AddSubheading("Usage:");
            AddParagraph("The ECU's time-at-condition histograms: throttle position, engine speed, road speed, coolant temperature and lateral acceleration. Each row is one band, with its range, the time spent in it, its share of the category's total, and the ECU's raw count of 100 ms samples.");

            AddSubheading("Events:");
            AddBulletPoint("The five highest engine speeds and the five highest road speeds recorded.");
            AddBulletPoint("The three retained low-oil-pressure events and the three retained high-lateral-G events, each with the speed, RPM, peak lateral acceleration and the engine-runtime timestamp stored with it.");

            AddSubheading("Firmware Variants:");
            AddParagraph("The layout of this data differs between firmware versions. The reader picks a profile from the calibration/program identifier for the firmware it knows: B132E0091 (Evora S1), C132E0271 (Evora 400), C132E0278 (GT430) and E132E0288 (late Evora GT). That decides, for example, whether one PID is the distance or a sixth lateral-G band.");
            AddBulletPoint("The band limits of the histograms are calibration constants the ECU does not transmit. The Usage page shows the ranges verified in each known firmware beside the ECU's band number.");
            AddBulletPoint("An unrecognised calibration still reads, but only the fields that mean the same in every known variant are shown.");

            AddSubheading("Requirements:");
            AddBulletPoint("An Evora engine ECU. Ignition ON, engine running or not.");
            AddBulletPoint("Logging stopped: the read needs the J2534 device to itself, so it is refused while a logging session is running.");
        }

        private void ShowLiveDataHelp()
        {
            AddHeading("OBD-II Logging");

            AddParagraph("The OBD-II Logger page displays real-time OBD-II parameters from your Lotus vehicle in an easy-to-read list format, and logs them to CSV. It works on any compatible ECU with no special calibration, which makes it the place to start for monitoring and logging vehicle data during driving or dyno testing. The OBD-II Log Setup page beside it edits the configurations the logger uses.");

            AddSubheading("How to Use:");
            AddParagraph("1. Select Configuration: On the OBD-II Logger page, choose an OBD configuration from the 'Config' dropdown. Different configurations contain different sets of parameters tailored for specific purposes (e.g., general logging, performance tuning, diagnostics).");
            AddParagraph("2. Start Logging: Click the 'Start' button to begin data collection. The application will connect to your vehicle's ECU and start reading parameters.");
            AddParagraph("3. Monitor Data: Watch real-time values update in the list view, with each channel's current, minimum and maximum. The refresh rate is displayed in the status bar at the bottom.");
            AddParagraph("4. Stop Logging: Click 'Stop' when finished. The data will be saved to a CSV file.");

            AddSubheading("OBD-II Log Setup:");
            AddParagraph("The OBD-II Log Setup page creates and edits configuration files: add and remove ECUs, set each ECU's CAN request and response IDs, and build its list of Mode 01, Mode 22 or Mode 21 (ABS record) requests with names, categories, units and PIDs. Configurations are saved as JSON and appear in the OBD-II Logger's 'Config' dropdown without restarting the application.");

            AddSubheading("Output Files:");
            AddParagraph("Log files are automatically saved to the Documents\\LotusECMLogger folder with timestamps in the filename (e.g., LiveData_20250210_143022.csv). These CSV files can be opened in Excel, Google Sheets, or specialized data analysis tools. A red 'Dropped rows' count above the file name means the disk could not keep up and the log is missing that many rows; use a faster or local drive (avoid network/synced folders).");

            AddSubheading("Supported Parameters:");
            AddBulletPoint("Standard OBD-II Mode 01: Engine RPM, vehicle speed, coolant temperature, intake air temperature, throttle position, fuel trim values, oxygen sensor data, and more.");
            AddBulletPoint("Lotus-Specific Mode 22: Variable cam timing angles, knock control retard, requested vs actual torque, boost pressure, lambda values, and other manufacturer-specific parameters.");
            AddBulletPoint("ABS Module (experimental): The lotus-ecm-abs configuration adds brake pressure, yaw rate, longitudinal acceleration and brake light switch voltage, about five times a second. Pressure is the raw sensor reading, so subtract the value with the pedal released. Blank cells mean the module is not answering. ABS and traction control have not been checked while the module is being polled, so try it stationary first.");

            AddSubheading("Tips:");
            AddBulletPoint("Choose configurations appropriate for your needs - larger parameter sets require more processing time.");
            AddBulletPoint("The refresh rate shown in the status bar indicates how many times per second the display updates.");
            AddBulletPoint("Data is logged at a higher rate than displayed for accurate time-series capture.");
        }

        private void ShowHighSpeedHelp()
        {
            AddHeading("High-Speed Logging");

            AddParagraph("The High-Speed Log page streams internal ECU channels directly over CAN at up to 100 Hz per channel - far faster than OBD-II Logging. Instead of polling the ECU with request/response messages, it configures the ECU as a programmable sampler that autonomously broadcasts the channels you select. This makes it possible to capture fast transients such as per-cylinder ignition advance and knock retard, throttle and pedal movement, AFR, MAF, load, and torque.");

            AddSubheading("Requirements (what is needed to enable it):");
            AddBulletPoint("J2534 device and OBD-II connection: The same hardware used elsewhere in the app. High-speed logging communicates over raw CAN at 500 kbit/s.");
            AddBulletPoint("A T6 engine ECU from 2011 on: the logger is the firmware's CCP calibration interface, which every such firmware contains. It does not need an unlocked ECU.");
            AddBulletPoint("The logger enabled in the calibration, on the OBD-II bus: the calibration value CAL_ccp_enable must be 1. Stock calibrations do not have it there - the 2011 Evora NA and S ship with 0 (off), and the Evora 400, GT430 and GT with 2 (a second CAN bus that is not at the OBD-II port) - so a stock car does not answer until a calibration with the value set to 1 has been flashed. Set it in your calibration editor; it cannot be changed over CCP, and the Live Tuning tab's Calibration page refuses to edit it.");
            AddBulletPoint("A symbol database for your firmware version: The app ships databases for the supported firmware versions (for example C132E0278 and B132E0091) and uses them to resolve each channel's address, size, scaling, and unit. Presets and the 'Add Channels...' browser are populated from this database.");

            AddSubheading("Test Connection:");
            AddParagraph("Click 'Test Connection' before logging to verify the ECU answers. It connects and asks the ECU to identify itself, then reports one of:");
            AddBulletPoint("Connected - channel logger present (green): The logger is available and you can log. The line also gives the ECU's ID, CCP version and build.");
            AddBulletPoint("No response (red): The ECU did not answer. Either the logger is not enabled on the OBD-II bus in this calibration (see Requirements), or the ignition is off or the connection is faulty.");
            AddBulletPoint("Diagnostic bus is alive, but the ECU did not answer identify / unexpected protocol (orange): Something answered, but not as a T6 logger does - not a supported ECU.");
            AddParagraph("The Vehicle Information tab shows the same result as an 'HS LOGGER' indicator after you load vehicle data.");

            AddSubheading("How to Use:");
            AddParagraph("1. Click High-Speed Log in the sidebar's Logging group.");
            AddParagraph("2. (Recommended) Click 'Test Connection' to confirm the ECU supports high-speed logging.");
            AddParagraph("3. Select a preset for your firmware version from the dropdown, or click 'Add Channels...' to search the symbol database and pick channels yourself.");
            AddParagraph("4. In the channel grid, tick the channels to log and set each one's sample rate (Hz).");
            AddParagraph("5. Choose the CSV output file. A timestamped default in Documents\\LotusECMLogger is provided; use 'Browse' to change it.");
            AddParagraph("6. Click 'Start'. The app configures the ECU and begins streaming and logging.");
            AddParagraph("7. Click 'Stop' when finished.");

            AddSubheading("Channels and Presets:");
            AddBulletPoint("Channels are internal ECU memory locations ('Data Labels'). Presets are saved, named channel sets for a specific firmware version (for example: per-cylinder ignition advance and knock retard, TPS, accelerator pedal, AFR, MAF, load, IAT, MAP, and torque).");
            AddBulletPoint("Scaling and units are derived automatically from the firmware's symbol database. Because these come from reverse-engineered type information, sanity-check a channel against a known reading before relying on it.");
            AddBulletPoint("Supported per-channel rates are 1, 2, 5, 10, 20, 50, and 100 Hz.");
            AddBulletPoint("The ECU has a finite capacity (a limited number of channels, groups, and bytes per frame). If your selection exceeds it, 'Start' reports the problem so you can reduce channels or rates.");

            AddSubheading("Configuration Is Not Saved on the ECU:");
            AddParagraph("The channel program lives in the ECU's RAM and is wiped on every power cycle or reboot. The app automatically re-sends the full configuration each time you click 'Start', so nothing persists between sessions. This is normal and means you can safely power-cycle the car between runs.");

            AddSubheading("Status Panel:");
            AddBulletPoint("Frames: Total number of stream frames received in the current session.");
            AddBulletPoint("Last Update: Time of the most recently received frame.");
            AddBulletPoint("Dropped: Frames dropped because logging to disk fell behind. This should stay 0. If it turns red, the writer could not keep up - use a faster or local drive (avoid network/synced folders), or reduce the number of channels.");

            AddSubheading("Output Files:");
            AddParagraph("Data is saved to CSV with columns: Timestamp (ISO 8601 wall-clock, microsecond resolution), RelativeTime_ms (derived from the adapter's hardware timestamp for accurate inter-frame timing), Label, then one column per logged channel. A frame carries only its own group's channels, so the other columns repeat their most recent value. Files are written to Documents\\LotusECMLogger by default (e.g., HighSpeed_20250210_143022.csv).");
            AddParagraph("The '#' lines at the top describe each channel exactly - for example '# channel: coolant_temp @0x40001836 size=1 signed=0 scale=0.625 offset=-40 rate=20Hz unit=°C' - so the logged values can be turned back into the ECU's raw values. That is what lets the Live Tuning tab's Calibration page replay a high-speed log on its tables (see Live Tuning (CCP) > Recording & Replay).");

            AddSubheading("How It Differs from OBD-II Logging:");
            AddParagraph("OBD-II Logging uses OBD-II request/response (Mode 01/22) and works on any compatible ECU, stock calibration included, but is limited by polling. High-Speed Logging streams internal channels at a fixed, hardware-timestamped rate and is far faster, but requires a T6 ECU whose calibration enables the logger on the OBD-II bus.");

            AddSubheading("Notes and Caution:");
            AddBulletPoint("While logging, the PC is an active node on the vehicle CAN bus and sends configuration commands to the ECU. Use 'Test Connection' first to confirm a healthy link.");
            AddBulletPoint("The High-Speed Log runs on the CCP session, which it shares with the Live Tuning tab and a tuning recording, so they can run at the same time if the ECU has DAQ lists for all of them. Snapshots and Erase Model Info use the same session too.");
        }

        private void ShowEcuCodingHelp()
        {
            AddHeading("ECU Coding");

            AddParagraph("The ECU Coding tab allows you to read and modify ECU configuration settings for Lotus T6 ECUs. These settings control various vehicle features and behaviors that are not accessible through standard OBD-II parameters.");

            AddSubheading("How to Use:");
            AddParagraph("1. Read Codes: Click 'Read Codes' to retrieve the current coding configuration from your ECU. The application will display all available options with their current values.");
            AddParagraph("2. Modify Settings: Adjust the dropdown menus and numeric values to change configuration options. Common options include traction control settings, launch control parameters, and various vehicle features.");
            AddParagraph("3. Save Changes: After making modifications, click 'Save Changes' to write the new configuration to the ECU.");
            AddParagraph("4. Reset: Click 'Reset' to discard your changes and revert to the original values read from the ECU.");

            AddSubheading("Safety Features:");
            AddBulletPoint("Automatic Backup: Before writing any changes, the application creates a timestamped backup file containing both original and modified configurations.");
            AddBulletPoint("Confirmation Dialog: You must confirm before writing changes to the ECU.");
            AddBulletPoint("Adapter interlock: reading and writing coding are unavailable while OBD-II logging or another whole-adapter tool is running. A write is also refused while something else is talking to the ECM, such as a connected CCP session; the message says what to stop.");
            AddBulletPoint("Bitfield Display: The current coding bitfield value is displayed for reference and verification.");

            AddSubheading("Important Warnings:");
            AddParagraph("WARNING: Incorrect coding can cause vehicle malfunction or affect drivability. Only modify settings if you understand their purpose and impact. Always keep backup files in case you need to restore original settings.");
            AddParagraph("The coding changes are stored in the ECU's non-volatile memory and persist across power cycles.");
        }

        private void ShowVehicleInfoHelp()
        {
            AddHeading("Extended Vehicle Information");

            AddParagraph("The Vehicle Information tab retrieves static vehicle data such as VIN, ECU name, calibration ID, and calibration verification numbers. This information is queried using OBD-II Mode 09 and provides essential identification data about your vehicle's ECU and configuration, and Mode 22 adds the per-cylinder octane scalers. After a load, the tab also probes the ECU over CCP and shows an 'HS LOGGER' indicator: AVAILABLE when the ECU answers, which is what the High-Speed Log, Snapshots and the Live Tuning tab need; UNAVAILABLE when it does not (see the High-Speed Logging topic for what enables it); UNKNOWN when it could not be checked.");

            AddSubheading("How to Use:");
            AddParagraph("1. Load Data: Click 'Load Vehicle Data' to query all available information from your ECU.");
            AddParagraph("2. View Results: Information is displayed in a list format with parameter names, values, and units.");

            AddSubheading("Available Information:");
            AddBulletPoint("Vehicle Identification Number (VIN): The unique 17-character identifier for your vehicle.");
            AddBulletPoint("ECU Name: The internal name/designation of your engine control unit.");
            AddBulletPoint("Calibration ID: Identifies the software calibration loaded in the ECU.");
            AddBulletPoint("Calibration Verification Numbers (CVN): A checksum value used to verify calibration integrity, shown in hex.");
            AddBulletPoint("Octane scalers (per cylinder): How much knock-based correction the ECU has learned for each cylinder.");
            AddBulletPoint("In-Use Performance Tracking: Emissions-related tracking data (if available).");

            AddSubheading("Use Cases:");
            AddBulletPoint("Verify your VIN matches vehicle documentation.");
            AddBulletPoint("Identify which ECU calibration is currently installed.");
            AddBulletPoint("Compare calibration IDs before and after reflashing.");
            AddBulletPoint("Document your ECU configuration for records or troubleshooting.");

            AddSubheading("Set VIN:");
            AddParagraph("The 'Set VIN' button on this tab opens a dialog for programming a new VIN into the ECU. See the 'Set VIN' help topic for details.");

            AddSubheading("Dyno Mode:");
            AddParagraph("The 'Dyno Mode' button enables the ECU's diagnostic override for dyno runs. See the 'Dyno Mode' help topic for details.");

            AddSubheading("Adaptations Reset:");
            AddParagraph("The 'Adaptations Reset' button performs an OBD-II Mode 0x11 learned data reset. See the 'Learned Data Reset' help topic for details.");
        }

        private void ShowDynoModeHelp()
        {
            AddHeading("Dyno Mode");

            AddParagraph("The 'Dyno Mode' button on the Vehicle Information tab enables the ECU's diagnostic override, commonly known as dyno mode. While active, the ECU inhibits fault reactions triggered by external systems such as ABS - useful on a chassis dyno, where the driven and undriven wheels turning at different speeds would otherwise raise faults and trigger torque intervention.");

            AddSubheading("How to Use:");
            AddParagraph("1. Stop OBD-II logging if it is running (the button is unavailable while it is), and disconnect the Live Tuning tab: the reset needs the ECM to itself.");
            AddParagraph("2. Click 'Dyno Mode' on the Vehicle Information tab.");
            AddParagraph("3. Confirm the warning dialog. The application sends the enable request and reports success or failure.");

            AddSubheading("How It Works:");
            AddParagraph("The application sends an OBD-II Mode 0x2F (output control) request for PID 0x0170. The request is sent several times and success is confirmed by the ECU's positive response.");

            AddSubheading("Important Notes:");
            AddBulletPoint("Dyno mode is not persistent: it is cleared when the vehicle is powered off. There is no explicit disable command - cycle the ignition to return to normal operation.");
            AddBulletPoint("Only enable dyno mode on a dyno or for controlled testing. Suppressing faults from systems such as ABS on the road removes safety interventions.");
            AddBulletPoint("The button is unavailable while OBD-II logging or another whole-adapter tool is running, and the reset is refused while something else is talking to the ECM.");
        }

        private void ShowSetVinHelp()
        {
            AddHeading("Set VIN");

            AddParagraph("The Set VIN dialog programs a new Vehicle Identification Number into the ECU using OBD-II Mode 0x3B. Open it from the 'Set VIN' button on the Vehicle Information tab.");

            AddSubheading("What Can Be Changed:");
            AddParagraph("The Lotus firmware only allows positions 4–17 of the VIN to be rewritten. The first 3 characters (the WMI, World Manufacturer Identifier) are fixed at 'SCC' for Lotus and cannot be changed by this protocol. The dialog shows the WMI as a read-only field for reference and accepts the remaining 14 characters as editable input.");

            AddSubheading("VIN Format Requirements:");
            AddBulletPoint("Exactly 14 characters in the editable portion (17 total including the fixed WMI)");
            AddBulletPoint("Letters A–Z, excluding I, O, and Q (to avoid confusion with 1 and 0)");
            AddBulletPoint("Digits 0–9");
            AddBulletPoint("No spaces or punctuation");
            AddParagraph("Validation runs as you type. The Program button is disabled until the entry passes all checks; the status line below the input pinpoints the first offending character when the entry is invalid.");

            AddSubheading("How to Use:");
            AddParagraph("1. Click 'Load Vehicle Data' on the Vehicle Information tab if you want the current VIN pre-populated.");
            AddParagraph("2. Click 'Set VIN' to open the programming dialog.");
            AddParagraph("3. Edit the 14-character remainder field. The WMI ('SCC') is shown read-only.");
            AddParagraph("4. Click 'Program' and confirm the warning dialog.");
            AddParagraph("5. Wait for the success message. The Vehicle Information tab will automatically reload to show the new VIN.");

            AddSubheading("Engine Must Be Off:");
            AddParagraph("The Lotus firmware silently discards Mode 0x3B writes while the engine is running — the ECU still acknowledges every chunk with a positive response, but no bytes reach EEPROM. Stop the engine (ignition on, engine off) before programming.");
            AddParagraph("After programming completes, the application reads the VIN back via Mode 09 PID 02 and compares it to the request. If positions 4–17 do not match, the operation is reported as failed with the actual VIN read back from the ECU.");

            AddSubheading("Protocol Details:");
            AddParagraph("Mode 0x3B writes the VIN in four chunks, each carrying part of the 14 writable bytes:");
            AddBulletPoint("Sub-function 0x01: positions 4–7");
            AddBulletPoint("Sub-function 0x02: positions 8–11");
            AddBulletPoint("Sub-function 0x03: positions 12–15");
            AddBulletPoint("Sub-function 0x04: positions 16–17");
            AddParagraph("The firmware stages each chunk in RAM and commits the new VIN to EEPROM only after all four chunks have been received. The change persists across power cycles.");

            AddSubheading("Important Warnings:");
            AddBulletPoint("Lotus firmware checks for acceptable VINs — values it does not recognize as valid for the vehicle generation may affect features that depend on VIN-derived configuration (gear ratios, model detection, etc.).");
            AddBulletPoint("The change is written to ECU EEPROM and persists across power cycles. It is reversible only by programming the original VIN back.");
            AddBulletPoint("VIN programming is unavailable while OBD-II logging is running, and is refused while something else is talking to the ECM (a connected CCP session, for example).");
            AddBulletPoint("The WMI ('SCC') is enforced by the firmware. Any attempt to send a different WMI is ignored — the existing manufacturer code is preserved by the protocol.");
        }

        private void ShowDtcHelp()
        {
            AddHeading("Diagnostic Trouble Codes");

            AddParagraph("The Diagnostic Trouble Codes (DTC) tab reads and clears diagnostic trouble codes from the engine ECU and, when the car has one that answers the standard services, the transmission control unit (TCU). This helps you diagnose issues and monitor faults stored in the engine management and transmission systems.");

            AddParagraph("The tab has two sub-tabs. 'Standard OBD-II' - described below - uses the standard, universal OBD-II diagnostic services and is where clearing codes and reading freeze frames live. 'Mode 0x13 (All Codes)' uses a Lotus-only service that returns every code the engine ECU holds - including TPMS faults on Series 1 Evoras - in a single request; it has its own help topic and does not read the TCU.");

            AddSubheading("How to Use:");
            AddParagraph("1. Read Codes: Click 'Read Codes' to retrieve stored (Mode 03), pending (Mode 07), and permanent (Mode 0A) trouble codes from the engine ECU and the TCU. The engine is addressed at 0x7E0/0x7E8 and the TCU at 0x7E1/0x7E9, the standard second OBD-II ECU slot. If no module answers at 0x7E1, the engine codes are still shown and the status line says 'TCU: not available'.");
            AddParagraph("2. View Details: Each code is displayed with its module (ECM or TCU), a plain-English description, its category, and its type (stored, pending, or permanent). Hover over a row to see the full description when it is wider than the column.");
            AddParagraph("3. Read Freeze Frame: Click 'Read Freeze Frame' to retrieve the engine snapshot (Mode 02) the ECU captured at the moment a trouble code set - the triggering code plus engine parameters such as RPM, coolant temperature, and fuel trims. Parameters the application cannot decode are shown as raw bytes. The freeze frame is engine-only.");
            AddParagraph("4. Clear Engine Codes: After addressing the underlying issues, click 'Clear Engine Codes' to erase stored fault codes from the engine ECU memory. Transmission codes are not affected.");
            AddParagraph("5. Clear TCU Codes: Click 'Clear TCU Codes' to send the same Mode 04 clear to the TCU only. On some transmission modules this also resets learned shift data, so the transmission may relearn its behaviour; engine codes and the engine freeze frame are not affected.");

            AddSubheading("Understanding DTCs:");
            AddParagraph("Diagnostic trouble codes are alphanumeric codes that identify specific faults detected by the ECU. They follow a standard format:");
            AddBulletPoint("P-codes: Powertrain (engine and transmission)");
            AddBulletPoint("C-codes: Chassis (ABS, steering)");
            AddBulletPoint("B-codes: Body (airbags, climate control)");
            AddBulletPoint("U-codes: Network communication");

            AddSubheading("About the Descriptions:");
            AddParagraph("Descriptions come from a table of about 3,000 codes shipped with the application (config\\obd_ii_code_descriptions.json), compiled from the LotusECU-T4e project's OBD code documentation. A code with no entry in that table shows a dash.");
            AddParagraph("Some codes carry more than one description separated by ' | '. These are alternate readings taken from different manufacturers' code tables, and the source does not record which one a Lotus ECU means - treat them as candidates rather than facts, and confirm against Lotus service documentation before acting on an expensive one.");

            AddSubheading("Important Notes:");
            AddParagraph("Clearing codes does not fix the underlying problem - it only erases the stored fault memory. If the problem persists, codes will return after driving the vehicle.");
            AddParagraph("Clearing engine codes (OBD-II Mode 04) also erases the engine freeze frame and resets engine readiness monitors to 'not ready'. Clearing transmission codes sends Mode 04 to the TCU instead and leaves the engine data alone. Record any freeze frame information you need before clearing.");
            AddParagraph("Pending codes are faults the ECU has detected but not yet confirmed. They mature into stored codes if the fault recurs, or clear on their own after fault-free drive cycles - a pending code that keeps disappearing points to an intermittent problem.");
            AddParagraph("Permanent codes cannot be cleared with either clear button. The module erases them on its own once the fault stays absent for the required drive cycles.");
            AddParagraph("Some codes may require multiple drive cycles to reset monitoring readiness flags.");
        }

        private void ShowMode13Help()
        {
            AddHeading("Mode 0x13 - All Codes");

            AddParagraph("The 'Mode 0x13 (All Codes)' sub-tab reads fault codes through service 0x13, a Lotus / EFI Technology extension that is not part of the OBD-II standard. Where the standard services each return one category of code, Mode 0x13 returns three at once in a single request: the ECU's current faults, its confirmed faults, and - on cars where the engine ECU manages the tyre pressure system - the TPMS module's faults, which the standard services do not expose at all.");

            AddSubheading("Why You Would Use It:");
            AddBulletPoint("It is the fastest complete picture of what the ECU knows: one request instead of three, and it needs no drive cycle for a fault to appear.");
            AddBulletPoint("It shows current faults - conditions failing right now - which may not yet have matured into stored or even pending codes on the Standard OBD-II sub-tab.");
            AddBulletPoint("On a Series 1 Evora it is the only way in this application to see TPMS fault codes. Series 2 cars do not report TPMS through the engine ECU at all - see below.");
            AddBulletPoint("It is a useful cross-check: a code here that is absent from the standard read tells you the fault is live but not yet confirmed.");

            AddSubheading("How to Use:");
            AddParagraph("1. Read All Codes: Click 'Read All Codes' to send one Mode 0x13 request and list everything that comes back. Each code is shown with the same plain-English description used by the Standard OBD-II sub-tab, its category, and its raw hexadecimal value.");
            AddParagraph("2. Request: Leave this on 'Report all — 03 13 FF 00'. The ECU accepts a second, older form ('Bare service — 01 13') that returns exactly the same data; it is offered only for testing against firmware that behaves unexpectedly.");
            AddParagraph("3. Raw response: The bytes the ECU actually returned, starting with the 0x53 response code. Because this service is undocumented outside the firmware, keeping the raw bytes with any report makes a surprising result verifiable.");

            AddSubheading("Reading the Results:");
            AddParagraph("The response is a flat list of codes with no markers separating the three groups, so there is deliberately no 'Type' column here - the ECU does not say whether a given code came from the current set, the confirmed set, or the TPMS module. Use the Standard OBD-II sub-tab when you need to know whether a code is stored, pending, or permanent.");
            AddParagraph("A fault present in more than one group is transmitted more than once. Repeats are collapsed into a single row, and the status line reports how many were collapsed - that count is normal and is not a sign of a problem.");

            AddSubheading("TPMS Codes - Series 1 Evoras Only:");
            AddParagraph("Whether TPMS faults appear in this list depends on which car you have. On Series 1 (S1) Evoras the engine ECU manages the tyre pressure monitoring system: when it receives a Mode 0x13 request it interrogates the TPMS module over the vehicle CAN bus, waits briefly for the reply, and merges those codes into its own response. That is what puts TPMS faults in this list.");
            AddParagraph("Series 2 (S2) Evoras moved TPMS out of the engine ECU. The ECU neither manages the system nor holds its fault codes, so a Mode 0x13 read on an S2 car returns the ECU's own current and confirmed codes and nothing else. Reading TPMS faults on an S2 requires talking to the TPMS module directly over CAN, which this application does not do. An S2 car showing no TPMS codes here is behaving normally - it is not evidence that the tyre pressure system is healthy.");
            AddParagraph("Even on an S1 the merge is best-effort: the ECU waits only about 40 ms for the TPMS module, and if the reply does not arrive in that window the response comes back without TPMS entries and nothing marks them as missing.");

            AddSubheading("Limitations:");
            AddBulletPoint("Read-only. There is no Mode 0x13 clear - use 'Clear Engine Codes' on the Standard OBD-II sub-tab, which clears the engine ECU's stored and pending codes.");
            AddBulletPoint("The response is capped at 63 codes. A car with more faults than that will have the excess silently dropped.");
            AddBulletPoint("TPMS codes are included only on Series 1 Evoras, and only when the TPMS module answers the ECU in time - see the section above.");
            AddBulletPoint("This is not a standard service. Non-Lotus ECUs, and Lotus ECUs from other generations, will either reject the request or stay silent - both are reported as a read error, not as 'no codes'.");

            AddSubheading("Requirements:");
            AddBulletPoint("Ignition ON, engine running or not.");
            AddBulletPoint("OBD-II logging stopped: the button is unavailable while logging or another whole-adapter tool runs. The read works alongside a connected CCP session.");

            AddSubheading("Vehicle Coverage:");
            AddParagraph("The protocol was reverse-engineered from Evora firmware B132E0091 and is present across the T6e family, including calibrations E132E0288, C132E0278, and C132E0271. Attempting the read on an ECU without the service is harmless - it simply does not answer.");
        }

        private void ShowEmissionsHelp()
        {
            AddHeading("Emissions Check");

            AddParagraph("The Emissions tab is an OBD-II emissions pre-check. It reads the same data a smog check or I/M inspection station reads from the engine ECU, then judges it against the rules of the inspection program you choose, so you can find out whether the car is ready before you pay for an inspection.");

            AddSubheading("How to Use:");
            AddParagraph("1. With the ignition on (engine running or not), click 'Run Emissions Check'.");
            AddParagraph("2. Choose the inspection program: 'California Smog Check (CARB / BAR)' or 'Federal OBD-II I/M (EPA)'.");
            AddParagraph("3. Check the model year. It is decoded from the VIN automatically; correct it if it is wrong, because the rules depend on it.");
            AddParagraph("Changing the program or model year re-judges the last read immediately without talking to the car again.");

            AddSubheading("Readiness Monitors:");
            AddParagraph("Readiness monitors are the self-tests the ECU runs on its emissions systems. The top list shows every monitor defined for the engine type, with:");
            AddBulletPoint("Type - Continuous monitors (misfire, fuel system, comprehensive components) run all the time. Non-continuous monitors (catalyst, EVAP, oxygen sensors and so on) run once per drive cycle when their conditions are met.");
            AddBulletPoint("Supported - Whether this car has the monitor at all.");
            AddBulletPoint("Since Codes Cleared - Complete (green) or Incomplete (orange) since trouble codes were last cleared or the battery was disconnected. N/A (grey) means the car does not have the monitor. This is what the inspection judges.");
            AddBulletPoint("This Drive Cycle - Whether the monitor is enabled and has completed during the current drive. 'Disabled' means its run conditions have not been met on this drive.");
            AddParagraph("Clearing trouble codes or disconnecting the battery resets every monitor to incomplete. The monitors complete again over normal driving that meets each one's conditions, which can take several days of varied driving.");

            AddSubheading("The Verdict:");
            AddParagraph("The large line under the buttons shows the overall result, and the checks list beneath explains it:");
            AddBulletPoint("PASS - Every check passed.");
            AddBulletPoint("FAIL - At least one check failed.");
            AddBulletPoint("NOT READY - Federal I/M only: too many monitors are incomplete. The car is sent away to drive and return; it fails only if it is still not ready on the retest.");
            AddBulletPoint("INCONCLUSIVE - A check could not be judged, for example because the model year is unknown, a read failed, or the software check has no reference (see below).");

            AddSubheading("California Smog Check Rules:");
            AddBulletPoint("MIL commanded on - fails.");
            AddBulletPoint("Any confirmed (stored) trouble code - fails, even when the MIL is off. Pending codes do not count.");
            AddBulletPoint("Readiness - 1996-1999 gasoline cars may have any one incomplete monitor; 2000 and newer gasoline cars may have only the EVAP monitor incomplete. 1998-2006 diesels may have none; 2007 and newer diesels only the particulate filter and NMHC catalyst.");
            AddBulletPoint("Permanent codes - 2010 and newer cars fail with a permanent code, unless the car has completed at least 15 warm-ups and 200 miles since its codes were last cleared.");
            AddBulletPoint("Modified software - 2000 and newer cars fail when the calibration ID and CVN do not match factory or CARB-approved software (see below).");
            AddParagraph("These follow 16 CCR 3340.42.2 and BAR's On-Board Diagnostic Test Reference. An October 2025 amendment removes the per-model-year readiness allowances from the regulation, but BAR still applies them while it phases the change in.");

            AddSubheading("Federal I/M Rules:");
            AddBulletPoint("MIL commanded on for trouble codes - fails.");
            AddBulletPoint("Readiness - 1996-2000 cars may have up to two incomplete monitors; 2001 and newer up to one. More than that is 'Not Ready'.");
            AddParagraph("These follow 40 CFR 85.2207 and 85.2222. There is no software check in the federal program.");

            AddSubheading("Calibration ID, CVN, and Modified Software:");
            AddParagraph("Since July 2021 California fails cars whose software does not match a factory or CARB Executive Order configuration, reported as 'Modified Software'. The station identifies the software by its calibration ID and calibration verification number (CVN), both shown in the details list. On the T6 the CVN is a checksum of the calibration, so any change to the calibration - including a tune - changes the CVN.");
            AddParagraph("BAR does not publish its list of approved configurations, so the application judges this against its own list in config\\stock_software.json, which maps a calibration ID to its stock CVNs, for example { \"C132E0278\": [\"0x0000ABCD\"] }. The file ships empty: until the car's calibration ID is listed, the software check reads 'Unknown' and the California verdict is Inconclusive. To fill it in, record the calibration ID and CVN from a car known to be running stock software, or ask a Lotus dealer for the stock values.");

            AddSubheading("Limitations:");
            AddBulletPoint("Engine ECU only. A station queries every emissions module, which on an automatic includes the transmission controller.");
            AddBulletPoint("A station also checks visually that the MIL lights with the key on and goes out with the engine running. This application cannot see the bulb.");
            AddBulletPoint("Stations apply per-vehicle exceptions for known problem models. None currently cover a Lotus.");
            AddBulletPoint("This is a pre-check, not an official result. Program rules change; the reasons for each check are shown so you can compare them against the current rules.");

            AddSubheading("Requirements:");
            AddBulletPoint("Ignition ON, engine running or not.");
            AddBulletPoint("OBD-II logging stopped: the button is unavailable while logging or another whole-adapter tool runs. The check works alongside a connected CCP session.");
        }

        private void ShowLearnedDataHelp()
        {
            AddHeading("Learned Data Reset");

            AddParagraph("The 'Adaptations Reset' button on the Vehicle Information tab performs an OBD-II Mode 0x11 reset to clear learned parameters from the ECU. This operation resets adaptive learning values, which may be necessary after certain repairs or modifications, though the ECU will need time to relearn optimal settings afterward.");

            AddSubheading("What is Learned Data?");
            AddParagraph("The ECU continuously adapts to your engine, fuel, and component wear by adjusting various parameters as you drive. On the Lotus T6 these adaptations are stored as 'learned values' in the ECU's EEPROM (protected by a checksum) so they persist across power cycles. They include:");
            AddBulletPoint("Octane scalers (per cylinder): Knock-based octane learning - one value per cylinder tracking how much knock-based fuel/timing correction has been accumulated. These are also shown on the Vehicle Information tab.");
            AddBulletPoint("Knock retard learning: Learned ignition timing retard derived from knock sensor activity.");
            AddBulletPoint("Throttle tip-in / alpha-N load trim: A learned correction to the throttle-angle-and-speed (alpha-N) airflow model across RPM and throttle position, used when estimating engine load from throttle position. A reset re-seeds this to the base calibration.");
            AddBulletPoint("Torque-to-throttle (TPS) scaling: A learned mapping from requested torque to throttle position across RPM and load. A reset re-seeds this to the base calibration.");
            AddBulletPoint("Fuel trim learning (per bank): Long-term fuel adaptation, including learned lean-time and fuel-trim zones for each cylinder bank.");
            AddBulletPoint("Idle learning: Adaptive idle control for warm and cold conditions, including separate adaptation for when the A/C is on.");

            AddSubheading("When to Use:");
            AddParagraph("You may want to reset learned data after:");
            AddBulletPoint("Replacing the battery or ECU");
            AddBulletPoint("Major engine repairs or modifications");
            AddBulletPoint("Installing new sensors or fuel system components");
            AddBulletPoint("Experiencing persistent drivability issues");

            AddSubheading("How to Use:");
            AddParagraph("1. On the Vehicle Information tab, click 'Adaptations Reset' to initiate the learned data reset procedure.");
            AddParagraph("2. Confirm the operation in the warning dialog.");
            AddParagraph("3. Wait for confirmation that the reset was successful.");

            AddSubheading("After Reset:");
            AddParagraph("Following a learned data reset, your vehicle may experience slightly rough idle or hesitation until the ECU relearns optimal parameters. This is normal and typically resolves after 10-20 minutes of driving under various conditions.");

            AddSubheading("Warning:");
            AddParagraph("This operation cannot be reversed. The ECU will need time to relearn and may affect drivability temporarily.");
        }

        private void ShowAbsOverviewHelp()
        {
            AddHeading("ABS/ESP Diagnostics");

            AddParagraph("The ABS tab talks to the Bosch ESP8 ABS/ESP module - the brake and stability controller. This is a completely separate computer from the engine ECU that the rest of the application works with: it has its own fault memory, its own configuration, its own internal state, and it controls the hydraulic pump and solenoid valves in the ABS modulator.");

            AddParagraph("Because it is a different module from a different supplier, it speaks a different diagnostic language (KWP2000) on different CAN addresses than the engine ECU. None of the engine tabs can see ABS data, and nothing on this tab affects the engine ECU.");

            AddSubheading("What You Can Do Here:");
            AddBulletPoint("Module Info & Faults - Read ABS fault codes, the module's part numbers and serial, and its configuration records. Start here when the ABS or ESP warning lamp is on.");
            AddBulletPoint("Live Internal State - Read the controller's internal working values: its road-grip estimate, brake torque-vectoring pressures, valve positions, and hydraulic pressures.");
            AddBulletPoint("Wheel Speed Telemetry - Watch all four wheel speeds, vehicle speed, the brake switch, and the ESP/ABS intervention flags live at 100 Hz, with optional CSV logging.");
            AddBulletPoint("Pump & Valve Routines - Drive the ABS pump and valves for brake bleeding and hydraulic testing.");

            AddSubheading("Read-Only vs. Active Operations:");
            AddParagraph("Three of the four sub-tabs are strictly read-only - they ask the module questions and display the answers. The fourth, Pump & Valve Routines, physically operates the hydraulic unit and moves brake fluid. It is clearly marked, requires confirmation, and checks that the car is stationary before it will run.");

            AddParagraph("No operation on this tab changes anything the module stores permanently. There is deliberately no way to recode the module's variant configuration, write to its memory, or clear its fault codes from this application. Fault codes must be cleared with a tester that supports it, and only after the underlying fault is fixed.");

            AddSubheading("Wheel Speeds Without Any Risk:");
            AddParagraph("The Wheel Speed Telemetry sub-tab is worth knowing about even if you never use the rest. The ABS module continuously broadcasts wheel speeds on the CAN bus whether anyone is listening or not, so reading them involves transmitting nothing at all. That makes it completely safe to run while driving, and it is the best way to capture per-wheel data for diagnosing a wheel speed sensor, checking for a dragging brake, or logging a track session.");

            AddSubheading("Connection Requirements:");
            AddBulletPoint("The same J2534 device and OBD-II connection used by every other tab.");
            AddBulletPoint("Ignition ON. With the ignition off the module is asleep and will not answer or broadcast anything.");
            AddBulletPoint("OBD-II logging stopped: the ABS buttons are unavailable while logging or another whole-adapter tool runs. They work alongside a connected CCP session.");

            AddSubheading("Vehicle Coverage:");
            AddParagraph("This support was developed against the Bosch ESP8.1 module fitted to the Lotus Evora (Bosch part number 0265951336, Lotus part number B132J0142). Other Lotus models use different ABS modules. The reads are harmless to attempt on any car - an unsupported module simply does not answer - but the decoded values and the actuation routines are specific to this module and should not be trusted elsewhere.");

            AddSubheading("Where Results Are Saved:");
            AddParagraph("Results are shown in the grid and also written to Documents\\LotusECMLogger\\abs-diagnostics.txt, overwritten on each run. The grid cannot be copy-pasted, so use that file when you want to save or share results. Telemetry logs and bus sniffs are written to their own files, described in their respective topics.");
        }

        private void ShowAbsModuleHelp()
        {
            AddHeading("ABS Module Info & Faults");

            AddParagraph("The first ABS sub-tab covers identification and fault reading, plus two tools for diagnosing the CAN connection to the module itself. All four operations are read-only.");

            AddSubheading("Read DTCs - ABS Fault Codes:");
            AddParagraph("Reads the fault codes stored in the ABS module's own fault memory. This is the single most useful button on the tab and the first thing to try when a warning lamp appears.");
            AddParagraph("Why you would use it: the ABS and ESP warning lamps tell you something is wrong but not what. The engine ECU's Diagnostic Trouble Codes tab cannot see ABS faults - they live in a different module. This reads them directly. Typical causes are a failed wheel speed sensor, a damaged sensor harness, a low brake fluid level, or a steering angle or yaw sensor fault.");
            AddParagraph("Each stored code is listed with its status byte expanded into readable flags - whether the fault is currently failing, whether it is confirmed or merely pending, whether it has failed since the memory was last cleared, and whether it is the one commanding the warning lamp. That last flag matters when several codes are stored: it tells you which one is actually lighting the dash.");
            AddParagraph("Codes are shown as raw hexadecimal values, for example 'DTC 0xC150'. No P/C/B/U letter is shown because the letter convention this particular firmware uses has not been confirmed, and printing a plausible-looking but wrong code would be worse than printing none. Look up the raw value in Lotus or Bosch service documentation for this module.");
            AddParagraph("This read needs no session setup and no security unlock - the module answers immediately - so it is quick and safe to run at any time with the car stationary and the ignition on.");

            AddSubheading("Read Info - Identification and Configuration:");
            AddParagraph("Reads the module's identity and its configuration records: serial number, the Lotus part number, the Bosch part number, and the configuration/coding bytes that tell the module which car it is fitted to.");
            AddParagraph("Why you would use it: to confirm which ABS module is actually installed before ordering a replacement, to check that a secondhand or replacement module matches your car, or to record your configuration before any work that might disturb it. It is also the fastest way to prove the diagnostic connection to the ABS is working end to end.");
            AddParagraph("The scan sweeps the module's identification and configuration record numbers and reports every one that returns data, so nothing is missed even where the published record numbering turned out not to match this firmware. Records are labelled where they have been identified and shown by record number where they have not.");
            AddParagraph("Single-byte configuration records are additionally decoded into their individual settings - axle and brake configuration, engine type, tyre size, market region, and ESP calibration selection. Treat that decode as a starting point rather than fact: the bit assignments are inferred from Bosch conventions and known differences between Evora variants, not confirmed from the firmware. The raw byte is always displayed alongside so you can interpret it yourself.");

            AddSubheading("Test Connection - Diagnostic Reachability:");
            AddParagraph("Sends harmless requests to the ABS and to other known addresses, and reports which modules answer. Nothing it sends changes any module's state.");
            AddParagraph("Why you would use it: when a read times out and you need to know whether the problem is the ABS module, the CAN bus, or the adapter. The report distinguishes the cases for you:");
            AddBulletPoint("If the bus shows no traffic at all, the adapter or the OBD connection is at fault, or the ignition is off.");
            AddBulletPoint("If the bus is alive and the engine ECU answers but the ABS does not, the bus and adapter are fine and the problem is specific to the ABS module or its diagnostic addressing.");
            AddBulletPoint("If the ABS telemetry line shows the module broadcasting, the ABS is powered and running even when it refuses diagnostic requests - which points at the addressing rather than at a dead module.");
            AddParagraph("The test finishes with a sweep across the standard diagnostic address range, reporting any module that answers. That is how the addresses this application uses for the ABS were originally narrowed down.");

            AddSubheading("Sniff Bus - Passive Address Discovery:");
            AddParagraph("Listens to the CAN bus for 40 seconds and transmits absolutely nothing. It first spends five seconds learning which addresses are broadcasting normally, then logs every frame that appears on any address that was not part of that background traffic.");
            AddParagraph("Why you would use it: to discover how another diagnostic tool talks to a module. Run it, and while it is capturing, use a commercial scan tool to read the ABS. The tool's conversation with the module stands out because those addresses are only active while it is talking. This is how the Evora's ABS diagnostic addresses were found after the published standard addresses turned out to be wrong.");
            AddParagraph("This is a developer and advanced-diagnostics tool. If you are only reading faults on a supported car you will never need it. Results are written to Documents\\LotusECMLogger\\abs-sniff.txt with a timestamped frame-by-frame log.");
        }

        private void ShowAbsLiveStateHelp()
        {
            AddHeading("ABS Live Internal State");

            AddParagraph("This sub-tab reads the ABS controller's internal working variables directly out of its memory - the values the stability control algorithms are computing right now. It is a read-only operation, but it reaches much deeper into the module than fault codes do.");

            AddParagraph("Click 'Read Live State' to take a snapshot. The application opens a diagnostic session, performs the module's security unlock, then reads each documented memory location and decodes it.");

            AddSubheading("What Gets Read:");
            AddBulletPoint("Road-surface grip estimate (mu) - The controller's live estimate of available tyre grip, from roughly 0.2 on ice to around 1.0 on dry tarmac. This single number drives much of the ABS and ESP behaviour, so seeing it is the clearest window into why the system is intervening as it does.");
            AddBulletPoint("EDC accumulators (left and right) - Brake torque-vectoring pressures. Electronic differential control brakes an individual inside wheel to help the car rotate. These values show how much brake pressure is being applied to each side for that purpose.");
            AddBulletPoint("Front and rear valve positions - The current state of the hydraulic solenoid valves, decoded into readable states: release (open), apply, apply-init, or hold (closed).");
            AddBulletPoint("Brake pressures, four channels - Hydraulic pressure in each brake circuit. Values below roughly 99 counts indicate an unpressurized circuit, which is flagged in the display.");
            AddBulletPoint("Variant coding byte - The module's vehicle configuration, decoded into its individual settings.");

            AddSubheading("Why You Would Use It:");
            AddBulletPoint("Diagnosing an ABS or ESP system that intervenes when it should not, or fails to intervene when it should. The grip estimate and intervention pressures show what the controller believes is happening.");
            AddBulletPoint("Confirming that the hydraulic unit responds during a bleed or a pressure test. The valve positions and pressures react in real time, which is the difference between assuming a routine worked and seeing that it did.");
            AddBulletPoint("Investigating brake torque vectoring behaviour, particularly on cars where it interacts with a driver-selectable drive mode.");
            AddBulletPoint("Reading the variant coding to confirm the module is configured for the right model variant.");

            AddSubheading("Reading the Results:");
            AddParagraph("Each row shows the decoded value, the memory address it came from, and the raw bytes returned. The raw bytes are always displayed so you can verify the interpretation yourself rather than trusting the decode blindly.");
            AddParagraph("Rows the module refuses to answer are reported individually as 'unavailable' with the reason, rather than failing the whole read. A partial result is still useful, and seeing exactly which locations were refused is itself diagnostic information.");
            AddParagraph("The summary row at the bottom reports how many locations were read successfully and which memory addressing format the module accepted.");

            AddSubheading("About the Security Unlock:");
            AddParagraph("Reading module memory requires a security unlock, which the application performs automatically using the module's published challenge-response algorithm. The unlock grants read access only. No operation in this application uses it to write anything, and the result of the unlock attempt is reported in the first rows of the results so you can see whether it succeeded.");

            AddSubheading("Accuracy Caveats:");
            AddParagraph("These memory locations and their interpretations come from firmware reverse engineering and have not all been confirmed against a running module. Two specific items are known to be uncertain:");
            AddBulletPoint("The mapping of the four pressure channels and two valve positions to specific wheels is inferred, not confirmed. To establish it yourself, run a single-wheel routine from the Pump & Valve sub-tab and watch which channel responds.");
            AddBulletPoint("The memory addressing format the module expects was documented ambiguously. The application tries the known candidates automatically and reports which one worked, so no configuration is needed either way.");
            AddParagraph("Treat the values as informative rather than authoritative, and sanity-check anything you intend to act on. This is a snapshot, not a continuous log - for continuous per-wheel data use the Wheel Speed Telemetry sub-tab instead.");
        }

        private void ShowAbsTelemetryHelp()
        {
            AddHeading("ABS Wheel Speed Telemetry");

            AddParagraph("The ABS module continuously broadcasts wheel speeds and status information on the CAN bus at 100 Hz, for the instrument cluster and engine ECU to use. This sub-tab decodes those broadcasts.");

            AddParagraph("The important consequence: reading this data requires transmitting nothing at all. The application only listens. There is no session to open, no security unlock, and no request that could confuse the module - so unlike almost every other diagnostic function in this application, this one is completely safe to run while driving.");

            AddSubheading("What Is Displayed:");
            AddBulletPoint("All four individual wheel speeds - left front, right front, left rear, right rear - each shown in km/h with the raw sensor count alongside.");
            AddBulletPoint("Vehicle speed as the ABS module calculates it, which is not simply one wheel's speed.");
            AddBulletPoint("Brake switch state - released, pressed, or faulty.");
            AddBulletPoint("ESP active - the stability control is currently intervening.");
            AddBulletPoint("ABS active - an anti-lock cycle is in progress.");
            AddBulletPoint("Torque reduction requested - the ABS is asking the engine to cut torque, used in the sportier drive modes.");
            AddBulletPoint("ESP warning lamp state.");
            AddBulletPoint("Frame counters and checksum verification for both wheel-speed messages, which confirm the data is arriving intact.");

            AddSubheading("Why You Would Use It:");
            AddBulletPoint("Diagnosing a wheel speed sensor fault. A failing sensor shows as a wheel reading zero, reading erratically, or dropping out at speed while the other three track together. This is far more direct than inferring it from a fault code.");
            AddBulletPoint("Finding a dragging brake or a binding wheel bearing. Coast in neutral and watch for one wheel consistently trailing the others.");
            AddBulletPoint("Verifying tyre or wheel changes. Different rolling circumferences show up as a consistent percentage offset between axles.");
            AddBulletPoint("Track and dyno logging. Per-wheel speed data records wheelspin, lockup, and exactly when ABS or ESP intervened - information the engine ECU's own logging cannot provide.");
            AddBulletPoint("Confirming the car is genuinely stationary before running an actuation routine.");

            AddSubheading("How to Use:");
            AddParagraph("1. Leave 'Log to CSV' ticked if you want a recording. A timestamped file is created in Documents\\LotusECMLogger automatically - existing logs are never overwritten.");
            AddParagraph("2. Click 'Start Monitor'. Values begin updating immediately if the ignition is on.");
            AddParagraph("3. Click 'Stop' when finished.");
            AddParagraph("The display updates about ten times a second, which is comfortable to read, while the CSV log captures the full broadcast rate for later analysis. The CSV contains one row per wheel-speed frame with all four wheel speeds, vehicle speed in both raw counts and km/h, the brake switch, and the intervention flags.");

            AddSubheading("About the Speed Values:");
            AddParagraph("The raw counts are exactly what the module transmits. Converting them to km/h requires a wheel-size multiplier that lives in the engine ECU, not the ABS, so the displayed km/h assumes the stock value. If your car has non-standard wheel or tyre sizes the absolute km/h figures will be proportionally off, but the raw counts and all wheel-to-wheel comparisons remain exact - and comparison is what most diagnosis actually depends on.");
            AddParagraph("A wheel showing '-' rather than a speed means the module is reporting that sensor's reading as unavailable, which is itself a strong indication of a sensor or wiring fault.");

            AddSubheading("Note:");
            AddParagraph("The monitor only listens, so the module reads, the precondition check and actuation stay available while it runs; Test Connection and Sniff Bus need the whole adapter, so they wait until you stop it. If the monitor stops on its own with an error, the device connection was lost - check the adapter and the OBD connection.");
        }

        private void ShowAbsActuationHelp()
        {
            AddHeading("ABS Pump & Valve Routines");

            AddParagraph("This sub-tab commands the ABS module to run its hydraulic pump motor and cycle its solenoid valves. Unlike every other ABS function, this one physically operates the braking system and moves brake fluid.");

            AddParagraph("WARNING: These routines actuate the brake hydraulics. Run them only with the vehicle stationary and safely secured, the ignition on and the engine off, and the brake pedal released. Never run them on a moving vehicle. The module refuses to run them when it detects unsafe conditions, but do not rely on that alone.");

            AddSubheading("Why These Routines Exist:");
            AddParagraph("The ABS modulator contains chambers and passages that ordinary pedal-pumping cannot reach, because the valves that isolate them are closed during normal braking. Air trapped in the ABS unit therefore survives a conventional bleed and produces a soft or inconsistent pedal that no amount of bleeding at the calipers will fix. These routines open those valves and run the pump to circulate fluid through the parts of the system that are otherwise sealed off.");
            AddParagraph("You need this after any work that lets air into the ABS unit: replacing the modulator itself, opening a brake line upstream of it, or running the reservoir dry. For a routine caliper or pad service, a conventional bleed is sufficient and this is unnecessary.");

            AddSubheading("Available Routines:");
            AddBulletPoint("Full bleed sequence (3 phases) - The complete procedure, and the right choice for actual brake bleeding. It runs circulation, then a pressure hold, then a quick valve cycle, in the documented order and durations.");
            AddBulletPoint("Bleed circulation (0x03) - Opens the valves and runs the pump to circulate fluid. This is the phase that actually moves air out of the modulator.");
            AddBulletPoint("Pressure hold test (0x02) - Closes the valves and runs the pump to build and hold pressure. Used as a leak test and to check pedal feel; pressure that will not hold indicates a leak or a valve that is not sealing.");
            AddBulletPoint("Quick valve cycle (0x01) - Rapidly cycles the valves. Dislodges remaining bubbles, and lets you hear each valve click, which confirms the solenoids are working.");
            AddBulletPoint("Per-wheel cycle (0x05) - Cycles one wheel circuit at a time. Use this to isolate a single sticking valve, and to establish which pressure channel corresponds to which wheel.");
            AddBulletPoint("Full system test (0x10) - Exercises all wheels in sequence as a comprehensive hydraulic check.");

            AddSubheading("Preconditions:");
            AddParagraph("The module refuses to actuate unless the vehicle is stationary, the ignition is on with the engine off, the brake pedal is released, and no ABS or ESP intervention is active. Click 'Check Preconditions' to verify the observable ones before you start - it reads the module's own broadcast data and reports each condition individually, so a refusal tells you exactly which one is not met.");
            AddParagraph("The ignition-on-engine-off condition cannot be observed from ABS data and must be confirmed by you. The check reports it as such rather than silently assuming it.");
            AddParagraph("The same check runs automatically before any routine starts. If a condition is not met the routine is refused with a clear explanation and nothing is sent to the module.");

            AddSubheading("Brake Bleeding Procedure:");
            AddParagraph("1. Attach a pressure bleeder at about 2 bar and open all four bleed nipples.");
            AddParagraph("2. Confirm the vehicle is stationary and secure, ignition on, engine off, brake pedal released.");
            AddParagraph("3. Select 'Full bleed sequence (3 phases)' and click 'Run'.");
            AddParagraph("4. Read the confirmation dialog and confirm each listed condition.");
            AddParagraph("5. Watch the live status while it runs. The valve positions and brake pressures update continuously, so you can confirm the hydraulic unit is genuinely responding rather than assuming it.");
            AddParagraph("6. Close the nipples when the sequence completes, and check the reservoir level.");
            AddParagraph("Keep the reservoir topped up throughout. The pump moves a significant volume of fluid and drawing the reservoir empty introduces air into the master cylinder - undoing the entire job and creating more work than you started with.");

            AddSubheading("Monitoring While a Routine Runs:");
            AddParagraph("The grid updates about twice a second with per-wheel routine status from the module, plus live valve positions and brake pressures. This tells you whether the routine is actually doing anything:");
            AddBulletPoint("During bleed circulation the valves should read release (open).");
            AddBulletPoint("During the pressure hold test the valves should read hold (closed) and the pressure readings should rise.");
            AddBulletPoint("Valve positions that never change, or pressures that never move, indicate the hydraulic unit is not responding - worth investigating before you conclude the bleed was successful.");

            AddSubheading("Stopping Safely:");
            AddParagraph("Click 'Stop' at any time to end a routine early. The application always sends the stop command and returns the module to its normal state before finishing, including when a routine is cancelled, fails partway, or errors. This matters: a routine left running can strand the hydraulic unit with its valves in an intermediate position until the next power cycle, which can leave the brakes feeling wrong.");
            AddParagraph("If a routine reports that it did not complete, read the reported reason. The most common cause is the module refusing on preconditions - typically the brake pedal being pressed, or the car not being fully stationary.");

            AddSubheading("Important Notes:");
            AddBulletPoint("Always road-test carefully after any ABS bleeding work, starting with a firm pedal check at a standstill before moving, then low-speed braking in a safe area.");
            AddBulletPoint("These routines have been implemented from firmware documentation. Verify the pedal is firm and the brakes behave normally before driving the car anywhere.");
            AddBulletPoint("If the pedal is soft after a bleed, repeat the sequence. Air in the ABS modulator often takes more than one cycle to clear completely.");
            AddBulletPoint("If you are unsure about any part of this procedure, have the brakes bled by a qualified technician. Brakes are not a system to experiment on.");
        }

        private void ShowCanMonitorHelp()
        {
            AddHeading("CAN Monitor");

            AddParagraph("The CAN Monitor tab shows the raw frames on the CAN bus at the OBD-II port, with both 11-bit (standard) and 29-bit (extended) IDs. It only listens: it sends no requests and no frames of its own, so it is safe to run with the engine running or while driving. Use it to see which modules are talking and how often, to find a broadcast before decoding it, or to check that the bus is alive when another feature gets no answer.");

            AddSubheading("How to Use:");
            AddParagraph("1. Switch the ignition on. Most modules stay silent with it off.");
            AddParagraph("2. Click 'Start'. The status line shows the capture rate in frames per second and how many frames and IDs have been seen.");
            AddParagraph("3. Narrow the view with the arbitration ID filter if you need to, and switch between the per-ID table and the frame log.");
            AddParagraph("4. Click 'Stop' when finished. The captured frames stay on screen until you click 'Clear', so you can still filter them and save them.");

            AddSubheading("One Row per ID:");
            AddParagraph("With 'One row per ID' ticked (the default), each arbitration ID has a single row that updates in place:");
            AddBulletPoint("ID and Type: the ID in hex, and Std (11-bit) or Ext (29-bit).");
            AddBulletPoint("DLC and Data: the length and bytes of the latest frame with that ID.");
            AddBulletPoint("Count: how many frames with that ID have arrived.");
            AddBulletPoint("Period (ms): the mean time between its frames. A broadcast at 100 Hz shows about 10.0.");
            AddBulletPoint("Last (s): when the latest frame arrived. A value that stops advancing means the module has gone quiet.");

            AddSubheading("Frame Log:");
            AddParagraph("Untick 'One row per ID' for a scrolling log of individual frames: time, ID, type, length and data. 'Auto-scroll' keeps the newest frame in view; untick it to read back through the log while capture continues. The log keeps the most recent 500,000 frames and drops the oldest when it is full. The per-ID counts are not affected by this limit.");
            AddParagraph("Times are seconds since 'Start', taken from the adapter's own clock, so the spacing between frames is accurate even when the PC is busy.");

            AddSubheading("Arbitration ID Filter:");
            AddParagraph("Type hex IDs and ranges separated by commas or spaces. Prefix one with ! to hide it. The filter applies to frames already captured as well as new ones, and to both views and the CSV export. Leave it empty to show everything.");
            AddBulletPoint("7E8 - only ID 0x7E8.");
            AddBulletPoint("7E0-7EF - the OBD-II request and reply IDs.");
            AddBulletPoint("!0A2 !0A4 - everything except those two IDs.");
            AddBulletPoint("700-7FF, !7DF - a range with one ID removed.");
            AddParagraph("The filter matches the ID number, whether it arrived as 11-bit or 29-bit. If the box turns pink, a term is not a valid hex ID or range; the status line names it, and the previous filter stays in effect until you correct it.");

            AddSubheading("Other Controls:");
            AddBulletPoint("Pause display: freezes the view so you can read it. Capture continues in the background, and the view catches up when you untick it.");
            AddBulletPoint("Clear: empties the log and the per-ID table. A running capture carries on.");
            AddBulletPoint("Save CSV...: writes the individual frames that pass the filter, even when the per-ID table is showing, with the columns time_ms, id, extended, dlc and data. You choose where the file goes.");

            AddSubheading("Notes:");
            AddBulletPoint("The monitor needs the whole adapter. It cannot start while another feature is using it, and the status line says what is in the way. While it runs, the other features' adapter buttons are greyed out.");
            AddBulletPoint("It sees only the bus wired to the OBD-II port. Traffic on a car's other CAN buses does not appear.");
            AddBulletPoint("Each Start begins its times at zero again. Click 'Clear' before a new capture if you will save it or compare periods, so two captures are not mixed.");
            AddBulletPoint("A 'dropped' count in the status line means frames arrived faster than the display could take them in; those frames are missing from the log and the CSV.");
            AddBulletPoint("If the monitor stops on its own, the status line turns red with the reason: the adapter or its connection was lost.");
        }

        private void ShowSnapshotsHelp()
        {
            AddHeading("Snapshots");

            AddParagraph("The Snapshots tab downloads a T6 ECU's flash to .bin files over CCP: the learned data, the calibration and the program. Use it to keep a copy of a car's calibration before tuning or flashing, or to read the learned trims.");

            AddSubheading("Requirements:");
            AddBulletPoint("A T6 engine ECU from 2011 on. No unlocked ECU is needed.");
            AddBulletPoint("CCP enabled on the OBD-II bus in the calibration: CAL_ccp_enable must be 1. Stock calibrations ship with 0 (off) or 2 (a CAN bus that is not at the OBD-II port), so a stock car does not answer and cannot be downloaded this way until a calibration with the value set to 1 has been flashed. See Live Tuning (CCP) > Requirements.");
            AddBulletPoint("Ignition on, and the OBD-II logger stopped. The download shares the CCP session with the Live Tuning and High-Speed Log tabs, so they can stay connected.");

            AddSubheading("How to Use:");
            AddParagraph("1. Click 'Download' under the region you want. The tab connects, identifies the ECU, and offers a file name with its build and the time.");
            AddParagraph("2. Choose where to save. The progress bar shows the bytes read; the same button reads 'Cancel' while it runs.");
            AddParagraph("3. When the read finishes, the ECU checksums the same region itself. The file is saved only if the two agree.");

            AddSubheading("Regions:");
            AddBulletPoint("Learned Data (48 KB, about 17 seconds): the persisted adaptive fuel, idle and knock trims.");
            AddBulletPoint("Calibration (64 KB, about 23 seconds): the calibration as flashed - fuel and ignition maps, limiters and so on. The Live Tuning tab's Calibration page opens these downloads directly.");
            AddBulletPoint("Program (768 KB, about 4½ minutes): the compiled firmware.");

            AddSubheading("Notes:");
            AddBulletPoint("Snapshots reads flash, which the ECU uses as it was last flashed. Live edits made over CCP change calibration RAM, not flash, so they do not appear in a Calibration download; save them from the Live Tuning tab's Calibration page instead.");
            AddBulletPoint("Cancelling leaves the CCP session needing to reconnect, which the next CCP operation does by itself.");
            AddBulletPoint("Older ECU generations (T4e, K4, T4) are not supported: they have no CCP.");
        }

        private void ShowFlasherHelp()
        {
            AddHeading("T6E Calibration Flasher");

            AddParagraph("The T6E Calibration Flasher provides a convenient interface for flashing ECU calibrations to Lotus T6 engine control units. Access this feature from the Tools menu: Tools > T6E Calibration Flasher.");

            AddParagraph("Note: Flashing a new firmware version does not update the ECU's stored model info. After migrating to a different firmware version, run Tools > Erase Model Info to let the new firmware claim the model identity. See the 'Erase Model Info' help topic.");

            AddSubheading("Supported File Formats:");
            AddBulletPoint(".CRP files: Encrypted calibration files ready for flashing");
            AddBulletPoint(".CPT files: Plain calibration files that are automatically converted to CRP format");

            AddSubheading("How It Works:");
            AddParagraph("The tool supports both .CRP and .CPT file formats. When you select a .CPT file, it automatically converts it to XTEA-encrypted .CRP format (CRP08) before flashing to ensure compatibility with the ECU's flash programming protocol.");

            AddSubheading("How to Use:");
            AddParagraph("1. Program: Specify the path to the flash programming tool (typically EFI_PROT.EXE).");
            AddParagraph("2. Input File: Browse and select your .CRP or .CPT calibration file.");
            AddParagraph("3. Working Directory: Set the working directory where the flash tool is located (typically C:\\Program Files (x86)\\T6_ECU_FIX).");
            AddParagraph("4. Launch: Click 'Launch Program' to start EFI_PROT. The flash tool opens in its own console window and carries out the actual programming from there.");

            AddSubheading("How EFI_PROT Works:");
            AddParagraph("LotusECMLogger does not flash the ECU itself. It prepares the calibration file (converting CPT to CRP if needed) and then launches EFI_PROT.EXE - the external T6 flash programming utility - with that file. All communication with the ECU happens inside EFI_PROT's own console window, which stays open after the application hands off to it.");
            AddBulletPoint("Select a J2534 device: When EFI_PROT starts, it prompts you to choose the J2534 pass-thru device to use for the flash. Make sure your device is connected before launching.");
            AddBulletPoint("The adapter is released to EFI_PROT: LotusECMLogger stops using it while the flash program runs, and the other tabs stay greyed out until its window closes. Launching is refused while OBD-II logging, a CCP session or another feature is using the adapter; stop it first.");
            AddBulletPoint("Power off the vehicle: The flashing procedure requires the vehicle to be powered off. Follow EFI_PROT's prompts for the correct ignition state during the process.");
            AddBulletPoint("Mind the timeout: EFI_PROT must establish communication with the ECU within a limited time window. If it does not, the ECU locks out flashing. An ignition cycle does NOT clear this lockout - you must remove power from the ECU or wait several minutes before it will accept flashing again. Have your device connected and be ready to proceed promptly once you launch.");

            AddSubheading("Important Safety Notes:");
            AddBulletPoint("Ensure you have a backup of your current calibration before flashing.");
            AddBulletPoint("Never disconnect power or the OBD connection during flashing - this can brick your ECU.");
            AddBulletPoint("If the flash times out and the ECU locks out, an ignition cycle will not help - remove power from the ECU or wait several minutes before retrying.");
            AddBulletPoint("Only flash calibrations intended for your specific ECU and vehicle configuration.");
            AddBulletPoint("Flashing calibrations may void warranties or violate emissions regulations.");

            AddSubheading("Automatic Conversion:");
            AddParagraph("If you select a .CPT file, the tool will automatically convert it to .CRP format using the T6 XTEA encryption key before initiating the flash process. You don't need to manually convert files.");
        }

        private void ShowEraseModelHelp()
        {
            AddHeading("Erase Model Info");

            AddParagraph("Erase Model Info clears the model identification stored in the ECU's variant coding so the currently installed firmware can re-initialize it. It is available from the Tools menu: Tools > Erase Model Info.");

            AddSubheading("Why You Need This (Firmware Migration):");
            AddParagraph("The model info is a copy of the calibration's program version string, held in the ECU's coding EEPROM. Flashing a new firmware or calibration does NOT update this stored value — the old model string is left in place, so the ECU reports a program-version mismatch and the newly flashed firmware is not fully activated.");
            AddParagraph("Erasing the model info blanks the field (fills it with 0xFF). On its next coding-initialization cycle, the firmware detects the blank field and automatically re-seeds it from the freshly flashed calibration's program version, committing the update to EEPROM. This is the step that 'activates' a new firmware version.");
            AddParagraph("In short: when migrating to a new firmware version, flash the calibration first, then run Erase Model Info so the new firmware claims the model identity. This is normally needed only once per firmware migration, not during everyday use.");

            AddSubheading("Requirements:");
            AddBulletPoint("Unlocked ECU: the firmware only acts on coding commands when the ECU is unlocked - when its calibration's unlock field is set - however the command is sent. Where the build's symbol database says where to look, the tool reads the unlock state first and refuses on a locked ECU.");
            AddBulletPoint("CCP: the command is sent over the CCP session, so the ignition must be on and the calibration must enable CCP on the OBD-II bus (CAL_ccp_enable = 1; stock calibrations do not - see the Live Tuning topic).");
            AddBulletPoint("Correct firmware version selected: The dialog needs to know which firmware is installed so it can target the right command register address. When the application recognises the connected ECU's build, it refuses a selection that does not match. For a build it does not recognise it cannot check, and a wrong selection writes to the wrong address.");
            AddBulletPoint("OBD-II logging stopped: Erase Model Info is unavailable while logging or another whole-adapter tool runs. The menu item stays greyed out until it stops.");

            AddSubheading("How to Use:");
            AddParagraph("1. Stop any active logging session.");
            AddParagraph("2. Open Tools > Erase Model Info.");
            AddParagraph("3. Select the firmware version currently installed on the ECU. The dialog displays the resolved coding_cmd address so you can verify the selection.");
            AddParagraph("4. Click 'Erase Model Info' and confirm the warning dialog.");
            AddParagraph("5. The tool connects, checks that the ECU is the firmware you selected and that it is unlocked, sends the erase command, and waits for the firmware to take it. It reports whether it did.");
            AddParagraph("6. Re-read the ECU coding, or reload Extended Vehicle Information, to verify the model info now reflects the new firmware.");

            AddSubheading("How It Works:");
            AddParagraph("The tool writes the erase-model command (0x04) over CCP to the firmware's coding command register at the address for the selected firmware version. Every 333 ms the ECU's coding handler runs whatever command is there and clears the register, but only while the ECU is unlocked. The handler fills the model field with 0xFF and flags an EEPROM write, which is committed on its next cycle; the firmware then re-seeds the field from the installed calibration version on the following coding-initialization pass.");
            AddParagraph("The tool reads the register back for up to two seconds. If it clears, the command ran. If not - a locked ECU, or the wrong firmware selected - the tool clears it again itself, so nothing runs later, and says so.");

            AddSubheading("Important Warnings:");
            AddBulletPoint("This operation cannot be undone. The previous model string is overwritten, and the firmware re-seeds it from the installed calibration.");
            AddBulletPoint("On an ECU whose build the application does not recognise, selecting the wrong firmware version targets the wrong memory address. Confirm the installed version before proceeding.");
            AddBulletPoint("The change is written to ECU EEPROM and persists across power cycles.");
        }

        private void ShowCrpToolsHelp()
        {
            AddHeading("CRP Files (Unpack / Create)");

            AddParagraph("A .CRP file is the encrypted container the flash programming tool sends to the ECU. It holds a calibration, a firmware (program) image, or both. Two tools in the Tools menu work with these files. Both read and write local files only - neither talks to the ECU.");

            AddSubheading("Unpack CRP File:");
            AddParagraph("Tools > Unpack CRP File… opens a .CRP, decrypts it, and shows what it contains.");
            AddParagraph("1. Click 'Open CRP…' and select the file. The dialog lists each chunk's details as text.");
            AddParagraph("2. Click 'Extract .bin…' to save the decrypted calibration and firmware as .bin files.");
            AddParagraph("Use it to see what a CRP will flash before you flash it, or to get the calibration out of a CRP you were given. The Live Tuning tab's Calibration page can also open a .CRP directly.");

            AddSubheading("Create CRP File:");
            AddParagraph("Tools > Create CRP File… builds a .CRP from a calibration file, a firmware file, or both.");
            AddParagraph("1. Choose the ECU type. It sets the encryption key and where each file is placed (T6 is the default; T4e, the T6 Caterham and Yaris variants, the Caterham CT1 and the TCU are also offered).");
            AddParagraph("2. Browse for the calibration (.CPT) file, the firmware (.BIN) file, or both. The ✕ beside each clears it.");
            AddParagraph("3. Click 'Create CRP…' and choose where to save. With both files, the calibration is written first and the firmware second.");

            AddSubheading("Keeping a Live Tune:");
            AddParagraph("Edits made on the Live Tuning tab's Calibration page live in the ECU's RAM and are lost at power-off. To keep them: 'Save As…' on the Calibration page, build a CRP from the saved calibration here, then flash it with Tools > T6E Calibration Flasher. A full calibration download from the Snapshots tab converts the same way.");

            AddSubheading("Notes:");
            AddBulletPoint("Trailing 0xFF padding is stripped from each input before it is packed.");
            AddBulletPoint("Creating a CRP does not check that the calibration and firmware belong together or suit your car. Only flash files intended for your ECU.");
            AddBulletPoint("If you changed the 'TPS max' table, run Tools > HC08 TPS Table Patch on the firmware file first, and pack the patched firmware with the calibration.");
        }

        private void ShowHc08TpsPatchHelp()
        {
            AddHeading("HC08 TPS Table Patch");

            AddParagraph("The HC08 TPS Table Patch updates a T6 firmware (PROG) file so that the throttle safety monitor allows the same maximum throttle as your calibration. It is available from the Tools menu: Tools > HC08 TPS Table Patch. It works on files only - it never connects to the ECU - and the patched file must then be flashed.");

            AddSubheading("Background - Two Copies of the Same Table:");
            AddParagraph("Besides the main PowerPC processor, the T6 ECU contains a small Freescale HC08 microcontroller that acts as an independent electronic-throttle safety monitor. Its firmware is not a separate file: it is embedded inside the main PROG image (the *_BIN.cpt file), and the main processor loads it into the HC08.");
            AddParagraph("Both processors hold a 16-point 'TPS max vs rpm' table. The main processor uses the calibration copy - the table romraider calls 'tps: scaling factor rpm'. The HC08 uses its own copy inside the PROG file. Tuning tools such as romraider only edit the calibration, so the HC08 copy keeps its old values.");

            AddSubheading("When and Why You Need This:");
            AddBulletPoint("You raised 'tps: scaling factor rpm' in your calibration. The main processor now allows more throttle than the HC08 monitor's table at those rpm, but the monitor still enforces its old, lower limit. Raising only the calibration therefore does not raise the limit the monitor applies, and the two processors disagree about what is allowed.");
            AddBulletPoint("You are flashing a GT430 (C132E0278) firmware, even unmodified. Lotus raised the calibration table at 1750-3000 rpm in the factory 0278 and 0288 software without updating the HC08 copy, so the tool reports an update even for stock files.");
            AddBulletPoint("Every time you change the TPS max table and are about to flash. Run it with the exact PROG and calibration files you are going to flash together.");
            AddParagraph("You do NOT need it if you have not touched the TPS max table, or have only lowered it. The tool never lowers the HC08 limit, so lower calibration values are reported but left alone. Running it again on an already patched file does nothing, so it is always safe to check.");
            AddParagraph("Why the checksum matters: the HC08 firmware is protected by a 16-bit checksum, and the main processor compares the value the HC08 reports against an expected value stored in PROG. Changing the HC08 table without updating that stored value would make the ECU flag the HC08 as faulty. This tool updates both together, which is why the table should not simply be edited by hand in a hex editor.");

            AddSubheading("Supported Firmware:");
            AddBulletPoint("C132E0278 (2019 Evora GT430): supported.");
            AddBulletPoint("D132E0231, C132E0271 (Evora 400) and E132E0288 (Evora GT): very likely the same layout, but not enabled until the table locations are confirmed. The tool refuses unknown calibrations rather than guessing.");
            AddBulletPoint("B132E0091 (naturally aspirated Evora): not applicable - its HC08 firmware has no rpm-dependent TPS max table.");
            AddParagraph("The firmware is identified from the calibration ID at the start of the calibration file. The 'Firmware profile' option can force a profile, but only use it if you know the firmware shares that profile's layout; the safety checks below still apply.");

            AddSubheading("What You Need:");
            AddBulletPoint("The PROG file you intend to flash (for example T6EVRGT430E01_BIN.cpt): the program image as flashed at address 0x40000. This file is modified.");
            AddBulletPoint("The calibration file you will flash with it (for example your tuned C132E0278_TAB.cpt): the calibration image as flashed at 0x20000. This file is only read.");
            AddBulletPoint("If you only have a full 1 MB flash dump, extract PROG first (bytes 0x40000 to the end). The tool does not accept full dumps.");

            AddSubheading("How to Use:");
            AddParagraph("1. Open Tools > HC08 TPS Table Patch.");
            AddParagraph("2. Click Browse next to Firmware and select the PROG (*_BIN.cpt) file.");
            AddParagraph("3. Click Browse next to Calibration and select the calibration (*_TAB.cpt) file. The check runs automatically once both files are selected.");
            AddParagraph("4. Review the result. The table lists all 16 breakpoints with the calibration rpm, the HC08 axis rpm, the HC08 value now, the calibration value, and the HC08 value after patching. Green rows will be raised; yellow rows are where the calibration is lower and the HC08 value is kept; a blue HC08 axis cell shows a breakpoint whose rpm will be rewritten (see below). The chart shows the three curves against rpm.");
            AddParagraph("5. If an update is needed, leave 'Save a timestamped backup' ticked and click 'Apply Patch...'. Confirm the prompt (the default answer is No). The original is saved next to the PROG file as <name>.<date-time>.bak, and the dialog re-checks the file to show that it is now up to date.");
            AddParagraph("6. Flash the patched PROG together with the calibration. A calibration-only flash does not include PROG, so build a CRP containing both files with Tools > Create CRP File..., then flash that CRP with Tools > T6E Calibration Flasher.");
            AddParagraph("'Copy Report' copies a plain-text summary of the check (the same format as the hc08_tps_sync.py script) to the clipboard for your records or for sharing.");

            AddSubheading("When the RPM Axes Differ:");
            AddParagraph("Both tables have their own 16-point rpm axis, stored in different units. Normally they hold the same breakpoints (the HC08 axis agrees with the calibration to within one HC08 step of about 32 rpm). If you have moved the breakpoints of 'tps: scaling factor rpm' in your calibration, or the PROG was patched by an older script that copied the calibration axis bytes without converting them, the two axes no longer match.");
            AddParagraph("In that case the calibration axis is used as the reference: it is converted to HC08 units and written over the HC08 rpm axis, so both processors use the same breakpoints. The table values are then compared breakpoint by breakpoint on the calibration axis, raising the HC08 value wherever the calibration is higher. The dialog marks every rewritten breakpoint in blue, the status line explains the change, and the confirmation prompt lists it.");
            AddParagraph("Because the old HC08 values stay at their index while their rpm moves, the patched HC08 limit is guaranteed to be at or above the calibration at every rpm, but not necessarily at or above the old HC08 curve wherever a breakpoint moved. When the axes already match, the axis is left untouched.");
            AddParagraph("The HC08 axis can only hold up to about 8128 rpm, and adjacent calibration breakpoints must be at least one HC08 step (about 32 rpm) apart so they convert to distinct HC08 breakpoints. Calibrations that break either rule are refused.");

            AddSubheading("Safety Checks:");
            AddParagraph("Before anything is written, the tool verifies all of the following and refuses to patch if any check fails:");
            AddBulletPoint("The PROG file contains the HC08CODE marker. This also catches the PROG and calibration files being selected the wrong way round.");
            AddBulletPoint("There is a profile for the calibration ID, and the calibration file is long enough for it.");
            AddBulletPoint("Exactly one checksum instruction is found in PROG.");
            AddBulletPoint("Both rpm axes - the calibration axis and the HC08 axis currently in PROG - are strictly increasing, with every breakpoint above the one before. An axis that is not increasing means the file is damaged or the table locations are wrong for this firmware.");
            AddBulletPoint("If the axes differ, every calibration breakpoint fits on the HC08 axis and the converted axis is still strictly increasing.");
            AddBulletPoint("The checksum currently stored in PROG matches the HC08 contents. If it does not, something else has already modified the HC08 firmware, and the tool will not cover that up.");
            AddParagraph("After building the patched image in memory, the tool re-checks it from scratch: the two axes must now agree and be strictly increasing, and only the HC08 axis, the raised table bytes and the two checksum bytes may have changed. When writing, it confirms the file on disk has not changed since it was checked, writes to a temporary file and then replaces the original, and reads the result back.");

            AddSubheading("Error Messages:");
            AddBulletPoint("'HC08CODE marker not found': the selected Firmware file is not a T6 PROG file, or the two files are swapped.");
            AddBulletPoint("'No profile for calibration ...': the firmware is not supported (see Supported Firmware).");
            AddBulletPoint("'Calibration is only ... bytes': the calibration file is truncated or is not a calibration file.");
            AddBulletPoint("'rpm axis is not strictly increasing': a breakpoint is not above the one before it. For the calibration axis, fix the breakpoints in your tuning tool. For the HC08 axis, the PROG is damaged or does not match this firmware's layout - start from a known-good PROG. For the converted HC08 axis, two calibration breakpoints are closer than one HC08 step (about 32 rpm); spread them further apart.");
            AddBulletPoint("'outside the range the HC08 axis can hold': a calibration breakpoint is above about 8128 rpm, which the HC08 axis cannot represent.");
            AddBulletPoint("'HC08 checksum already inconsistent': the HC08 firmware in this PROG was modified elsewhere without fixing its checksum. Start from a known-good PROG file.");
            AddBulletPoint("'Expected 1 HC08 checksum instruction': the PROG is from an unsupported or heavily modified firmware.");
            AddBulletPoint("'The PROG file changed on disk after it was checked': the file was modified while the dialog was open. It is re-checked automatically; review the new result before applying.");

            AddSubheading("Important Notes:");
            AddBulletPoint("Experimental: the patch output has been verified byte-for-byte against the reference script and by independent checksum, but how the HC08 responds when the main processor exceeds its table has not been fully characterised. Keep the backup and your original files.");
            AddBulletPoint("The HC08 is a safety monitor. Only raise the TPS max table if you understand the effect on throttle behaviour.");
            AddBulletPoint("Patching the file has no effect until the patched PROG is flashed to the ECU.");
        }

        private void ShowAdaptersHelp()
        {
            AddHeading("Supported Adapters");

            AddParagraph("LotusECMLogger works with J2534-compliant pass-thru devices connected via USB. The J2534 standard ensures compatibility across different hardware manufacturers.");

            AddSubheading("Popular Adapters:");

            AddSubheading("Tactrix OpenPort 2.0 (discontinued)");
            AddParagraph("A widely used J2534 device known for its reliability and performance. The OpenPort 2.0 was one of the most popular choices among enthusiasts and professional tuners, but it has been discontinued and is no longer manufactured.");
            AddBulletPoint("Fully J2534 compliant");
            AddBulletPoint("Supports multiple vehicle protocols");
            AddBulletPoint("Extensive community support");
            AddBulletPoint("No longer in production - check the used market");

            AddSubheading("TopDon RLink X3");
            AddParagraph("A currently available J2534-compliant pass-thru device that works with LotusECMLogger. The required J2534 driver is not included with the device - download and install it from TopDon before connecting.");
            AddBulletPoint("J2534 compliant");
            AddBulletPoint("Requires the J2534 driver download from TopDon");
            AddBulletPoint("A readily available alternative to the discontinued OpenPort 2.0");

            AddSubheading("Requirements:");
            AddBulletPoint("Device must be J2534 compliant");
            AddBulletPoint("Manufacturer drivers must be installed");
            AddBulletPoint("USB connection to computer");
            AddBulletPoint("OBD-II connection to vehicle");

            AddSubheading("Troubleshooting Adapter Issues:");
            AddParagraph("If your adapter is not working:");
            AddBulletPoint("Ensure the latest drivers are installed from the manufacturer's website");
            AddBulletPoint("Try a different USB port or USB cable");
            AddBulletPoint("Ensure your vehicle's ignition is on but engine may be off");
        }

        private void ShowTroubleshooting()
        {
            AddHeading("Troubleshooting");

            AddSubheading("Connection Issues:");

            AddParagraph("Problem: No J2534 device is found, or the connection fails");
            AddBulletPoint("An error reading 'Sequence contains no elements' means no J2534 driver is installed on this computer: install your device's driver");
            AddBulletPoint("Ensure your J2534 device is connected via USB");
            AddBulletPoint("Install or update device drivers from manufacturer");
            AddBulletPoint("Check Windows Device Manager for hardware issues");
            AddBulletPoint("Try unplugging and reconnecting the device");
            AddBulletPoint("Restart the application after connecting the device");

            AddParagraph("Problem: The ECU does not respond (timeouts)");
            AddBulletPoint("Verify your vehicle's ignition is on");
            AddBulletPoint("Check OBD-II connection is secure");
            AddBulletPoint("Ensure vehicle battery has sufficient charge");
            AddBulletPoint("Try disconnecting other devices from the OBD-II port");
            AddBulletPoint("Some vehicles require engine to be running for certain operations");

            AddSubheading("Logging Issues:");

            AddParagraph("Problem: The logger fails to start, or no data is logged");
            AddBulletPoint("Select a valid OBD configuration from the dropdown");
            AddBulletPoint("Ensure J2534 device is connected before starting");
            AddBulletPoint("Check that no other software is using the J2534 device");
            AddBulletPoint("Verify the selected configuration is compatible with your vehicle");

            AddParagraph("Problem: Slow refresh rate or choppy data");
            AddBulletPoint("Reduce the number of parameters being logged");
            AddBulletPoint("Try a different USB port (USB 3.0 recommended)");
            AddBulletPoint("Close other applications that might be using resources");
            AddBulletPoint("Check for USB driver updates");

            AddSubheading("ECU Coding Issues:");

            AddParagraph("Problem: 'Failed to read coding' or 'Failed to write coding'");
            AddBulletPoint("Stop any active logging sessions first");
            AddBulletPoint("Ensure ignition is on with engine off");
            AddBulletPoint("Some coding operations require specific ECU states");
            AddBulletPoint("Not all Lotus ECUs support coding modifications");
            AddBulletPoint("Check that you have a T6 ECU (coding may not work on older models)");

            AddSubheading("Emissions Check Issues:");

            AddParagraph("Problem: The verdict says INCONCLUSIVE");
            AddBulletPoint("Read the checks list - the row showing 'Unknown' says what could not be judged");
            AddBulletPoint("'Model year unknown' - pick the model year from the dropdown; the VIN could not be decoded");
            AddBulletPoint("'not in config\\stock_software.json' - the California software check has no stock reference for this calibration ID; see the Emissions Check topic");
            AddBulletPoint("'unavailable' rows in the details list - a read failed; run the check again with the ignition on");

            AddParagraph("Problem: Monitors stay 'Incomplete'");
            AddBulletPoint("Monitors only complete during driving that meets each one's conditions (warm engine, steady cruise, deceleration, and so on), which can take several days");
            AddBulletPoint("Clearing codes or disconnecting the battery resets all monitors - avoid both before an inspection");
            AddBulletPoint("Use the 'This Drive Cycle' column to see which monitors ran on the current drive");

            AddSubheading("ABS/ESP Issues:");

            AddParagraph("Problem: 'No response from ABS module (timeout)'");
            AddBulletPoint("Ensure the ignition is ON - with it off the ABS module is asleep and answers nothing");
            AddBulletPoint("Stop any active logging session; ABS operations need the J2534 device to themselves");
            AddBulletPoint("Stop the ABS telemetry monitor if it is running - it also holds the device");
            AddBulletPoint("Run 'Test Connection' on the ABS tab. If the engine ECU answers but the ABS does not, the bus and adapter are fine and the problem is specific to the ABS module");
            AddBulletPoint("Check whether 'ABS telemetry' shows as broadcasting in the Test Connection results. If it does, the module is powered and running, and the issue is with diagnostic addressing rather than a dead module");
            AddBulletPoint("ABS support targets the Bosch ESP8 module fitted to the Evora. Other Lotus models use different ABS modules that will not answer these requests");

            AddParagraph("Problem: An actuation routine is refused");
            AddBulletPoint("Click 'Check Preconditions' - it reports each condition separately so you can see which one is not met");
            AddBulletPoint("The most common causes are the brake pedal being pressed or the vehicle not being fully stationary");
            AddBulletPoint("The engine must be OFF with the ignition ON; the module refuses to actuate with the engine running");
            AddBulletPoint("If no telemetry is seen at all, the module is asleep - switch the ignition on");

            AddParagraph("Problem: Live State rows show 'unavailable'");
            AddBulletPoint("Check the SecurityAccess row near the top of the results - memory reads require the unlock to have succeeded");
            AddBulletPoint("Individual locations may be refused by the module while others succeed; this is reported per row and a partial result is still usable");
            AddBulletPoint("The reason for each refusal is shown in the Detail column - 'conditionsNotCorrect' points at vehicle state, 'securityAccessDenied' at the unlock");

            AddSubheading("CCP Issues:");

            AddParagraph("Problem: 'No CCP reply to Connect', 'No response' on the High-Speed Log or Snapshots tab, or 'HS LOGGER: UNAVAILABLE'");
            AddBulletPoint("These all mean the ECU did not answer over CCP, which the Live Tuning tab, High-Speed Log, Snapshots and Erase Model Info all use");
            AddBulletPoint("Most often the calibration does not enable CCP on the OBD-II bus. CAL_ccp_enable must be 1; stock calibrations ship with 0 (off: 2011 Evora NA and S) or 2 (another CAN bus: Evora 400, GT430 and GT). Flash a calibration with it set to 1 - it cannot be turned on over CCP");
            AddBulletPoint("Otherwise, switch the ignition on and check the OBD-II and USB connections");
            AddBulletPoint("Only T6 ECUs from 2011 on are supported; the 2010 Evora's ECU is not yet");

            AddParagraph("Problem: 'Sync stopped' on the Calibration page");
            AddBulletPoint("The ECU's calibration changed outside the session (another tool wrote to it, or a restart reloaded the flashed calibration), or a write failed. Click 'Refresh from ECU' to read it again, then send the file or take the ECU's values");

            AddParagraph("Problem: 'No live cursor' on a table");
            AddBulletPoint("No axis of that table has an input in the A2L, usually because the firmware reads it with different inputs in different places. The table can still be edited");
            AddParagraph("Problem: 'Live cursor unavailable' or a watch says no DAQ list is free");
            AddBulletPoint("The ECU's DAQ lists are in use by the High-Speed Log, a variable watch or a recording. The Traffic page shows who holds them. Stop one, or record, which streams every table's inputs at once");

            AddParagraph("Problem: The Self-Test skips the DAQ check");
            AddBulletPoint("It needs every DAQ list. Stop the High-Speed Log, any variable watch, recording and the tuning cursor, then run it again");

            AddSubheading("General Tips:");
            AddBulletPoint("Always ensure your vehicle battery is fully charged before diagnostic operations");
            AddBulletPoint("Keep your J2534 device drivers up to date");
            AddBulletPoint("Don't interrupt operations like ECU coding or calibration flashing");
            AddBulletPoint("Check file permissions if you encounter file save errors");
            AddBulletPoint("Consult vehicle-specific forums for known compatibility issues");

            AddSubheading("Getting Help:");
            AddParagraph("If you continue experiencing issues:");
            AddBulletPoint("Check the project GitHub page for known issues and solutions");
            AddBulletPoint("Review log files in the Documents\\LotusECMLogger folder for error details");
            AddBulletPoint("Consult Lotus enthusiast forums for vehicle-specific guidance");
            AddBulletPoint("Ensure you're using the latest version of LotusECMLogger");
        }
    }
}
