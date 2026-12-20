using System.Diagnostics;
using LotusECMLogger.Controls;
using LotusECMLogger.Services;
using LotusECMLogger.Services.Broker;
using LotusECMLogger.Tests.Fakes;
using SAE.J2534;
using static LotusECMLogger.Tests.UiTestHost;

namespace LotusECMLogger.Tests
{
    /// <summary>
    /// How the OBD-II Logging tab takes the logger's callbacks: they must never make the logger thread wait for the UI
    /// thread, because stopping a run makes the UI thread wait for the logger thread.
    /// </summary>
    public sealed class ObdLoggerControlTests : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "LotusECMLogger.Tests", Guid.NewGuid().ToString("N"));
        private readonly FakeJ2534Backend _adapter = new();
        private readonly J2534Broker _broker;
        private readonly List<string> _messages = [];

        public ObdLoggerControlTests()
        {
            Directory.CreateDirectory(_directory);
            _broker = new J2534Broker(_adapter);
        }

        public void Dispose()
        {
            _broker.Dispose();
            try { Directory.Delete(_directory, recursive: true); }
            catch (IOException) { /* a CSV still open on a failed test; the temp folder is cleaned eventually */ }
        }

        private OBDLoggerControl AddControl(Form form)
        {
            var control = new OBDLoggerControl(_broker)
            {
                Notify = (text, _, _) => _messages.Add(text),
                NextLogPath = () => Path.Combine(_directory, $"{Guid.NewGuid():N}.csv"),
            };
            form.Controls.Add(control);
            return control;
        }

        private static Button Named(Control root, string name) =>
            root.Controls.Find(name, true).OfType<Button>().Single();

        private void Unplug() =>
            _adapter.Channels[^1].ReadError = new J2534AdapterException(ResultCode.DEVICE_NOT_CONNECTED, "unplugged");

        [Fact]
        public void ALoggerError_StopsTheRunWithoutWaitingOutTheJoinTimeout() => RunInMessageLoop(async form =>
        {
            var control = AddControl(form);
            Named(control, "startLoggerButton").PerformClick();
            Assert.True(control.IsLogging, string.Join("; ", _messages));

            var elapsed = Stopwatch.StartNew();
            Unplug();
            await WaitUntil(() => _messages.Count > 0);

            // The logger thread's join timeout is 2 s, which the UI used to sit out on every error.
            Assert.InRange(elapsed.ElapsedMilliseconds, 0, 1500);
            Assert.Contains("unplugged", Assert.Single(_messages));
            Assert.False(control.IsLogging);
            Assert.True(Named(control, "startLoggerButton").Enabled);
            Assert.Empty(_broker.State.Leases);
        });

        [Fact]
        public void AnErrorStillQueuedWhenItsRunIsStopped_DoesNotStopTheNextRun() => RunInMessageLoop(async form =>
        {
            var control = AddControl(form);
            Named(control, "startLoggerButton").PerformClick();
            Unplug();

            // Block the UI thread, not await: the error is now raised but cannot have been handled.
            Thread.Sleep(300);
            Named(control, "stopLoggerButton").PerformClick();
            Named(control, "startLoggerButton").PerformClick();
            await Task.Delay(300);

            Assert.Empty(_messages);
            Assert.True(control.IsLogging);
            Assert.Equal(J2534LoggingService.LeaseHolder, _broker.State.Blocking?.Holder);
            control.StopLogger();
            Assert.Empty(_broker.State.Leases);
        });

        [Fact]
        public void RowsDroppedByAStalledDisk_AreShownUntilTheNextRun() => RunInMessageLoop(async form =>
        {
            // The accelerator pedal request of the preset the tab selects by default.
            _adapter.Reply(ECUDefinition.ECM, [0x22, 0x02, 0x46], [0x62, 0x02, 0x46, 0x02, 0x00]);
            using var sink = new StallingSink();
            var control = AddControl(form);
            control.WrapSink = inner => { sink.Inner = inner; return sink; };
            var dropped = control.Controls.Find("droppedRowsLabel", true).OfType<Label>().Single();

            Named(control, "startLoggerButton").PerformClick();
            Assert.False(dropped.Visible);
            await WaitUntil(() => dropped.Visible);
            Assert.Matches("^Dropped rows: [1-9]", dropped.Text);

            sink.Resume();
            control.StopLogger();
            Assert.True(dropped.Visible);

            control.WrapSink = inner => inner;
            Named(control, "startLoggerButton").PerformClick();
            Assert.False(dropped.Visible);
            control.StopLogger();
            Assert.Empty(_messages);
        });

        [Fact]
        public void AChannelBlankAtFirst_TakesItsRangeFromItsFirstValue() => RunInMessageLoop(async form =>
        {
            // The ABS module answers only from its second request, about a second in.
            _adapter.Reply(ECUDefinition.ECM, [0x22, 0x02, 0x46], [0x62, 0x02, 0x46, 0x02, 0x00]);
            var control = AddControl(form);
            control.Controls.Find("obdConfigComboBox", true).OfType<ComboBox>().Single().SelectedItem = "lotus-ecm-abs";
            var list = control.Controls.Find("liveDataView", true).OfType<ListView>().Single();
            string[] Row() => [.. list.Items.Cast<ListViewItem>().Where(i => i.Text == "ABS:BrakePressure(bar)")
                .SelectMany(i => i.SubItems.Cast<ListViewItem.ListViewSubItem>().Skip(1).Select(s => s.Text))];

            Named(control, "startLoggerButton").PerformClick();
            await WaitUntil(() => Row().Length > 0 && Row()[0] == "—");
            _adapter.Reply(ECUDefinition.ABS, [0x21, 0x04], Convert.FromHexString("61040000000000000000000000003E00000092950000"));
            string expected = 20.18f.ToString("F2");
            await WaitUntil(() => Row()[0] == expected);

            Assert.Equal([expected, expected, expected], Row());
            control.StopLogger();
            Assert.Empty(_messages);
        });

        private static async Task WaitUntil(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!condition())
            {
                if (DateTime.UtcNow > deadline) Assert.Fail("The control was not updated.");
                await Task.Delay(10);
            }
        }
    }
}
