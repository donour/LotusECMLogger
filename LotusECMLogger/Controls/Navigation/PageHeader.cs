namespace LotusECMLogger.Controls.Navigation
{
    /// <summary>
    /// The strip above a page that says where the user is: the page's icon and title, an optional trail (module or
    /// group) before it, and the page's one-line description. Dealer scan tools and tuning suites both keep such a
    /// title bar, so the user never has to read the navigation to know which function is open.
    /// </summary>
    internal sealed class PageHeader : Panel
    {
        private readonly PictureBox icon = new() { SizeMode = PictureBoxSizeMode.CenterImage };
        private readonly Label trail = new() { AutoSize = true, ForeColor = SystemColors.GrayText };
        private readonly Label title = new() { AutoSize = true };
        private readonly Label description = new() { AutoSize = true, ForeColor = SystemColors.GrayText };

        public PageHeader()
        {
            Dock = DockStyle.Top;
            Controls.AddRange([icon, trail, title, description]);
            Paint += (_, e) =>
            {
                using var pen = new Pen(SystemColors.ControlDark);
                e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            };
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            title.Font = new Font(Font.FontFamily, Font.Size * 1.35f, FontStyle.Bold);
            LayoutParts();
        }

        protected override void OnCreateControl()
        {
            base.OnCreateControl();
            OnFontChanged(EventArgs.Empty);
        }

        /// <summary>Shows <paramref name="page"/>, with <paramref name="trailText"/> (such as "Engine (ECM) ›") before its title.</summary>
        public void Show(AppPage page, string? trailText = null)
        {
            int size = Font.Height * 2;
            var old = icon.Image;
            icon.Image = page.Icon(size, SystemColors.ControlText);
            old?.Dispose();
            trail.Text = trailText ?? "";
            trail.Visible = trailText is not null;
            title.Text = page.Title;
            description.Text = page.Description;
            LayoutParts();
        }

        private void LayoutParts()
        {
            int pad = Font.Height / 2;
            int iconSize = Font.Height * 2 + pad;
            icon.SetBounds(pad, pad, iconSize, iconSize);
            int x = icon.Right + pad;
            if (trail.Visible)
            {
                trail.Location = new Point(x, pad + (title.Height - trail.Height) / 2);
                x = trail.Right + pad / 2;
            }
            title.Location = new Point(x, pad);
            description.Location = new Point(icon.Right + pad, title.Bottom);
            Height = Math.Max(icon.Bottom, description.Bottom) + pad;
        }
    }

    /// <summary>
    /// One line on whether the J2534 adapter is free, or which function holds it. Loggers and tuners keep the
    /// interface state in view at all times, because most failures start there.
    /// </summary>
    internal sealed class AdapterStatusLabel : Label
    {
        private readonly AdapterAvailability adapter;

        public AdapterStatusLabel()
        {
            AutoEllipsis = true;
            adapter = AdapterAvailability.Track(this, UpdateText);
            HandleCreated += (_, _) => UpdateText();
        }

        private void UpdateText()
        {
            Text = adapter.Blocked ? "● " + adapter.Reason : "● Adapter free";
            ForeColor = adapter.Blocked ? Color.DarkOrange : SystemColors.GrayText;
        }
    }
}
