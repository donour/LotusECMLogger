using static LotusECMLogger.Tests.UiTestHost;

namespace LotusECMLogger.Tests;

/// <summary>
/// Saves pictures of the main window on a few pages, to compare navigation designs without running the app. It does
/// nothing unless LOTUS_DESIGN_SHOTS names a folder (CI sets it and uploads the pictures). Nothing here talks to an
/// adapter.
/// </summary>
public class DesignScreenshotTests
{
    private static readonly string[] Shots =
        ["vehicleInfo", "highSpeedLog", "obdLogger", "dtc", "abs.liveState", "tuning.calibration", "canMonitor"];

    [Fact]
    public void SaveDesignScreenshots()
    {
        string? folder = Environment.GetEnvironmentVariable("LOTUS_DESIGN_SHOTS");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);

        RunInMessageLoop(async _ =>
        {
            using var window = new MainWindow
            {
                StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false,
                Size = new Size(1280, 860),
            };
            window.Show();
            await Task.Delay(300);
            Save(window, folder, "00-start");

            int n = 1;
            foreach (string key in Shots)
            {
                if (!window.Pages.ContainsKey(key)) continue;
                window.ShowPage(key);
                await Task.Delay(300);
                Save(window, folder, $"{n++:00}-{key}");
            }
        });
    }

    private static void Save(Form window, string folder, string name)
    {
        using var bitmap = new Bitmap(window.Width, window.Height);
        window.DrawToBitmap(bitmap, new Rectangle(Point.Empty, window.Size));
        bitmap.Save(Path.Combine(folder, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
    }
}
