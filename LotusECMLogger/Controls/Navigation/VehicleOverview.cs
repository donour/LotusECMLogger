namespace LotusECMLogger.Controls.Navigation
{
    /// <summary>
    /// The start page of the workshop design: one card per module on the car's network with its address and the
    /// functions it offers, like the network overview a dealer tool (GM GDS2, VW ODIS, Toyota Techstream) opens on.
    /// </summary>
    internal sealed class VehicleOverview : Panel
    {
        /// <summary>A module card: its name, where it answers on the bus, and its functions.</summary>
        public sealed record Module(string Name, string Address, string Summary, IReadOnlyList<AppPage> Functions);

        /// <summary>Raised when the user picks a function on a card.</summary>
        public event Action<AppPage>? PageChosen;

        private readonly FlowLayoutPanel cards = new()
        {
            Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, FlowDirection = FlowDirection.LeftToRight,
        };

        public VehicleOverview()
        {
            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;
            Controls.Add(cards);
        }

        public void SetModules(IEnumerable<Module> modules)
        {
            cards.SuspendLayout();
            cards.Controls.Clear();
            int pad = Font.Height / 2;
            cards.Padding = new Padding(pad);
            foreach (var module in modules) cards.Controls.Add(Card(module, pad));
            cards.ResumeLayout(true);
        }

        private Control Card(Module module, int pad)
        {
            int width = Font.Height * 14;
            var card = new Panel { Width = width, Margin = new Padding(pad), Padding = new Padding(pad), BackColor = SystemColors.Control };
            card.Paint += (_, e) =>
            {
                using var accent = new SolidBrush(Color.FromArgb(0, 120, 80));
                e.Graphics.FillRectangle(accent, 0, 0, card.Width, Math.Max(3, Font.Height / 6));
                using var pen = new Pen(SystemColors.ControlDark);
                e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            };

            int y = pad + Font.Height / 3;
            var name = new Label
            {
                Text = module.Name, AutoSize = true, Location = new Point(pad, y),
                Font = new Font(Font.FontFamily, Font.Size * 1.2f, FontStyle.Bold),
            };
            card.Controls.Add(name);
            y = name.Bottom + 2;
            var address = new Label { Text = module.Address, AutoSize = true, ForeColor = SystemColors.GrayText, Location = new Point(pad, y) };
            card.Controls.Add(address);
            y = address.Bottom + 2;
            var summary = new Label
            {
                Text = module.Summary, Location = new Point(pad, y), ForeColor = SystemColors.GrayText,
                MaximumSize = new Size(width - 2 * pad, 0), AutoSize = true,
            };
            card.Controls.Add(summary);
            y = summary.Bottom + pad;

            foreach (var function in module.Functions)
            {
                var link = new LinkLabel
                {
                    Text = "›  " + function.Title, AutoSize = true, Location = new Point(pad, y),
                    LinkBehavior = LinkBehavior.HoverUnderline, LinkColor = SystemColors.HotTrack, Tag = function,
                };
                link.LinkClicked += (_, _) => PageChosen?.Invoke(function);
                card.Controls.Add(link);
                y = link.Bottom + Font.Height / 4;
            }
            card.Height = y + pad;
            return card;
        }
    }
}
