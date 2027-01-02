namespace LotusECMLogger.Controls.Navigation
{
    /// <summary>
    /// One place in the app: a page of the main window, or one sub-page of a page that keeps its own tabs (the ABS
    /// pages, the Live Tuning pages). The sidebar lists the pages; neither it nor this record owns the page's content.
    /// </summary>
    /// <param name="Key">Stable name used by <c>MainWindow.ShowPage</c> and the tests.</param>
    /// <param name="Title">What the user sees.</param>
    /// <param name="Icon">Draws the page's icon at a size and colour.</param>
    /// <param name="Page">The main window's page that holds the content.</param>
    /// <param name="SubTabs">The page's own tabs, when this entry is one of them.</param>
    /// <param name="SubPageName">The <see cref="TabPage.Name"/> to select in <paramref name="SubTabs"/>.</param>
    /// <remarks>A class, not a record: two entries are the same page only if they are the same object.</remarks>
    internal sealed class AppPage(string Key, string Title, Func<int, Color, Bitmap> Icon, TabPage Page,
        TabControl? SubTabs = null, string? SubPageName = null)
    {
        public string Key { get; } = Key;
        public string Title { get; } = Title;
        public Func<int, Color, Bitmap> Icon { get; } = Icon ?? throw new ArgumentNullException(nameof(Icon));
        public TabPage Page { get; } = Page ?? throw new ArgumentNullException(nameof(Page));
        public TabControl? SubTabs { get; } = SubTabs;
        public string? SubPageName { get; } = SubPageName;

        /// <summary>One line on what the page is for, shown in the page header.</summary>
        public string Description { get; init; } = "";

        /// <summary>Selects this page, and its sub-page when it has one, in the main window's page host.</summary>
        public void Select(TabControl host)
        {
            ArgumentNullException.ThrowIfNull(host);
            if (host.TabPages.Contains(Page)) host.SelectedTab = Page;
            if (SubTabs is not null && SubPageName is not null && SubTabs.TabPages[SubPageName] is { } sub)
                SubTabs.SelectedTab = sub;
        }
    }

    /// <summary>Helpers for the main window's <see cref="TabControl"/>s now the sidebar does the navigating.</summary>
    internal static class TabHeaders
    {
        /// <summary>
        /// Hides a tab control's row of tabs and keeps its pages, so page selection, lazy layout and the tests that
        /// select pages by name keep working while something else does the navigating.
        /// </summary>
        public static void Hide(TabControl tabs)
        {
            tabs.Multiline = false;
            tabs.Appearance = TabAppearance.FlatButtons;
            tabs.SizeMode = TabSizeMode.Fixed;
            tabs.ItemSize = new Size(0, 1);
            // With no tabs to see, the control itself should not take focus (its arrow keys would turn pages unseen).
            tabs.TabStop = false;
        }

        /// <summary>Finds a tab control inside a page by its name (the ABS and Live Tuning controls keep theirs private).</summary>
        public static TabControl? Find(Control root, string name) =>
            root.Controls.Find(name, searchAllChildren: true).OfType<TabControl>().FirstOrDefault();
    }
}
