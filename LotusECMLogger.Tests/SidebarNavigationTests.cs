using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using LotusECMLogger.Controls.Navigation;
using static LotusECMLogger.Tests.UiTestHost;

namespace LotusECMLogger.Tests;

/// <summary>
/// The main window's sidebar: it follows the open page however it was opened, moves by keyboard and by screen reader,
/// and drawing it over and over holds on to no GDI or USER objects. Nothing here talks to an adapter.
/// </summary>
public class SidebarNavigationTests
{
    [Fact]
    public void SidebarAndHeaderFollowTheOpenPage() => RunInMessageLoop(async _ =>
    {
        using var window = OffScreenWindow();
        window.Show();
        await Task.Delay(50);
        var sidebar = Named<PageSidebar>(window, "sidebar");
        var header = Named<PageHeader>(window, "pageHeader");
        var tabs = Named<TabControl>(window, "mainTabControl");

        Assert.Same(window.Pages["vehicleInfo"], sidebar.SelectedPage);
        Assert.Equal("Vehicle Information", header.AccessibleName);

        // Opened from code, as the tests and other pages do.
        window.ShowPage("abs.actuation");
        Assert.Same(window.Pages["abs"], sidebar.SelectedPage);
        Assert.Equal("ABS / ESP", header.AccessibleName);

        // Opened by the tab control itself, as Ctrl+Tab does with the tabs hidden.
        tabs.SelectedTab = window.Pages["canMonitor"].Page;
        Assert.Same(window.Pages["canMonitor"], sidebar.SelectedPage);
        Assert.Equal("CAN Monitor", header.AccessibleName);
    });

    [Fact]
    public void KeyboardStepsOverHeadingsAndOpensPages() => RunInMessageLoop(async _ =>
    {
        using var window = OffScreenWindow();
        window.Show();
        await Task.Delay(50);
        var sidebar = Named<PageSidebar>(window, "sidebar");
        var tabs = Named<TabControl>(window, "mainTabControl");

        // Vehicle: Vehicle Information, Performance History, ECU Coding; then the Diagnostics heading.
        Press(sidebar, Keys.Down);
        Press(sidebar, Keys.Down);
        Assert.Same(window.Pages["ecuCoding"], sidebar.SelectedPage);
        Press(sidebar, Keys.Down);
        Assert.Same(window.Pages["dtc"], sidebar.SelectedPage);
        Assert.Same(window.Pages["dtc"].Page, tabs.SelectedTab);
        Press(sidebar, Keys.Up);
        Assert.Same(window.Pages["ecuCoding"], sidebar.SelectedPage);

        Press(sidebar, Keys.End);
        Assert.Same(window.Pages["canMonitor"], sidebar.SelectedPage);
        Press(sidebar, Keys.Down); // Past the end: stays.
        Assert.Same(window.Pages["canMonitor"], sidebar.SelectedPage);
        Press(sidebar, Keys.Home);
        Assert.Same(window.Pages["vehicleInfo"], sidebar.SelectedPage);
        Assert.Same(window.Pages["vehicleInfo"].Page, tabs.SelectedTab);
    });

    [Fact]
    public void ScreenReadersSeeTheListAndCanOpenAPage() => RunInMessageLoop(async _ =>
    {
        using var window = OffScreenWindow();
        window.Show();
        await Task.Delay(50);
        var sidebar = Named<PageSidebar>(window, "sidebar");
        var list = sidebar.AccessibilityObject;

        Assert.Equal(AccessibleRole.List, list.Role);
        var items = Enumerable.Range(0, list.GetChildCount()).Select(i => list.GetChild(i)!).ToList();
        Assert.Equal(16, items.Count); // Four headings and twelve pages.
        Assert.Equal(12, items.Count(i => i.Role == AccessibleRole.ListItem));
        var logger = items.Single(i => i.Name == "OBD-II Logger");
        logger.DoDefaultAction();
        Assert.Same(window.Pages["obdLogger"], sidebar.SelectedPage);
        Assert.True(logger.State.HasFlag(AccessibleStates.Selected));
    });

    [Fact]
    public void DrawingAndNavigatingKeepNoHandles() => RunInMessageLoop(async _ =>
    {
        using var window = OffScreenWindow();
        window.Show();
        await Task.Delay(50);
        var sidebar = Named<PageSidebar>(window, "sidebar");
        var header = Named<PageHeader>(window, "pageHeader");
        string[] keys = ["vehicleInfo", "dtc", "highSpeedLog", "liveTuning", "abs", "canMonitor"];

        void Round()
        {
            foreach (string key in keys)
            {
                window.ShowPage(key);
                Draw(sidebar);
                Draw(header);
            }
        }

        // Warm up: the first round makes the fonts, brushes and icons that are kept.
        Round();
        await Task.Delay(20);
        (uint gdi, uint user) before = Handles();
        for (int i = 0; i < 50; i++) Round();
        await Task.Delay(20);
        (uint gdi, uint user) after = Handles();

        // 300 page changes, each drawing both controls: a leak of one object per draw would show as hundreds.
        Assert.True(after.gdi <= before.gdi + 10, $"GDI objects went from {before.gdi} to {after.gdi}");
        Assert.True(after.user <= before.user + 10, $"USER objects went from {before.user} to {after.user}");
    });

    private static MainWindow OffScreenWindow() => new()
    {
        StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false,
    };

    private static void Draw(Control control)
    {
        using var bitmap = new Bitmap(Math.Max(1, control.Width), Math.Max(1, control.Height));
        control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
    }

    private static readonly MethodInfo OnKeyDown =
        typeof(Control).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static void Press(Control control, Keys key) => OnKeyDown.Invoke(control, [new KeyEventArgs(key)]);

    private static (uint Gdi, uint User) Handles()
    {
        using var process = Process.GetCurrentProcess();
        return (GetGuiResources(process.Handle, 0), GetGuiResources(process.Handle, 1));
    }

    // DllImport rather than LibraryImport, which would need the project to allow unsafe code.
    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);

    private static T Named<T>(Control root, string name) where T : Control =>
        root.Controls.Find(name, searchAllChildren: true).OfType<T>().Single();
}
