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
        private readonly Label description = new() { ForeColor = SystemColors.GrayText };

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
            title.Font = new Font(Font.FontFamily, Font.Size * 1.15f, FontStyle.Bold);
            LayoutParts();
        }

        protected override void OnCreateControl()
        {
            base.OnCreateControl();
            OnFontChanged(EventArgs.Empty);
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutParts();
        }

        /// <summary>Shows <paramref name="page"/>, with <paramref name="trailText"/> (such as "Engine (ECM) ›") before its title.</summary>
        public void Show(AppPage page, string? trailText = null)
        {
            int size = (int)(Font.Height * 1.2);
            var old = icon.Image;
            icon.Image = page.Icon(size, SystemColors.ControlText);
            old?.Dispose();
            trail.Text = trailText ?? "";
            trail.Visible = trailText is not null;
            title.Text = page.Title;
            description.Text = page.Description;
            LayoutParts();
        }

        // One line, so the header costs about what the row of tabs it replaces did: icon, trail, title, then the
        // description in grey for as far as it fits.
        private void LayoutParts()
        {
            int pad = Font.Height / 2;
            Height = (int)(Font.Height * 2.1);
            int middle = (Height - 1) / 2;
            int iconSize = (int)(Font.Height * 1.4);
            icon.SetBounds(pad, middle - iconSize / 2, iconSize, iconSize);
            int x = icon.Right + pad / 2;
            if (trail.Visible)
            {
                trail.Location = new Point(x, middle - trail.Height / 2);
                x = trail.Right + pad / 3;
            }
            title.Location = new Point(x, middle - title.Height / 2);
            description.AutoSize = false;
            description.AutoEllipsis = true;
            description.SetBounds(title.Right + pad, middle - Font.Height / 2 - 1, Math.Max(0, Width - title.Right - 2 * pad), Font.Height + 2);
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
