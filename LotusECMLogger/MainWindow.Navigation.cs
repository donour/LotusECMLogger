using LotusECMLogger.Controls.Navigation;

namespace LotusECMLogger
{
    // Navigation design: launcher. The app opens on a home screen of large tiles, like a Cobb Accessport's main menu
    // or a handheld scan tool: pick a job, and its page fills the window. A bar across the top has Home and Back, the
    // trail to the open page, and the adapter's state. No main row of tabs; pages with their own sub-pages keep one.
    public partial class MainWindow
    {
        private readonly Stack<AppPage> backStack = new();
        private AppPage? currentPage;

        partial void InstallNavigation()
        {
            SuspendLayout();
            TabHeaders.Hide(mainTabControl);

            var homeTab = new TabPage("Home") { Name = "homeTab", UseVisualStyleBackColor = true };
            var launcher = new TileLauncher { Name = "launcher" };
            homeTab.Controls.Add(launcher);
            mainTabControl.TabPages.Insert(0, homeTab);
            pages.Add("home", new AppPage("home", "Home", (s, c) => GuiIcons.Render(GuiIcons.VehicleInfo, s, c), homeTab));

            var groups = new (string Name, string[] Keys)[]
            {
                ("Vehicle", ["vehicleInfo", "performanceHistory", "ecuCoding"]),
                ("Diagnostics", ["dtc", "emissions", "abs"]),
                ("Logging", ["highSpeedLog", "obdLogger", "obdSetup"]),
                ("ECU memory", ["liveTuning", "snapshots", "canMonitor"]),
            };
            string GroupOf(AppPage page) =>
                groups.FirstOrDefault(g => g.Keys.Any(k => pages[k].Page == page.Page)).Name ?? "";

            // The top bar: Home, Back, where you are, and the adapter.
            int h = Font.Height;
            var bar = new Panel { Dock = DockStyle.Top, Height = (int)(h * 2.4), Name = "launcherBar", Padding = new Padding(h / 2, h / 4, h / 2, h / 4) };
            bar.Paint += (_, e) =>
            {
                using var pen = new Pen(SystemColors.ControlDark);
                e.Graphics.DrawLine(pen, 0, bar.Height - 1, bar.Width, bar.Height - 1);
            };
            Button BarButton(string text, string glyph) => new()
            {
                Text = text, Image = GuiIcons.Render(glyph, h, SystemColors.ControlText), Dock = DockStyle.Left,
                TextImageRelation = TextImageRelation.ImageBeforeText, AutoSize = true, FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 0, h / 2, 0), Padding = new Padding(h / 3, 0, h / 3, 0),
            };
            var home = BarButton("Home", GuiIcons.VehicleInfo);
            var back = BarButton("Back", "\uE72B");
            home.FlatAppearance.BorderSize = back.FlatAppearance.BorderSize = 0;
            var trail = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true,
                Font = new Font(Font.FontFamily, Font.Size * 1.1f), Padding = new Padding(h / 2, 0, 0, 0),
            };
            var adapterState = new AdapterStatusLabel { Dock = DockStyle.Right, Width = h * 16, TextAlign = ContentAlignment.MiddleRight };
            bar.Controls.Add(trail);
            bar.Controls.Add(adapterState);
            bar.Controls.Add(back);
            bar.Controls.Add(home);

            var content = WrapPageHost();
            Controls.Add(bar);
            ArrangeDocking(content);
            ResumeLayout(true);

            foreach (var (name, keys) in groups) launcher.AddGroup(name, [.. keys.Select(k => pages[k])]);

            void Go(AppPage page, bool remember)
            {
                if (remember && currentPage is not null && currentPage.Key != page.Key) backStack.Push(currentPage);
                currentPage = page;
                page.Select(mainTabControl);
                bool atHome = page.Key == "home";
                back.Enabled = backStack.Count > 0;
                home.Enabled = !atHome;
                var main = pages.Values.FirstOrDefault(p => p.Page == page.Page && p.SubTabs is null) ?? page;
                trail.Text = atHome ? "Choose a job" : $"Home  ›  {GroupOf(page)}  ›  {main.Title}";
            }
            navigate = page => Go(page, remember: true);
            launcher.PageChosen += page => navigate(page);
            home.Click += (_, _) => navigate(pages["home"]);
            back.Click += (_, _) => { if (backStack.Count > 0) Go(backStack.Pop(), remember: false); };
            ShowPage("home");
        }
    }
}
