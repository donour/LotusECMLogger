using LotusECMLogger.Controls.Navigation;

namespace LotusECMLogger
{
    // Navigation design: task sidebar. One grouped list of every page down the left, the way TunerStudio, HP Tuners
    // VCM Suite and most desktop tools work: all pages in view, one click away, grouped by what the user is doing. A
    // title strip names the open page. Pages with their own sub-pages (Live Tuning, ABS, Trouble Codes, Performance
    // History) keep one row of tabs; nothing is nested deeper.
    public partial class MainWindow
    {
        private GroupedPageList? sidebar;
        private PageHeader? pageHeader;

        partial void InstallNavigation()
        {
            SuspendLayout();
            TabHeaders.Hide(mainTabControl);
            var content = WrapPageHost();
            pageHeader = new PageHeader();
            content.Controls.Add(pageHeader);

            int width = Font.Height * 11;
            var side = new Panel { Dock = DockStyle.Left, Width = width, BackColor = SystemColors.Window, Name = "sidebarPanel" };
            sidebar = new GroupedPageList { Dock = DockStyle.Fill, Name = "sidebar" };
            var status = new AdapterStatusLabel
            {
                Dock = DockStyle.Bottom, Height = Font.Height * 2, Padding = new Padding(Font.Height, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft, BackColor = SystemColors.Window,
            };
            var divider = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = SystemColors.ControlDark };
            side.Controls.Add(sidebar);
            side.Controls.Add(status);
            side.Controls.Add(divider);
            Controls.Add(side);
            ArrangeDocking(content);

            sidebar.AddGroup("Vehicle", pages["vehicleInfo"], pages["performanceHistory"], pages["ecuCoding"]);
            sidebar.AddGroup("Diagnostics", pages["dtc"], pages["emissions"], pages["abs"]);
            sidebar.AddGroup("Logging", pages["highSpeedLog"], pages["obdLogger"], pages["obdSetup"]);
            sidebar.AddGroup("ECU memory", pages["liveTuning"], pages["snapshots"], pages["canMonitor"]);

            MinimumSize = new Size(MinimumSize.Width + width, MinimumSize.Height);
            ResumeLayout(true);

            navigate = page =>
            {
                page.Select(mainTabControl);
                sidebar.ShowCurrent(page);
                pageHeader.Show(pages.Values.FirstOrDefault(p => p.Page == page.Page && p.SubTabs is null) ?? page);
            };
            sidebar.PageChosen += page => navigate(page);
            ShowPage("vehicleInfo");
        }
    }
}
