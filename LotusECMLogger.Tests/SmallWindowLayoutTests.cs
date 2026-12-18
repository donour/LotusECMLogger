using LotusECMLogger.Controls;
using static LotusECMLogger.Tests.UiTestHost;

namespace LotusECMLogger.Tests;

/// <summary>
/// The pages with the most controls, in the main window at its default and its smallest size: everything must be in
/// view or reachable by scrolling. The ABS Stop button, the Live Tuning pages and the request list were once cut off.
/// Nothing here talks to an adapter.
/// </summary>
public class SmallWindowLayoutTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CrowdedPagesStayUsable(bool smallest) => RunInMessageLoop(async _ =>
    {
        using var window = new MainWindow
        {
            StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false,
        };
        window.Show();
        if (smallest) window.Size = window.MinimumSize;
        var main = Named<TabControl>(window, "mainTabControl");

        // ABS: the Stop button is wholly in view, beside Run.
        main.SelectedTab = main.TabPages["absTab"];
        var absTabs = Named<TabControl>(window, "absTabs");
        absTabs.SelectedTab = absTabs.TabPages["actuationTab"];
        await Task.Delay(50);
        var stop = Named<Button>(window, "stopRoutineButton");
        Assert.True(stop.Parent!.ClientRectangle.Contains(stop.Bounds), $"Stop {stop.Bounds} in {stop.Parent.ClientRectangle}");

        // Live Tuning: every page keeps a usable height, and the Traffic page opens (its splitter used to throw).
        main.SelectedTab = main.TabPages["ccpTab"];
        var ccp = main.SelectedTab!;
        var ccpTabs = Named<TabControl>(ccp, "subTabs");
        int line = window.Font.Height;
        foreach (TabPage page in ccpTabs.TabPages)
        {
            ccpTabs.SelectedTab = page;
            await Task.Delay(50);
            Assert.True(page.Height >= 10 * line, $"{page.Name} is {page.Height} px, {page.Height / line} lines");
        }
        ccpTabs.SelectedTab = ccpTabs.TabPages["memoryPage"];
        await Task.Delay(50);
        Assert.True(Named<TextBox>(ccp, "hexTextBox").Height >= 4 * line);
        // The connection details show unless the window is too short for them, and come back when it grows.
        Assert.Equal(!smallest, Named<ListView>(ccp, "infoListView").Visible);
        window.Size = new Size(window.MinimumSize.Width, 2 * window.MinimumSize.Height);
        await Task.Delay(50);
        Assert.True(Named<ListView>(ccp, "infoListView").Visible);
        Assert.True(Named<TextBox>(ccp, "logTextBox").Visible);
        if (smallest) window.Size = window.MinimumSize;

        // Logging Config: the request list keeps room for its header and four rows; a small window scrolls to it.
        main.SelectedTab = main.TabPages["loggingTab"];
        var modes = Named<TabControl>(window, "loggingModesTabControl");
        modes.SelectedTab = modes.TabPages["obdLoggingTab"];
        var obd = Named<TabControl>(window, "obdLoggingTabControl");
        obd.SelectedTab = obd.TabPages["configEditorTab"];
        await Task.Delay(50);
        var requests = Named<DataGridView>(window, "requestsDataGridView");
        Assert.True(requests.Height >= requests.ColumnHeadersHeight + 4 * requests.RowTemplate.Height, $"{requests.Height} px");
        var editor = Named<UserControl>(window, "loggingConfigEditorControl");
        Assert.Equal(smallest, editor.VerticalScroll.Visible);
    });

    private static T Named<T>(Control root, string name) where T : Control =>
        root.Controls.Find(name, searchAllChildren: true).OfType<T>().Single();
}
