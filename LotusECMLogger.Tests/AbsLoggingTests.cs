using System.Globalization;
using LotusECMLogger.Services;
using LotusECMLogger.Services.Broker;
using LotusECMLogger.Tests.Fakes;

namespace LotusECMLogger.Tests
{
    /// <summary>
    /// The ABS module as one more ECU of the OBD-II logger: decoding its <c>21 04</c> record, when it is asked
    /// (<see cref="Mode21Poller"/>), the configuration that asks for it, and whole runs against a fake adapter.
    /// </summary>
    public sealed class AbsLoggingTests : IDisposable
    {
        private static readonly byte[] Rpm = [0x01, 0x0C];
        private static readonly byte[] RpmReply = [0x41, 0x0C, 0x1A, 0xF8];
        private static readonly byte[] ReadLive = [0x21, 0x04];

        /// <summary>A reply captured from a 2011 Evora with the pedal applied (PR #44).</summary>
        private static readonly byte[] PedalApplied = Convert.FromHexString("61040000000000000000000000003E00000092950000");

        private readonly string _directory = Path.Combine(Path.GetTempPath(), "LotusECMLogger.Tests", Guid.NewGuid().ToString("N"));

        public AbsLoggingTests() => Directory.CreateDirectory(_directory);

        public void Dispose()
        {
            try { Directory.Delete(_directory, recursive: true); }
            catch (IOException) { /* a CSV still open on a failed test; the temp folder is cleaned eventually */ }
        }

        // -- The record -------------------------------------------------------------------

        // Captured from a stationary 2011 Evora (B132J0142 / BB64104), PR #44.
        [Theory]
        [InlineData("61040000000000000000000000000000000002950000", 0, 0.16)]
        [InlineData("61040000000000000000000000003E00000092950000", 62, 11.68)]
        [InlineData("61040000000000000000000000009100000092950000", 145, 11.68)]
        [InlineData("6104000000000000000000000000FEFF000092950000", -2, 11.68)]
        [InlineData("6104000000000000000000000000FFFF000091940000", -1, 11.60)]
        public void Record_DecodesCapturedPressureAndBrakeLight(string hex, int counts, double brakeLightVolts)
        {
            Assert.True(AbsLiveRecord.TryDecode(Convert.FromHexString(hex), out double[] values));

            Assert.Equal(AbsLiveRecord.Channels.Count, values.Length);
            Assert.Equal(counts * 0.3255, values[0], 6);
            Assert.Equal(counts, values[1]);
            Assert.Equal(brakeLightVolts, values[4], 6);
        }

        [Fact]
        public void Record_DecodesSignedYawRateAndAcceleration()
        {
            Assert.True(AbsLiveRecord.TryDecode(Convert.FromHexString("6104EF06A0003000F6180000F6FF3301FBFF96AF0000"), out double[] values));
            Assert.Equal(307 * 0.3255, values[0], 6);
            Assert.Equal(-10 * 0.2715, values[2], 6);
            Assert.Equal(-5 * 0.0192, values[3], 6);
        }

        [Theory]
        [InlineData("610400000000000000000000000000000000029500")]     // a byte short
        [InlineData("6104000000000000000000000000000000000295000000")] // a byte long
        [InlineData("61050000000000000000000000000000000002950000")]   // another record
        [InlineData("7F2112")]
        [InlineData("")]
        public void Record_RefusesAnythingButAWholeReply(string hex) =>
            Assert.False(AbsLiveRecord.TryDecode(Convert.FromHexString(hex), out _));

        // -- The poller -------------------------------------------------------------------

        private static Mode21Poller Poller(int intervalMs = 200) =>
            new(ECUDefinition.ABS, new Mode21Request("ABS", 0x04, intervalMs), "ABS:");

        private static byte[] FromAbs(params byte[] reply) => [.. ECUDefinition.ABS.GetResponseHeader(), .. reply];

        private static double Pressure(Mode21Poller poller, long now) => poller.Current(now)[0].value_f;

        [Fact]
        public void Poller_AsksOnItsIntervalWithOneRequestInFlight()
        {
            var poller = Poller();
            Assert.Equal([0x00, 0x00, 0x06, 0xF4, 0x21, 0x04], poller.TakeDue(0)!);
            Assert.Null(poller.TakeDue(500)); // past the interval, but still unanswered

            Assert.True(poller.TryAccept(FromAbs(PedalApplied), 510));
            Assert.NotNull(poller.TakeDue(510));
            Assert.True(poller.TryAccept(FromAbs(PedalApplied), 530));
            Assert.Null(poller.TakeDue(709));
            Assert.NotNull(poller.TakeDue(710));
        }

        [Fact]
        public void Poller_AsksASilentModuleAgainAfterTheTimeout()
        {
            var poller = Poller();
            poller.TakeDue(0);
            Assert.Null(poller.TakeDue(Mode21Poller.ReplyTimeoutMs - 1));
            Assert.NotNull(poller.TakeDue(Mode21Poller.ReplyTimeoutMs));
            Assert.True(poller.TryAccept(FromAbs(PedalApplied), 1100));
            Assert.Equal(20.181, Pressure(poller, 1100), 6);
        }

        [Fact]
        public void Poller_IsBlankBeforeTheFirstReplyAndOnceTheValueIsStale()
        {
            var poller = Poller();
            Assert.Equal(["ABS:" + AbsLiveRecord.Channels[0]], poller.Current(0).Take(1).Select(r => r.name));
            Assert.All(poller.Current(0), r => Assert.True(double.IsNaN(r.value_f)));

            poller.TakeDue(0);
            poller.TryAccept(FromAbs(PedalApplied), 50);
            Assert.Equal(20.181, Pressure(poller, 50 + Mode21Poller.FreshMs), 6);
            Assert.True(double.IsNaN(Pressure(poller, 51 + Mode21Poller.FreshMs)));
        }

        [Fact]
        public void Poller_KeepsASlowPollsValueBetweenReplies()
        {
            var poller = Poller(intervalMs: 5000);
            poller.TakeDue(0);
            poller.TryAccept(FromAbs(PedalApplied), 50);
            Assert.Equal(20.181, Pressure(poller, 5000), 6);
        }

        [Theory]
        [InlineData(0x11)] [InlineData(0x12)] [InlineData(0x31)] [InlineData(0x33)]
        public void Poller_StopsWhenTheModuleRefusesTheRecord(byte nrc)
        {
            var poller = Poller();
            poller.TakeDue(0);
            Assert.True(poller.TryAccept(FromAbs(0x7F, 0x21, nrc), 10));
            Assert.True(poller.Refused);
            Assert.Null(poller.TakeDue(60_000));
        }

        [Fact]
        public void Poller_RetriesAfterARefusalThatCanPass()
        {
            var poller = Poller();
            poller.TakeDue(0);
            Assert.True(poller.TryAccept(FromAbs(0x7F, 0x21, 0x22), 10));
            Assert.Null(poller.TakeDue(300)); // not at the polling rate
            Assert.NotNull(poller.TakeDue(Mode21Poller.ReplyTimeoutMs));
        }

        [Fact]
        public void Poller_WaitsAgainAfterResponsePending()
        {
            var poller = Poller();
            poller.TakeDue(0);
            Assert.True(poller.TryAccept(FromAbs(0x7F, 0x21, 0x78), 900));
            Assert.Null(poller.TakeDue(1500));
            Assert.NotNull(poller.TakeDue(900 + Mode21Poller.ReplyTimeoutMs));
        }

        [Fact]
        public void Poller_LeavesOtherMessagesAlone()
        {
            var poller = Poller();
            poller.TakeDue(0);
            Assert.False(poller.TryAccept([0x00, 0x00, 0x07, 0xE8, .. PedalApplied], 10)); // another ECU
            Assert.False(poller.TryAccept(FromAbs(0x7F, 0x1A, 0x12), 10));                 // another service
            Assert.False(poller.TryAccept(FromAbs(), 10));                                // the adapter's first-frame indication
            Assert.False(poller.HasNewReading);
        }

        // -- The configuration ------------------------------------------------------------

        [Fact]
        public void ShippedPreset_AsksTheAbsForTheRecord()
        {
            var config = MultiECUConfigurationLoader.LoadByName("lotus-ecm-abs");
            var (ecu, request) = Assert.Single(config.GetTimedRequests());
            Assert.Equal((0x6F4u, 0x6F5u), (ecu.RequestId, ecu.ResponseId));
            Assert.Equal((AbsLiveRecord.RecordId, 200), (request.RecordId, request.IntervalMs));

            // It is not sent with the batches of every pass, but it does get a flow-control filter.
            Assert.Empty(config.BuildAllMessagesByECU().Single(m => m.ecu.RequestId == 0x6F4).messages);
            Assert.Equal(2, config.GetAllFlowControlFilters().Count());
        }

        private static ECUGroupJson AbsGroup(int? intervalMs = 250, byte? recordId = 4, uint responseId = 0x6F5) => new()
        {
            Name = "ABS", RequestId = 0x6F4, ResponseId = responseId,
            Requests = [new OBDRequestJson { Type = "Mode21", Name = "Live", RecordId = recordId, IntervalMs = intervalMs }],
        };

        private static ECUGroupJson EcmGroup() => new()
        {
            Name = "ECM",
            Requests = [new OBDRequestJson { Type = "Mode01", Name = "rpm", Pids = [0x0C] }],
        };

        private string Save(params ECUGroupJson[] groups)
        {
            string file = Path.Combine(_directory, $"{Guid.NewGuid():N}.json");
            LoggingConfigFileService.SaveEditableConfig(new MultiECUConfigurationJson { Name = "test", Ecus = [.. groups] }, file);
            return file;
        }

        // Alone, the ABS must not be saved in the single-ECU format, which has no place for its response ID.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Configuration_SurvivesTheEditorAndTheLoader(bool withEcm)
        {
            string file = withEcm ? Save(EcmGroup(), AbsGroup()) : Save(AbsGroup());
            var edited = LoggingConfigFileService.LoadEditableConfig(file).Ecus!.Last().Requests.Single();
            Assert.Equal(((byte?)4, (int?)250), (edited.RecordId, edited.IntervalMs));

            MultiECUConfigurationLoader.SaveToFile(MultiECUConfigurationLoader.LoadFromFile(file), file);
            var (ecu, request) = Assert.Single(MultiECUConfigurationLoader.LoadFromFile(file).GetTimedRequests());
            Assert.Equal(("ABS", 0x6F5u, 4, 250), (ecu.Name, ecu.ResponseId, request.RecordId, request.IntervalMs));
        }

        [Fact]
        public void Configuration_WithoutTheAbsIsSavedAsBefore()
        {
            string json = File.ReadAllText(Save(EcmGroup()));
            Assert.Contains("ecmHeader", json);
            Assert.DoesNotContain("recordId", json);
            Assert.DoesNotContain("intervalMs", json);
        }

        [Fact]
        public void Configuration_DefaultsTheInterval() =>
            Assert.Equal(200, MultiECUConfigurationLoader.LoadFromFile(Save(EcmGroup(), AbsGroup(intervalMs: null)))
                .GetTimedRequests().Single().Request.IntervalMs);

        [Fact]
        public void Configuration_RefusesRequestsItCannotLog()
        {
            string Refusal(params ECUGroupJson[] groups) =>
                Assert.Throws<InvalidOperationException>(() => MultiECUConfigurationLoader.LoadFromFile(Save(groups))).Message;

            Assert.Contains("cannot be decoded", Refusal(AbsGroup(recordId: 5)));
            Assert.Contains("cannot be decoded", Refusal(AbsGroup(responseId: 0x6FC)));
            Assert.Contains("RecordId", Refusal(AbsGroup(recordId: null)));
            Assert.Contains("IntervalMs", Refusal(AbsGroup(intervalMs: 10)));
            Assert.Contains("more than once", Refusal(AbsGroup(), AbsGroup()));
        }

        // -- Whole runs -------------------------------------------------------------------

        private static MultiECUConfiguration Config(bool withEcm = true, int intervalMs = 50)
        {
            var config = new MultiECUConfiguration();
            if (withEcm)
                config.ECUGroups.Add(new ECURequestGroup
                {
                    ECU = ECUDefinition.ECM,
                    Requests = [.. Enumerable.Range(0, 7).Select(i => (IOBDRequest)new Mode01Request($"rpm {i}", 0x0C))],
                });
            config.ECUGroups.Add(new ECURequestGroup
            {
                ECU = new ECUDefinition { Name = "ABS", RequestId = 0x6F4, ResponseId = 0x6F5 },
                Requests = [new Mode21Request("ABS Live Data", 0x04, intervalMs)],
            });
            return config;
        }

        /// <summary>Logs until <paramref name="done"/>, then returns the channel used and the CSV by column name.</summary>
        private (FakeJ2534Backend.FakeChannel Channel, List<Dictionary<string, string>> Rows, string Preamble) Run(
            FakeJ2534Backend adapter, MultiECUConfiguration config, Func<FakeJ2534Backend.FakeChannel, bool> done)
        {
            string file = Path.Combine(_directory, $"{Guid.NewGuid():N}.csv");
            var errors = new List<Exception>();
            using var broker = new J2534Broker(adapter);
            using (var logger = new J2534LoggingService(file, _ => { }, ex => { lock (errors) errors.Add(ex); }, config, broker))
            {
                logger.Start();
                Assert.True(SpinWait.SpinUntil(() => done(adapter.Channels.Single()), 5000), "the run did not get there");
            }
            Assert.Empty(errors);

            string[] lines = File.ReadAllLines(file);
            var table = lines.Where(l => !l.StartsWith('#')).Select(l => l.Split(',')).ToList();
            return (adapter.Channels.Single(),
                [.. table.Skip(1).Select(cells => table[0].Zip(cells).ToDictionary(c => c.First, c => c.Second))],
                string.Join("\n", lines.Where(l => l.StartsWith('#'))));
        }

        private static List<double> AbsRequests(FakeJ2534Backend.FakeChannel channel) =>
            [.. channel.Sent.Where(s => s.Message[3] == 0xF4).Select(s => s.AtMs)];

        [Fact]
        public void Run_LogsTheAbsBesideTheEngineWithoutChangingItsBatches()
        {
            var adapter = new FakeJ2534Backend()
                .Reply(ECUDefinition.ECM, Rpm, RpmReply)
                .Reply(ECUDefinition.ABS, ReadLive, (5, PedalApplied));

            var (channel, rows, preamble) = Run(adapter, Config(), c => AbsRequests(c).Count >= 5);

            // Seven engine requests per pass: a chunk of five then two, with the ABS requests on their own between passes.
            var batches = channel.Batches.Where(size => size != 1).ToList();
            for (int i = 0; i + 1 < batches.Count; i += 2)
                Assert.Equal([5, 2], batches.Skip(i).Take(2));
            var requests = AbsRequests(channel);
            Assert.Equal(requests.Count, channel.Batches.Count(size => size == 1));
            Assert.All(requests.Zip(requests.Skip(1)), pair => Assert.True(pair.Second - pair.First > 30, "asked too often"));

            // Blank until the first reply, then in every row, under the ECU's name.
            string pressure = "ABS:" + AbsLiveRecord.Channels[0];
            Assert.Equal("", rows[0][pressure]);
            int first = rows.FindIndex(r => r[pressure].Length > 0);
            Assert.True(first > 0);
            Assert.All(rows.Skip(first), r => Assert.Equal(20.181, double.Parse(r[pressure], CultureInfo.InvariantCulture), 6));
            Assert.Contains(rows, r => r.Any(c => c.Key.StartsWith("ECM:") && c.Value.Length > 0));
            Assert.Contains("record 0x04, every 50 ms", preamble);
        }

        [Fact]
        public void Run_BlanksTheAbsWhenItGoesSilentAndGoesOnLoggingTheEngine()
        {
            var adapter = new FakeJ2534Backend()
                .Reply(ECUDefinition.ECM, Rpm, RpmReply)
                .Reply(ECUDefinition.ABS, ReadLive, PedalApplied);

            double silentFrom = 0;
            var (channel, rows, _) = Run(adapter, Config(), c =>
            {
                var sent = AbsRequests(c);
                if (silentFrom == 0)
                {
                    if (sent.Count < 3) return false;
                    adapter.Reply(ECUDefinition.ABS, ReadLive); // answers nothing from now on
                    silentFrom = sent[^1];
                }
                Thread.Sleep(10);
                return c.Sent.Last().AtMs > silentFrom + 2500;
            });

            string pressure = "ABS:" + AbsLiveRecord.Channels[0];
            Assert.Contains(rows, r => r[pressure].Length > 0);
            Assert.Equal("", rows[^1][pressure]);
            Assert.Contains(rows[^1], c => c.Key.StartsWith("ECM:") && c.Value.Length > 0);
            // Asked again about once a second, not at the polling rate.
            Assert.InRange(AbsRequests(channel).Count(at => at > silentFrom + 100), 1, 3);
        }

        [Fact]
        public void Run_LogsTheAbsAlone()
        {
            var adapter = new FakeJ2534Backend().Reply(ECUDefinition.ABS, ReadLive, PedalApplied);
            var (channel, rows, _) = Run(adapter, Config(withEcm: false), c => AbsRequests(c).Count >= 4);

            Assert.InRange(rows.Count, 3, AbsRequests(channel).Count); // a row per reply, not per pass
            Assert.All(rows, r => Assert.Equal("62", r["BrakePressureRaw"]));
        }
    }
}
