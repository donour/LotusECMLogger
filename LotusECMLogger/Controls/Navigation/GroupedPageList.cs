using System.Drawing.Drawing2D;

namespace LotusECMLogger.Controls.Navigation
{
    /// <summary>
    /// A vertical list of pages under group headings, the navigator of TunerStudio, HP Tuners' VCM Suite and most
    /// modern desktop tools: every page is one click away and in view, with no rows of tabs to scan. Headings cannot
    /// be selected; the arrow keys step over them.
    /// </summary>
    internal sealed class GroupedPageList : ListBox
    {
        private sealed record Heading(string Text);

        private readonly Dictionary<AppPage, (Bitmap Normal, Bitmap Selected)> icons = [];
        private int hoverIndex = -1;
        private int lastIndex = -1;
        private bool showing;

        /// <summary>Raised when the user picks a page.</summary>
        public event Action<AppPage>? PageChosen;

        public GroupedPageList()
        {
            DrawMode = DrawMode.OwnerDrawVariable;
            BorderStyle = BorderStyle.None;
            IntegralHeight = false;
            DoubleBuffered = true;
            BackColor = SystemColors.Window;
        }

        public void AddGroup(string heading, params AppPage[] groupPages)
        {
            Items.Add(new Heading(heading.ToUpperInvariant()));
            foreach (var page in groupPages) Items.Add(page);
        }

        /// <summary>Marks <paramref name="page"/> (or the page that holds it) as current without raising <see cref="PageChosen"/>.</summary>
        public void ShowCurrent(AppPage page)
        {
            int index = Items.IndexOf(page);
            if (index < 0)
                index = Items.Cast<object>().ToList().FindIndex(i => i is AppPage p && p.Page == page.Page && p.SubTabs is null);
            if (index < 0 || index == SelectedIndex) return;
            showing = true;
            try { SelectedIndex = index; }
            finally { showing = false; }
        }

        protected override void OnMeasureItem(MeasureItemEventArgs e)
        {
            base.OnMeasureItem(e);
            bool heading = e.Index >= 0 && Items[e.Index] is Heading;
            e.ItemHeight = heading ? (int)(Font.Height * (e.Index == 0 ? 1.6 : 2.2)) : (int)(Font.Height * 1.9);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = e.Bounds;
            using (var back = new SolidBrush(BackColor)) g.FillRectangle(back, bounds);

            if (Items[e.Index] is Heading heading)
            {
                using var small = new Font(Font.FontFamily, Font.Size * 0.82f, FontStyle.Bold);
                var textRect = new Rectangle(bounds.X + Font.Height, bounds.Y, bounds.Width - Font.Height, bounds.Height - Font.Height / 5);
                TextRenderer.DrawText(g, heading.Text, small, textRect, SystemColors.GrayText,
                    TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.SingleLine);
                return;
            }

            var page = (AppPage)Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            bool hover = e.Index == hoverIndex && !selected;
            int inset = Font.Height / 3;
            var pill = Rectangle.Inflate(bounds, -inset, -Font.Height / 10);
            if (selected || hover)
            {
                using var fill = new SolidBrush(Color.FromArgb(selected ? 48 : 20, SystemColors.Highlight));
                using var path = Rounded(pill, Font.Height / 3);
                g.FillPath(fill, path);
            }
            if (selected)
            {
                using var accent = new SolidBrush(SystemColors.Highlight);
                g.FillRectangle(accent, pill.X, pill.Y + pill.Height / 4, Math.Max(3, Font.Height / 7), pill.Height / 2);
            }

            var (normal, current) = Icons(page);
            var icon = selected ? current : normal;
            int iconX = pill.X + Font.Height * 2 / 3;
            g.DrawImage(icon, iconX, pill.Y + (pill.Height - icon.Height) / 2);

            using var font = new Font(Font, selected ? FontStyle.Bold : FontStyle.Regular);
            var text = new Rectangle(iconX + icon.Width + Font.Height / 2, pill.Y, pill.Right - iconX - icon.Width, pill.Height);
            TextRenderer.DrawText(g, page.Title, font, text, selected ? SystemColors.Highlight : ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            int index = SelectedIndex;
            if (index >= 0 && Items[index] is Heading)
            {
                // Step over the heading in the direction the selection was moving.
                int step = index > lastIndex ? 1 : -1;
                int next = index + step;
                if (next < 0 || next >= Items.Count || Items[next] is Heading) next = index - step;
                SelectedIndex = next >= 0 && next < Items.Count ? next : lastIndex;
                return;
            }
            lastIndex = index;
            base.OnSelectedIndexChanged(e);
            Invalidate();
            if (!showing && index >= 0 && Items[index] is AppPage page) PageChosen?.Invoke(page);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int index = IndexFromPoint(e.Location);
            if (index == hoverIndex) return;
            hoverIndex = index;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverIndex = -1;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                foreach (var (normal, current) in icons.Values) { normal.Dispose(); current.Dispose(); }
            base.Dispose(disposing);
        }

        private (Bitmap, Bitmap) Icons(AppPage page)
        {
            if (!icons.TryGetValue(page, out var pair))
            {
                int size = (int)(Font.Height * 1.1);
                pair = (page.Icon(size, SystemColors.ControlText), page.Icon(size, SystemColors.Highlight));
                icons[page] = pair;
            }
            return pair;
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
