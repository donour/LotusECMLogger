using LotusECMLogger.Controls.Navigation;

namespace LotusECMLogger
{
    // Navigation design: workshop. Organised the way dealer scan tools are (GM GDS2, VW ODIS, Toyota Techstream,
    // Bosch ESI): the car first, then its modules, then each module's functions in a fixed order (identification,
    // codes, data, tests, coding and programming). A vehicle bar stays on top; a module tree down the left replaces
    // every row of tabs except Performance History's; the start page is a network overview with a card per module.
    public partial class MainWindow
    {
        private TreeView? moduleTree;
        private PageHeader? pageHeader;
        private bool syncingTree;

        partial void InstallNavigation()
        {
            SuspendLayout();
            TabHeaders.Hide(mainTabControl);
            foreach (string key in new[] { "dtc.standard", "abs.module", "tuning.memory" })
                if (pages.TryGetValue(key, out var sub) && sub.SubTabs is not null) TabHeaders.Hide(sub.SubTabs);

            // Start page: the vehicle's network.
            var overviewTab = new TabPage("Vehicle Overview") { Name = "overviewTab", UseVisualStyleBackColor = true };
            var overview = new VehicleOverview();
            overviewTab.Controls.Add(overview);
            mainTabControl.TabPages.Insert(0, overviewTab);
            pages.Add("overview", new AppPage("overview", "Vehicle Overview", (s, c) => GuiIcons.Render(GuiIcons.VehicleInfo, s, c), overviewTab)
                { Description = "The modules on this car's network and what each one offers" });

            AppPage As(string key, string title) => pages[key] with { Title = title };
            var modules = new (string Name, string Address, string Summary, AppPage[] Functions)[]
            {
                ("Vehicle", "OBD-II, all modules", "Identification and inspection readiness for the whole car.",
                [As("vehicleInfo", "Identification"), As("emissions", "Emissions Readiness"), As("canMonitor", "Network Monitor")]),
                ("Engine (ECM)", "0x7E0 / 0x7E8, CCP", "Lotus T4e and T6 engine control.",
                [As("dtc.standard", "Trouble Codes"), As("dtc.mode13", "All Codes (Mode 0x13)"), As("obdLogger", "Live Data"),
                 As("obdSetup", "Live Data Setup"), As("highSpeedLog", "High-Speed Data"), As("performanceHistory", "Performance History"),
                 As("ecuCoding", "Coding"), As("tuning.calibration", "Calibration"), As("tuning.memory", "Memory"),
                 As("tuning.variables", "Variables"), As("tuning.traffic", "CCP Traffic"), As("tuning.selfTest", "CCP Self-Test"),
                 As("snapshots", "Flash Snapshots")]),
                ("Transmission (TCU)", "0x7E1 / 0x7E9", "Identification and codes are read with the engine's.",
                [As("vehicleInfo", "Identification"), As("dtc.standard", "Trouble Codes")]),
                ("ABS / ESP", "0x6F4 / 0x6F5, KWP2000", "Bosch ESP8 brake control.",
                [As("abs.module", "Identification & Faults"), As("abs.liveState", "Live State"), As("abs.telemetry", "Telemetry"),
                 As("abs.actuation", "Pump & Valves (untested)")]),
            };
            overview.SetModules(modules.Select(m => new VehicleOverview.Module(m.Name, m.Address, m.Summary, m.Functions)));

            // Module tree.
            var icons = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(Font.Height, Font.Height) };
            moduleTree = new TreeView
            {
                Dock = DockStyle.Fill, Name = "moduleTree", BorderStyle = BorderStyle.None, FullRowSelect = true,
                HideSelection = false, ShowLines = false, ItemHeight = (int)(Font.Height * 1.6), ImageList = icons,
                Indent = Font.Height, BackColor = SystemColors.Window,
            };
            int Icon(AppPage page)
            {
                icons.Images.Add(page.Icon(Font.Height, SystemColors.ControlText));
                return icons.Images.Count - 1;
            }
            var root = new TreeNode("Vehicle Overview") { Tag = pages["overview"] };
            root.ImageIndex = root.SelectedImageIndex = Icon(pages["overview"]);
            moduleTree.Nodes.Add(root);
            using var bold = new Font(Font, FontStyle.Bold);
            foreach (var module in modules)
            {
                var node = new TreeNode(module.Name) { Tag = module.Name, NodeFont = new Font(Font, FontStyle.Bold) };
                node.ImageIndex = node.SelectedImageIndex = Icon(module.Functions[0]);
                foreach (var function in module.Functions)
                {
                    int image = Icon(function);
                    node.Nodes.Add(new TreeNode(function.Title, image, image) { Tag = function });
                }
                moduleTree.Nodes.Add(node);
            }
            moduleTree.ExpandAll();
            moduleTree.BeforeSelect += (_, e) =>
            {
                // A module heading opens its first function.
                if (!syncingTree && e.Node?.Tag is string && e.Node.Nodes.Count > 0)
                {
                    e.Cancel = true;
                    moduleTree.SelectedNode = e.Node.Nodes[0];
                }
            };
            moduleTree.AfterSelect += (_, e) =>
            {
                if (!syncingTree && e.Node?.Tag is AppPage page) navigate?.Invoke(page);
            };

            var content = WrapPageHost();
            pageHeader = new PageHeader();
            content.Controls.Add(pageHeader);

            int width = Font.Height * 13;
            var side = new Panel { Dock = DockStyle.Left, Width = width, BackColor = SystemColors.Window, Name = "modulePanel" };
            var divider = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = SystemColors.ControlDark };
            side.Controls.Add(moduleTree);
            side.Controls.Add(divider);
            Controls.Add(side);
            var vehicleBar = VehicleBar();
            Controls.Add(vehicleBar);
            ArrangeDocking(content);
            // The vehicle bar is extra height on top of the one-line page header; the window grows to keep the pages'
            // room, and wider for the tree.
            MinimumSize = new Size(MinimumSize.Width + width, MinimumSize.Height + vehicleBar.Height);
            ClientSize = new Size(ClientSize.Width + width, ClientSize.Height + vehicleBar.Height);
            ResumeLayout(true);

            navigate = page =>
            {
                page.Select(mainTabControl);
                var node = FindNode(moduleTree.Nodes, page);
                syncingTree = true;
                try { if (node is not null) moduleTree.SelectedNode = node; }
                finally { syncingTree = false; }
                var shown = (node?.Tag as AppPage) ?? page;
                pageHeader.Show(shown, node?.Parent is { } parent ? parent.Text + "  ›" : null);
            };
            overview.PageChosen += page => navigate(page);
            ShowPage("overview");
        }

        /// <summary>The bar across the top: the car, a way to identify it, and the adapter's state.</summary>
        private Panel VehicleBar()
        {
            var bar = new Panel
            {
                Dock = DockStyle.Top, Height = (int)(Font.Height * 2.2), BackColor = Color.FromArgb(32, 44, 52),
                Padding = new Padding(Font.Height / 2, 0, Font.Height / 2, 0), Name = "vehicleBar",
            };
            var car = new Label
            {
                Dock = DockStyle.Left, AutoSize = true, ForeColor = Color.White, TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font(Font, FontStyle.Bold), Text = "LOTUS  ",
            };
            var vehicle = new Label
            {
                Dock = DockStyle.Left, AutoSize = true, ForeColor = Color.Gainsboro, TextAlign = ContentAlignment.MiddleLeft,
                Text = "Vehicle not identified yet  ",
            };
            var identify = new LinkLabel
            {
                Dock = DockStyle.Left, AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Text = "Identify vehicle",
                LinkColor = Color.FromArgb(120, 200, 255), ActiveLinkColor = Color.White,
            };
            identify.LinkClicked += (_, _) => ShowPage("vehicleInfo");
            var adapterState = new AdapterStatusLabel { Dock = DockStyle.Right, Width = Font.Height * 16, TextAlign = ContentAlignment.MiddleRight };
            adapterState.ForeColorChanged += (_, _) =>
            {
                if (adapterState.ForeColor == SystemColors.GrayText) adapterState.ForeColor = Color.Gainsboro;
            };
            bar.Controls.Add(identify);
            bar.Controls.Add(vehicle);
            bar.Controls.Add(car);
            bar.Controls.Add(adapterState);
            return bar;
        }

        private static TreeNode? FindNode(TreeNodeCollection nodes, AppPage page)
        {
            foreach (TreeNode node in nodes)
            {
                if (node.Tag is AppPage p && p.Key == page.Key) return node;
                if (FindNode(node.Nodes, page) is { } found) return found;
            }
            return null;
        }
    }
}
