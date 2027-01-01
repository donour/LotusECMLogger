namespace LotusECMLogger.Controls.Navigation
{
    /// <summary>
    /// One place in the app: a page of the main window, or one sub-page of a page that keeps its own tabs (the ABS
    /// pages, the Live Tuning pages). Navigation designs arrange these; none of them builds or owns the page's content.
    /// </summary>
    /// <param name="Key">Stable name used by <c>MainWindow.ShowPage</c> and the tests.</param>
    /// <param name="Title">What the user sees.</param>
    /// <param name="Icon">Draws the page's icon at a size and colour.</param>
    /// <param name="Page">The main window's page that holds the content.</param>
    /// <param name="SubTabs">The page's own tabs, when this entry is one of them.</param>
    /// <param name="SubPageName">The <see cref="TabPage.Name"/> to select in <paramref name="SubTabs"/>.</param>
    internal sealed record AppPage(string Key, string Title, Func<int, Color, Bitmap> Icon, TabPage Page,
        TabControl? SubTabs = null, string? SubPageName = null)
    {
        /// <summary>One line on what the page is for, shown by designs with room for it.</summary>
        public string Description { get; init; } = "";

        /// <summary>Selects this page, and its sub-page when it has one, in the main window's page host.</summary>
        public void Select(TabControl host)
        {
            if (host.TabPages.Contains(Page)) host.SelectedTab = Page;
            if (SubTabs is not null && SubPageName is not null && SubTabs.TabPages[SubPageName] is { } sub)
                SubTabs.SelectedTab = sub;
        }

        /// <summary>True when <paramref name="host"/> is showing this page (and its sub-page, if it names one).</summary>
        public bool IsShowing(TabControl host) =>
            host.SelectedTab == Page &&
            (SubTabs is null || SubPageName is null || SubTabs.SelectedTab?.Name == SubPageName);
    }

    /// <summary>Helpers for the main window's <see cref="TabControl"/>s once a design draws its own navigation.</summary>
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
        }

        /// <summary>Finds a tab control inside a page by its name (the ABS and Live Tuning controls keep theirs private).</summary>
        public static TabControl? Find(Control root, string name) =>
            root.Controls.Find(name, searchAllChildren: true).OfType<TabControl>().FirstOrDefault();

        /// <summary>A page's tab text without the doubled ampersands WinForms needs to show one.</summary>
        public static string PlainText(TabPage page) => page.Text.Replace("&&", "&");
    }
}
