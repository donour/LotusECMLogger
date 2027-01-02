using LotusECMLogger.Controls.Navigation;

namespace LotusECMLogger
{
    // The pages of the main window as one flat catalog, for the sidebar to list. The pages themselves stay where
    // MainWindow builds them: tabs of mainTabControl, whose row of tabs the sidebar hides.
    public partial class MainWindow
    {
        private readonly Dictionary<string, AppPage> pages = [];

        /// <summary>Every page and sub-page, by key.</summary>
        internal IReadOnlyDictionary<string, AppPage> Pages => pages;

        /// <summary>Goes to a page by its key, as the user would through the sidebar.</summary>
        /// <exception cref="ArgumentException">No page has that key.</exception>
        internal void ShowPage(string key)
        {
            if (!pages.TryGetValue(key, out var page)) throw new ArgumentException($"No page is called '{key}'.", nameof(key));
            page.Select(mainTabControl);
        }

        /// <summary>Fills <see cref="pages"/>; runs once every page's control is in place.</summary>
        private void BuildPages()
        {
            static Func<int, Color, Bitmap> Glyph(string glyph) => (size, color) => GuiIcons.Render(glyph, size, color);
            Func<int, Color, Bitmap> brake = GuiIcons.RenderBrakeRotor;

            void Add(AppPage page) => pages.Add(page.Key, page);

            Add(new("vehicleInfo", "Vehicle Information", Glyph(GuiIcons.VehicleInfo), vehicleInfoTab)
                { Description = "VIN, calibration, CVN and module identification; VIN write, dyno mode, adaptations reset" });
            Add(new("performanceHistory", "Performance History", Glyph(GuiIcons.PerformanceHistory), performanceHistoryTab)
                { Description = "Lifetime usage, limiter and over-rev events stored in the ECU" });
            Add(new("highSpeedLog", "High-Speed Log", Glyph(GuiIcons.HighSpeedLog), highSpeedLogTab)
                { Description = "Internal ECU channels at up to 100 Hz over CCP" });
            Add(new("obdLogger", "OBD-II Logger", Glyph(GuiIcons.LiveData), loggerTab)
                { Description = "Mode 01, Mode 22 and ABS parameters, live and to CSV" });
            Add(new("obdSetup", "OBD-II Log Setup", Glyph(GuiIcons.ConfigTab), configEditorTab)
                { Description = "Edit the ECUs and requests an OBD-II log uses" });
            Add(new("ecuCoding", "ECU Coding", Glyph(GuiIcons.EcuCoding), codingDataTab)
                { Description = "Read and change the vehicle configuration bits" });
            Add(new("dtc", "Trouble Codes", Glyph(GuiIcons.Dtc), dtcTab)
                { Description = "Stored, pending and permanent codes, freeze frame, clear codes" });
            Add(new("emissions", "Emissions", Glyph(GuiIcons.Emissions), emissionsTab)
                { Description = "Readiness monitors and an inspection pre-check" });
            Add(new("snapshots", "Snapshots", Glyph(GuiIcons.Snapshots), snapshotsTab)
                { Description = "Download learned data, calibration or program flash to a file" });
            Add(new("liveTuning", "Live Tuning", Glyph(GuiIcons.Connect), ccpTab)
                { Description = "CCP memory, calibration editor with live sync, variables, self-test" });
            Add(new("abs", "ABS / ESP", brake, absTab)
                { Description = "Bosch ESP8 faults, live state, telemetry and actuation" });
            Add(new("canMonitor", "CAN Monitor", Glyph(GuiIcons.CanMonitor), canMonitorTab)
                { Description = "Passive raw CAN capture with filters and export" });

            // Sub-pages, so ShowPage (and the tests) can open one of a page's own tabs directly.
            if (TabHeaders.Find(dtcTab, "dtcTabControl") is { } dtcTabs)
            {
                Add(new("dtc.standard", "OBD-II Trouble Codes", Glyph(GuiIcons.Dtc), dtcTab, dtcTabs, "standardTab"));
                Add(new("dtc.mode13", "All Codes (Mode 0x13)", Glyph(GuiIcons.Dtc), dtcTab, dtcTabs, "mode13Tab"));
            }
            if (TabHeaders.Find(absTab, "absTabs") is { } absTabs)
            {
                Add(new("abs.module", "Module & Faults", Glyph(GuiIcons.Dtc), absTab, absTabs, "moduleTab"));
                Add(new("abs.liveState", "Live State", Glyph(GuiIcons.LiveData), absTab, absTabs, "liveStateTab"));
                Add(new("abs.telemetry", "Telemetry", Glyph(GuiIcons.HighSpeedLog), absTab, absTabs, "telemetryTab"));
                Add(new("abs.actuation", "Pump & Valves", Glyph(GuiIcons.DynoMode), absTab, absTabs, "actuationTab"));
            }
            if (TabHeaders.Find(ccpTab, "subTabs") is { } ccpTabs)
            {
                Add(new("tuning.calibration", "Calibration", Glyph(GuiIcons.EcuCoding), ccpTab, ccpTabs, "tuningPage"));
                Add(new("tuning.memory", "Memory", Glyph(GuiIcons.Read), ccpTab, ccpTabs, "memoryPage"));
                Add(new("tuning.variables", "Variables", Glyph(GuiIcons.LiveData), ccpTab, ccpTabs, "variablesPage"));
                Add(new("tuning.traffic", "Traffic", Glyph(GuiIcons.CanMonitor), ccpTab, ccpTabs, "trafficPage"));
                Add(new("tuning.selfTest", "Self-Test", Glyph(GuiIcons.Emissions), ccpTab, ccpTabs, "selfTestPage"));
            }
        }
    }
}
