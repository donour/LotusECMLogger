using System.Drawing.Drawing2D;

namespace LotusECMLogger.Controls.Navigation
{
    /// <summary>
    /// The main window's navigation: every page in one list down the left, under group headings, the way TunerStudio
    /// and HP Tuners' VCM Suite work. All pages are in view and one click away.
    /// </summary>
    /// <remarks>
    /// Drawn entirely by this control into a back buffer (<see cref="ControlStyles.OptimizedDoubleBuffer"/> with
    /// <see cref="ControlStyles.AllPaintingInWmPaint"/>), so nothing is erased and redrawn in two steps; an owner-drawn
    /// ListBox cannot be buffered that way and flickered. Hovering or selecting repaints only the rows that change.
    /// Fonts, brushes and icons are made once and kept until the font, the colours or the DPI change.
    /// </remarks>
    internal sealed class PageSidebar : ScrollableControl
    {
        private readonly record struct Row(AppPage? Page, string? Heading, Rectangle Bounds);

        private readonly List<(string Heading, AppPage[] Pages)> groups = [];
        private readonly Dictionary<AppPage, (Bitmap Normal, Bitmap Selected)> icons = new(ReferenceEqualityComparer.Instance);
        private Row[] rows = [];
        private int selected = -1;
        private int hover = -1;

        // Kept between paints; remade by ResetResources.
        private Font? headingFont;
        private Font? selectedFont;
        private SolidBrush? selectedFill;
        private SolidBrush? hoverFill;
        private SolidBrush? accent;

        /// <summary>Raised when the user picks a page with the mouse or the keyboard.</summary>
        public event Action<AppPage>? PageChosen;

        public PageSidebar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, false);
            BackColor = SystemColors.Window;
            ForeColor = SystemColors.ControlText;
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "Pages";
        }

        /// <summary>The page shown as current, or null.</summary>
        public AppPage? SelectedPage => selected >= 0 ? rows[selected].Page : null;

        /// <summary>Adds a heading and its pages at the end of the list.</summary>
        public void AddGroup(string heading, params AppPage[] groupPages)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(heading);
            ArgumentNullException.ThrowIfNull(groupPages);
            groups.Add((heading.ToUpperInvariant(), [.. groupPages]));
            BuildRows();
        }

        /// <summary>Marks <paramref name="page"/> as current without raising <see cref="PageChosen"/>.</summary>
        public void ShowCurrent(AppPage page)
        {
            int index = Array.FindIndex(rows, r => ReferenceEquals(r.Page, page));
            if (index >= 0) SetSelected(index, raise: false);
        }

        // ---- Layout ----

        private void BuildRows()
        {
            int line = Font.Height;
            int pageHeight = line * 19 / 10;
            var list = new List<Row>();
            int y = line / 3;
            foreach (var (heading, groupPages) in groups)
            {
                int headingHeight = list.Count == 0 ? line * 16 / 10 : line * 22 / 10;
                list.Add(new Row(null, heading, new Rectangle(0, y, 0, headingHeight)));
                y += headingHeight;
                foreach (var page in groupPages)
                {
                    list.Add(new Row(page, null, new Rectangle(0, y, 0, pageHeight)));
                    y += pageHeight;
                }
            }
            var current = SelectedPage;
            rows = [.. list];
            selected = current is null ? -1 : Array.FindIndex(rows, r => ReferenceEquals(r.Page, current));
            hover = -1;
            AutoScrollMinSize = new Size(0, y + line / 2);
            Invalidate();
        }

        /// <summary>A row's rectangle in client coordinates, its width filled in and the scroll offset applied.</summary>
        private Rectangle RowBounds(int index)
        {
            var b = rows[index].Bounds;
            return new Rectangle(0, b.Y + AutoScrollPosition.Y, ClientSize.Width, b.Height);
        }

        private int RowAt(Point client)
        {
            int y = client.Y - AutoScrollPosition.Y;
            for (int i = 0; i < rows.Length; i++)
                if (y >= rows[i].Bounds.Top && y < rows[i].Bounds.Bottom) return i;
            return -1;
        }

        // ---- Painting ----

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            EnsureResources();
            for (int i = 0; i < rows.Length; i++)
            {
                var bounds = RowBounds(i);
                if (!bounds.IntersectsWith(e.ClipRectangle)) continue;
                if (rows[i].Heading is { } heading) DrawHeading(g, heading, bounds);
                else DrawPage(g, rows[i].Page!, bounds, i == selected, i == hover && i != selected);
            }
        }

        private void DrawHeading(Graphics g, string heading, Rectangle bounds)
        {
            int line = Font.Height;
            var text = new Rectangle(bounds.X + line, bounds.Y, Math.Max(0, bounds.Width - line), bounds.Height - line / 5);
            TextRenderer.DrawText(g, heading, headingFont, text, SystemColors.GrayText,
                TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix);
        }

        private void DrawPage(Graphics g, AppPage page, Rectangle bounds, bool isSelected, bool isHover)
        {
            int line = Font.Height;
            var pill = Rectangle.Inflate(bounds, -line / 3, -Math.Max(1, line / 10));
            if (isSelected || isHover)
            {
                var previous = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = Rounded(pill, line / 3)) g.FillPath(isSelected ? selectedFill! : hoverFill!, path);
                g.SmoothingMode = previous;
            }
            if (isSelected)
                g.FillRectangle(accent!, pill.X, pill.Y + pill.Height / 4, Math.Max(3, line / 7), pill.Height / 2);

            var (normal, current) = Icons(page);
            var icon = isSelected ? current : normal;
            int iconX = pill.X + line * 2 / 3;
            g.DrawImageUnscaled(icon, iconX, pill.Y + (pill.Height - icon.Height) / 2);

            var text = new Rectangle(iconX + icon.Width + line / 2, pill.Y, Math.Max(0, pill.Right - iconX - icon.Width - line), pill.Height);
            TextRenderer.DrawText(g, page.Title, isSelected ? selectedFont : Font, text,
                isSelected ? SystemColors.Highlight : ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix);

            if (isSelected && Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, pill);
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = Math.Max(2, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private (Bitmap Normal, Bitmap Selected) Icons(AppPage page)
        {
            if (!icons.TryGetValue(page, out var pair))
            {
                int size = Font.Height * 11 / 10;
                pair = (page.Icon(size, ForeColor), page.Icon(size, SystemColors.Highlight));
                icons[page] = pair;
            }
            return pair;
        }

        private void EnsureResources()
        {
            headingFont ??= new Font(Font.FontFamily, Font.Size * 0.82f, FontStyle.Bold);
            selectedFont ??= new Font(Font, FontStyle.Bold);
            selectedFill ??= new SolidBrush(Color.FromArgb(48, SystemColors.Highlight));
            hoverFill ??= new SolidBrush(Color.FromArgb(20, SystemColors.Highlight));
            accent ??= new SolidBrush(SystemColors.Highlight);
        }

        private void ResetResources()
        {
            headingFont?.Dispose(); headingFont = null;
            selectedFont?.Dispose(); selectedFont = null;
            selectedFill?.Dispose(); selectedFill = null;
            hoverFill?.Dispose(); hoverFill = null;
            accent?.Dispose(); accent = null;
            foreach (var (normal, current) in icons.Values) { normal.Dispose(); current.Dispose(); }
            icons.Clear();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            ResetResources();
            BuildRows();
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
            BuildRows();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ResetResources();
            base.Dispose(disposing);
        }

        // ---- Selection, mouse and keyboard ----

        private void SetSelected(int index, bool raise)
        {
            if (index < 0 || index >= rows.Length || rows[index].Page is not { } page) return;
            if (index != selected)
            {
                InvalidateRow(selected);
                selected = index;
                InvalidateRow(selected);
                ScrollIntoView(index);
                AccessibilityNotifyClients(AccessibleEvents.Selection, index);
                AccessibilityNotifyClients(AccessibleEvents.Focus, index);
            }
            if (raise) PageChosen?.Invoke(page);
        }

        private void InvalidateRow(int index)
        {
            if (index >= 0 && index < rows.Length) Invalidate(RowBounds(index));
        }

        private void ScrollIntoView(int index)
        {
            var b = RowBounds(index);
            if (b.Top < 0 || b.Bottom > ClientSize.Height)
                AutoScrollPosition = new Point(0, Math.Max(0, rows[index].Bounds.Top - Font.Height));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int index = RowAt(e.Location);
            if (index >= 0 && rows[index].Page is null) index = -1;
            if (index == hover) return;
            InvalidateRow(hover);
            hover = index;
            InvalidateRow(hover);
            Cursor = hover >= 0 ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            InvalidateRow(hover);
            hover = -1;
            Cursor = Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            SetSelected(RowAt(e.Location), raise: true);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); InvalidateRow(selected); }

        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); InvalidateRow(selected); }

        protected override bool IsInputKey(Keys keyData) =>
            (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int target = e.KeyCode switch
            {
                Keys.Up => NextPage(selected, -1),
                Keys.Down => NextPage(selected, +1),
                Keys.Home => NextPage(-1, +1),
                Keys.End => NextPage(rows.Length, -1),
                _ => -1,
            };
            if (target < 0) return;
            e.Handled = true;
            SetSelected(target, raise: true);
        }

        /// <summary>The next page row from <paramref name="from"/> in <paramref name="step"/>'s direction, or -1.</summary>
        private int NextPage(int from, int step)
        {
            for (int i = from + step; i >= 0 && i < rows.Length; i += step)
                if (rows[i].Page is not null) return i;
            return -1;
        }

        // ---- Accessibility: the list and its pages, for screen readers and UI automation ----

        protected override AccessibleObject CreateAccessibilityInstance() => new SidebarAccessible(this);

        private sealed class SidebarAccessible(PageSidebar owner) : ControlAccessibleObject(owner)
        {
            public override AccessibleRole Role => AccessibleRole.List;
            public override int GetChildCount() => owner.rows.Length;
            public override AccessibleObject? GetChild(int index) =>
                index >= 0 && index < owner.rows.Length ? new RowAccessible(owner, this, index) : null;
            public override AccessibleObject? GetSelected() => owner.selected >= 0 ? GetChild(owner.selected) : null;
            public override AccessibleObject? GetFocused() => owner.Focused ? GetSelected() : null;
        }

        private sealed class RowAccessible(PageSidebar owner, AccessibleObject list, int index) : AccessibleObject
        {
            private Row Row => owner.rows[index];
            public override AccessibleObject Parent => list;
            public override string? Name => Row.Page?.Title ?? Row.Heading;
            public override string? Description => Row.Page?.Description;
            public override AccessibleRole Role => Row.Page is null ? AccessibleRole.StaticText : AccessibleRole.ListItem;
            public override Rectangle Bounds => owner.RectangleToScreen(owner.RowBounds(index));
            public override string? DefaultAction => Row.Page is null ? null : "Open";

            public override AccessibleStates State
            {
                get
                {
                    if (Row.Page is null) return AccessibleStates.ReadOnly;
                    var state = AccessibleStates.Selectable | AccessibleStates.Focusable;
                    if (index == owner.selected) state |= AccessibleStates.Selected | (owner.Focused ? AccessibleStates.Focused : 0);
                    return state;
                }
            }

            public override void DoDefaultAction() => owner.SetSelected(index, raise: true);
            public override void Select(AccessibleSelection flags)
            {
                if ((flags & (AccessibleSelection.TakeSelection | AccessibleSelection.AddSelection)) != 0)
                    owner.SetSelected(index, raise: true);
            }
        }
    }
}
