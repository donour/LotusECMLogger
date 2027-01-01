namespace LotusECMLogger.Controls.Navigation
{
    /// <summary>
    /// A home screen of large tiles under group headings, the main menu of a Cobb Accessport or a handheld scan tool:
    /// big targets that suit a laptop on the passenger seat or a touch screen, each with a line on what it does.
    /// </summary>
    internal sealed class TileLauncher : Panel
    {
        private readonly FlowLayoutPanel flow = new()
        {
            Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, FlowDirection = FlowDirection.LeftToRight,
        };
        private readonly ToolTip tips = new();

        /// <summary>Raised when the user picks a tile.</summary>
        public event Action<AppPage>? PageChosen;

        public TileLauncher()
        {
            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;
            Controls.Add(flow);
        }

        public void AddGroup(string heading, params AppPage[] groupPages)
        {
            int pad = Font.Height / 2;
            flow.Padding = new Padding(pad * 2, pad, pad, pad);
            var label = new Label
            {
                Text = heading.ToUpperInvariant(), AutoSize = true, ForeColor = SystemColors.GrayText,
                Font = new Font(Font.FontFamily, Font.Size * 0.9f, FontStyle.Bold),
                Margin = new Padding(pad, flow.Controls.Count == 0 ? pad : pad * 3, 0, pad / 2),
            };
            flow.Controls.Add(label);
            flow.SetFlowBreak(label, true);
            Control? last = null;
            foreach (var page in groupPages)
            {
                last = Tile(page, pad);
                flow.Controls.Add(last);
            }
            if (last is not null) flow.SetFlowBreak(last, true);
        }

        private Button Tile(AppPage page, int pad)
        {
            int iconSize = Font.Height * 2;
            var tile = new Button
            {
                Text = page.Title, Image = page.Icon(iconSize, Color.FromArgb(0, 102, 68)),
                TextImageRelation = TextImageRelation.ImageAboveText, ImageAlign = ContentAlignment.BottomCenter,
                TextAlign = ContentAlignment.TopCenter, FlatStyle = FlatStyle.Flat, BackColor = SystemColors.Control,
                Size = new Size(Font.Height * 10, Font.Height * 6), Margin = new Padding(pad),
                Font = new Font(Font.FontFamily, Font.Size * 1.05f, FontStyle.Bold), Cursor = Cursors.Hand,
                Padding = new Padding(pad), Name = "tile_" + page.Key, Tag = page, UseMnemonic = false,
            };
            tile.FlatAppearance.BorderColor = SystemColors.ControlDark;
            tile.FlatAppearance.MouseOverBackColor = Color.FromArgb(40, SystemColors.Highlight);
            tips.SetToolTip(tile, page.Description);
            tile.Click += (_, _) => PageChosen?.Invoke(page);
            return tile;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tips.Dispose();
            base.Dispose(disposing);
        }
    }
}
