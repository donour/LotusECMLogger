namespace LotusECMLogger.Controls.Navigation
{
    /// <summary>
    /// The strip above a page that says which page is open: its icon, its title and its one-line description. Dealer
    /// scan tools and tuning suites both keep such a title bar, so the user never has to read the navigation to know
    /// where they are.
    /// </summary>
    /// <remarks>
    /// One line high, so it costs about what the row of tabs it replaces did. Drawn by the control itself into a back
    /// buffer, with no child controls, so changing page repaints it once without flicker. The fonts and the current
    /// icon are kept until the font, the colours, the DPI or the page change.
    /// </remarks>
    internal sealed class PageHeader : Control
    {
        private AppPage? page;
        private Bitmap? icon;
        private Font? titleFont;

        public PageHeader()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Dock = DockStyle.Top;
            AccessibleRole = AccessibleRole.TitleBar;
            Height = HeaderHeight;
        }

        private int HeaderHeight => Font.Height * 21 / 10;

        /// <summary>Shows <paramref name="shown"/>; does nothing if it is already shown.</summary>
        public void Show(AppPage shown)
        {
            ArgumentNullException.ThrowIfNull(shown);
            if (ReferenceEquals(page, shown)) return;
            page = shown;
            icon?.Dispose();
            icon = null;
            AccessibleName = shown.Title;
            AccessibleDescription = shown.Description;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.DrawLine(SystemPens.ControlDark, 0, Height - 1, Width, Height - 1);
            if (page is null) return;

            int line = Font.Height, pad = line / 2;
            icon ??= page.Icon(line * 14 / 10, ForeColor);
            titleFont ??= new Font(Font.FontFamily, Font.Size * 1.15f, FontStyle.Bold);
            g.DrawImageUnscaled(icon, pad, (Height - icon.Height) / 2);

            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            int x = pad + icon.Width + pad / 2;
            var row = new Rectangle(x, 0, Math.Max(0, Width - x - pad), Height - 1);
            var titleSize = TextRenderer.MeasureText(g, page.Title, titleFont, row.Size, flags);
            TextRenderer.DrawText(g, page.Title, titleFont, row, ForeColor, flags);
            var rest = new Rectangle(x + titleSize.Width + pad, 0, Math.Max(0, row.Right - x - titleSize.Width - pad), Height - 1);
            if (rest.Width > line) TextRenderer.DrawText(g, page.Description, Font, rest, SystemColors.GrayText, flags);
        }

        private void ResetResources()
        {
            icon?.Dispose(); icon = null;
            titleFont?.Dispose(); titleFont = null;
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            ResetResources();
            Height = HeaderHeight;
            Invalidate();
        }

        protected override void OnSystemColorsChanged(EventArgs e)
        {
            base.OnSystemColorsChanged(e);
            ResetResources();
            Invalidate();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            ResetResources();
            Height = HeaderHeight;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ResetResources();
            base.Dispose(disposing);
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
            UseMnemonic = false;
            adapter = AdapterAvailability.Track(this, UpdateText);
            UpdateText();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateText();
        }

        // Called on the UI thread, by AdapterAvailability only when the adapter's state changes.
        private void UpdateText()
        {
            string text = adapter.Blocked ? "\u25CF " + adapter.Reason : "\u25CF Adapter free";
            if (Text != text) Text = text;
            ForeColor = adapter.Blocked ? Color.DarkOrange : SystemColors.GrayText;
        }
    }
}
