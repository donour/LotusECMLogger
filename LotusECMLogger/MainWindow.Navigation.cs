using LotusECMLogger.Controls.Navigation;

namespace LotusECMLogger
{
    // Navigation: one grouped list of every page down the left, the way TunerStudio, HP Tuners' VCM Suite and most
    // desktop tools work: all pages in view, one click away, grouped by what the user is doing. A title strip names
    // the open page. Pages with their own sub-pages (Live Tuning, ABS, Trouble Codes, Performance History) keep one
    // row of tabs; nothing is nested deeper.
    public partial class MainWindow
    {
        private PageSidebar sidebar = null!;
        private PageHeader pageHeader = null!;

        /// <summary>The main pages by their tab, to name the open page whichever way it was opened.</summary>
        private readonly Dictionary<TabPage, AppPage> mainPages = [];

        /// <summary>Hides the main row of tabs and puts the sidebar and page header around the pages.</summary>
        private void InstallSidebar()
        {
            foreach (var page in pages.Values)
                if (page.SubTabs is null) mainPages.TryAdd(page.Page, page);

            SuspendLayout();
            TabHeaders.Hide(mainTabControl);

            // The pages and their header, filling what the sidebar leaves.
            var content = new Panel { Dock = DockStyle.Fill, Name = "pageContent" };
            Controls.Remove(mainTabControl);
            pageHeader = new PageHeader { Name = "pageHeader" };
            content.Controls.Add(mainTabControl);
            content.Controls.Add(pageHeader);

            int width = Font.Height * 11;
            var side = new Panel { Dock = DockStyle.Left, Width = width, BackColor = SystemColors.Window, Name = "sidebarPanel" };
            sidebar = new PageSidebar { Dock = DockStyle.Fill, Name = "sidebar", TabIndex = 0 };
            var status = new AdapterStatusLabel
            {
                Dock = DockStyle.Bottom, Height = Font.Height * 2, Padding = new Padding(Font.Height, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft, BackColor = SystemColors.Window, Name = "adapterStatus",
            };
            var divider = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = SystemColors.ControlDark };
            side.Controls.Add(sidebar);
            side.Controls.Add(status);
            side.Controls.Add(divider);
            Controls.Add(side);
            Controls.Add(content);

            // WinForms docks from the back of the z-order forward: the status bar and menu span the window, then the
            // sidebar takes the left, then the pages fill the rest.
            content.BringToFront();
            menuStrip1.SendToBack();
            statusStrip1.SendToBack();

            sidebar.AddGroup("Vehicle", pages["vehicleInfo"], pages["performanceHistory"], pages["ecuCoding"]);
            sidebar.AddGroup("Diagnostics", pages["dtc"], pages["emissions"], pages["abs"]);
            sidebar.AddGroup("Logging", pages["highSpeedLog"], pages["obdLogger"], pages["obdSetup"]);
            sidebar.AddGroup("ECU memory", pages["liveTuning"], pages["snapshots"], pages["canMonitor"]);

            MinimumSize = new Size(MinimumSize.Width + width, MinimumSize.Height);
            ClientSize = new Size(ClientSize.Width + width, ClientSize.Height);
            ResumeLayout(true);

            // The tab control stays the one record of which page is open (Ctrl+Tab still moves through the pages), and
            // the sidebar and header follow it.
            sidebar.PageChosen += page => page.Select(mainTabControl);
            mainTabControl.SelectedIndexChanged += (_, _) => ShowOpenPage();
            mainTabControl.SelectedTab = vehicleInfoTab;
            ShowOpenPage();
        }

        private void ShowOpenPage()
        {
            if (mainTabControl.SelectedTab is not { } tab || !mainPages.TryGetValue(tab, out var page)) return;
            sidebar.ShowCurrent(page);
            pageHeader.Show(page);
        }
    }
}
