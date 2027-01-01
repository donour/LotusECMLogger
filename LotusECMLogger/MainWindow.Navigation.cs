using LotusECMLogger.Controls.Navigation;

namespace LotusECMLogger
{
    // Navigation design: mode bar. The app splits into what the user has come to do, the way tuning suites do (HP
    // Tuners' Scanner and Editor, EcuTek's and Cobb's diagnose / log / tune split, MoTeC's workbooks): three large mode
    // buttons across the top, and under them one row holding only that mode's pages. Live Tuning's own pages join the
    // Tune row, so its connect bar stays and its sub-tabs go. Each mode remembers its last page.
    public partial class MainWindow
    {
        private sealed record Mode(string Name, string Glyph, string[] Keys);

        private static readonly Mode[] Modes =
        [
            new("Diagnose", GuiIcons.Dtc, ["vehicleInfo", "dtc", "emissions", "abs", "performanceHistory"]),
            new("Log", GuiIcons.LiveData, ["highSpeedLog", "obdLogger", "obdSetup", "canMonitor"]),
            new("Tune && Program", GuiIcons.EcuCoding,
                ["tuning.calibration", "tuning.memory", "tuning.variables", "tuning.traffic", "tuning.selfTest", "ecuCoding", "snapshots"]),
        ];

        private readonly Dictionary<Mode, AppPage> lastPageInMode = [];

        partial void InstallNavigation()
        {
            SuspendLayout();
            TabHeaders.Hide(mainTabControl);
            if (pages.TryGetValue("tuning.memory", out var tuning) && tuning.SubTabs is not null) TabHeaders.Hide(tuning.SubTabs);

            int iconSize = (int)(Font.Height * 1.3);
            var modeBar = new ToolStrip
            {
                Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden, RenderMode = ToolStripRenderMode.Professional,
                Padding = new Padding(Font.Height / 2, Font.Height / 4, 0, Font.Height / 4), ImageScalingSize = new Size(iconSize, iconSize),
                Name = "modeBar", Font = new Font(Font.FontFamily, Font.Size * 1.15f, FontStyle.Bold),
            };
            var pageStrip = new ToolStrip
            {
                Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden, RenderMode = ToolStripRenderMode.Professional,
                Padding = new Padding(Font.Height / 2, 2, 0, 2), ImageScalingSize = new Size(Font.Height, Font.Height),
                Name = "pageStrip", BackColor = SystemColors.Window,
            };
            var adapterState = new ToolStripLabel { Alignment = ToolStripItemAlignment.Right, ForeColor = SystemColors.GrayText };
            var tracker = new AdapterStatusLabel();
            tracker.TextChanged += (_, _) => { adapterState.Text = tracker.Text; adapterState.ForeColor = tracker.ForeColor; };
            Disposed += (_, _) => tracker.Dispose();

            var modeButtons = new Dictionary<Mode, ToolStripButton>();
            foreach (var mode in Modes)
            {
                var button = new ToolStripButton(mode.Name, GuiIcons.Render(mode.Glyph, iconSize, SystemColors.ControlText))
                {
                    TextImageRelation = TextImageRelation.ImageBeforeText, Padding = new Padding(Font.Height / 2, 2, Font.Height / 2, 2),
                    Tag = mode,
                };
                button.Click += (_, _) => navigate?.Invoke(lastPageInMode.GetValueOrDefault(mode) ?? pages[mode.Keys[0]]);
                modeBar.Items.Add(button);
                modeButtons[mode] = button;
            }
            modeBar.Items.Add(adapterState);

            var content = WrapPageHost();
            Controls.Add(pageStrip);
            Controls.Add(modeBar);
            pageStrip.BringToFront();
            ArrangeDocking(content);
            ResumeLayout(true);
            // The handle must exist for the adapter line to follow the broker.
            tracker.CreateControl();

            Mode? shownMode = null;
            var pageButtons = new List<ToolStripButton>();
            navigate = page =>
            {
                var mode = Modes.FirstOrDefault(m => m.Keys.Contains(page.Key))
                    ?? Modes.First(m => m.Keys.Any(k => pages[k].Page == page.Page));
                if (mode != shownMode)
                {
                    shownMode = mode;
                    foreach (var (m, b) in modeButtons) b.Checked = m == mode;
                    pageStrip.SuspendLayout();
                    pageStrip.Items.Clear();
                    pageButtons.Clear();
                    foreach (string key in mode.Keys)
                    {
                        var target = pages[key];
                        var button = new ToolStripButton(target.Title.Replace("&", "&&"), target.Icon(Font.Height, SystemColors.ControlText))
                        {
                            Tag = target, Padding = new Padding(Font.Height / 3, 2, Font.Height / 3, 2),
                            ToolTipText = target.Description,
                        };
                        button.Click += (_, _) => navigate!(target);
                        pageStrip.Items.Add(button);
                        pageButtons.Add(button);
                    }
                    pageStrip.ResumeLayout(true);
                }
                page.Select(mainTabControl);
                var current = pageButtons.FirstOrDefault(b => ((AppPage)b.Tag!).Key == page.Key)
                    ?? pageButtons.FirstOrDefault(b => ((AppPage)b.Tag!).IsShowing(mainTabControl));
                foreach (var b in pageButtons)
                {
                    b.Checked = b == current;
                    b.Font = new Font(pageStrip.Font, b.Checked ? FontStyle.Bold : FontStyle.Regular);
                }
                if (current?.Tag is AppPage shown) lastPageInMode[mode] = shown;
            };
            ShowPage("vehicleInfo");
        }
    }
}
