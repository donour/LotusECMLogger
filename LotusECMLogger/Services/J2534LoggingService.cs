using LotusECMLogger.Services.Broker;
using LotusECMLogger.Services.Logging;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace LotusECMLogger.Services
{
    /// <summary>
    /// The OBD-II logger. It holds the adapter on a DeviceExclusive broker lease while it logs and drives its own
    /// ISO 15765 channel directly (J2534-session-broker-plan.md §3.3), so nothing else can use the adapter meanwhile
    /// and nothing sits between its polling loop and the DLL.
    /// </summary>
    internal class J2534LoggingService : IDisposable
    {
        public const int LogFileToUIRatio = 8; // UI update every 8th log entry

        /// <summary>How the logger names itself when the broker refuses someone else ("... is running").</summary>
        public const string LeaseHolder = "OBD-II logging";
        public event Action<List<LiveDataReading>>? DataLogged;
        public event Action<Exception>? ExceptionOccurred;

        private readonly string outputFilename;
        private readonly MultiECUConfiguration multiEcuConfig;
        private Thread? loggerThread;
        private Thread? csvWriterThread;
        private readonly J2534Broker broker;
        private BrokerLease? lease;

        /// <summary>
        /// The single stop signal for the logger thread. A token carries the memory barriers that a
        /// plain <c>bool</c> field does not: the polling loop is guaranteed to observe a
        /// <see cref="CancellationTokenSource.Cancel"/> from the UI thread rather than caching the
        /// flag in a register and spinning forever — which would leave the J2534 device open until
        /// the process exits, and the next start failing because the device is still busy.
        /// </summary>
        private readonly CancellationTokenSource cts = new();

        /// <summary>
        /// Hand-off from the logger thread to the CSV writer. <c>CompleteAdding()</c> is the writer's
        /// stop signal and its wake-up in one, so there is no separate flag or wait handle that
        /// shutdown could dispose out from under a thread still parked on it.
        /// </summary>
        private readonly BlockingCollection<(DateTime Timestamp, List<LiveDataReading> Readings)> csvWriteQueue = new(MaxQueuedRows);

        /// <summary>
        /// How many rows may wait for the CSV writer. Bounded so a disk stall can't grow memory without limit; beyond
        /// this rows are dropped (counted) rather than stalling the polling loop.
        /// </summary>
        internal const int MaxQueuedRows = 1024;

        private long droppedRows;

        /// <summary>Rows missing from the CSV because the writer fell behind (a disk stall). 0 in normal operation.</summary>
        public long DroppedRows => Interlocked.Read(ref droppedRows);

        /// <summary>Wraps the CSV sink. Replaceable so tests can make the log stall, as a busy disk does.</summary>
        internal Func<ISampleSink, ISampleSink> WrapSink { get; set; } = sink => sink;

        /// <summary>
        /// Set once both workers have provably exited. Guards the disposal of everything they touch.
        /// </summary>
        private bool workersStopped;

        /// <summary>
        /// Whether to prefix reading names with ECU name (useful when logging from multiple ECUs)
        /// </summary>
        public bool PrefixReadingsWithEcuName { get; set; } = true;

        public bool IsConnected => lease != null && !cts.IsCancellationRequested;

        /// <summary>
        /// Creates logger with multi-ECU configuration for logging from multiple control units
        /// </summary>
        /// <param name="filename">Output CSV file path</param>
        /// <param name="logger_DataLogged">Data received callback</param>
        /// <param name="exceptionHandler">Exception handler callback</param>
        /// <param name="configuration">Multi-ECU configuration</param>
        /// <param name="broker">The adapter's broker; the app's <see cref="J2534Broker.Shared"/> when omitted.</param>
        public J2534LoggingService(
            string filename,
            Action<List<LiveDataReading>> logger_DataLogged,
            Action<Exception> exceptionHandler,
            MultiECUConfiguration configuration,
            J2534Broker? broker = null)
        {
            this.broker = broker ?? J2534Broker.Shared;
            this.outputFilename = filename;
            this.multiEcuConfig = configuration;
            this.DataLogged += logger_DataLogged;
            this.ExceptionOccurred += exceptionHandler;

            // Auto-enable prefix if multiple ECUs are configured
            PrefixReadingsWithEcuName = configuration.ECUGroups.Count > 1;
        }

        /// <summary>
        /// Creates logger with legacy single-ECU OBD configuration (backward compatible)
        /// </summary>
        public J2534LoggingService(
            string filename,
            Action<List<LiveDataReading>> logger_DataLogged,
            Action<Exception> exceptionHandler,
            OBDConfiguration configuration)
            : this(filename, logger_DataLogged, exceptionHandler,
                   MultiECUConfiguration.FromLegacyConfig(configuration))
        {
            // Legacy mode: don't prefix readings
            PrefixReadingsWithEcuName = false;
        }

        public void Stop()
        {
            if (cts.IsCancellationRequested)
                return; // Already stopping/stopped

            cts.Cancel();

            // Ends the writer's consuming loop once it has drained whatever is still queued.
            csvWriteQueue.CompleteAdding();

            // Bounded waits so a wedged worker can never hang the UI thread. Both are background
            // threads, so anything outliving these joins dies with the process rather than keeping
            // it alive — but it may still be holding the device, hence the warning.
            bool loggerStopped = loggerThread?.Join(2000) ?? true;
            bool writerStopped = csvWriterThread?.Join(1000) ?? true;

            workersStopped = loggerStopped && writerStopped;
            if (!workersStopped)
                Debug.WriteLine("[J2534LoggingService] A worker thread did not stop within its join timeout.");
        }

        public void Start()
        {
            // Cancellation is one-way, so a stopped session cannot be restarted. The UI builds a
            // fresh service per run; this makes the alternative fail loudly instead of silently
            // starting threads that exit immediately.
            if (cts.IsCancellationRequested)
                throw new InvalidOperationException(
                    "This logging session has already been stopped. Create a new J2534LoggingService.");

            // Taken here rather than on the logger thread, so a refusal ("the CCP session is running"), a missing
            // adapter or a refused filter reaches the caller instead of the exception callback.
            IJ2534Channel channel = OpenChannel();
            try
            {
                // Start CSV writer thread first
                csvWriterThread = new Thread(RunCSVWriter)
                {
                    IsBackground = true,
                    Name = "CSV Writer"
                };
                csvWriterThread.Start();

                // Start main logger thread
                // The channel is handed to the thread rather than shared through a field, so the
                // polling loop owns the only reference and nothing can null it underneath the loop.
                loggerThread = new Thread(() => RunLoggerWithExceptionHandling(channel))
                {
                    IsBackground = true,
                    Name = "J2534 Logger"
                };
                loggerThread.Start();
            }
            catch (Exception ex)
            {
                if (loggerThread is not { IsAlive: true }) ReleaseLease(); // a running logger thread releases it
                OnExceptionOccurred(ex);
            }
        }

        /// <summary>Takes the adapter and sets up the logger's channel: one flow-control filter per configured ECU.</summary>
        private IJ2534Channel OpenChannel()
        {
            lease = broker.Acquire(LeaseKind.DeviceExclusive, LeaseHolder);
            try
            {
                var channel = lease.OpenExclusiveChannel(BrokerProtocol.Iso15765);
                foreach (var filter in multiEcuConfig.GetAllFlowControlFilters())
                {
                    channel.StartFilter(filter);
                    Debug.WriteLine($"Added flow control filter: Pattern=0x{BitConverter.ToString(filter.Pattern).Replace("-", "")}, FlowControl=0x{BitConverter.ToString(filter.FlowControl).Replace("-", "")}");
                }
                return channel;
            }
            catch
            {
                ReleaseLease();
                throw;
            }
        }

        /// <summary>Closes the logger's channel and gives the adapter back to the broker.</summary>
        private void ReleaseLease()
        {
            var held = Interlocked.Exchange(ref lease, null);
            held?.Dispose();
        }

        private void RunLoggerWithExceptionHandling(IJ2534Channel channel)
        {
            try
            {
                RunLogger(channel);
            }
            catch (Exception ex)
            {
                OnExceptionOccurred(ex);
            }
        }

        private void OnDataLogged(List<LiveDataReading> data)
        {
            if (!cts.IsCancellationRequested)
            {
                try
                {
                    DataLogged?.Invoke(data);
                }
                catch (ObjectDisposedException)
                {
                    // UI was disposed, ignore
                }
                catch (InvalidOperationException)
                {
                    // UI handle was destroyed, ignore
                }
            }
        }

        private void OnExceptionOccurred(Exception ex)
        {
            if (!cts.IsCancellationRequested)
            {
                try
                {
                    ExceptionOccurred?.Invoke(ex);
                }
                catch (ObjectDisposedException)
                {
                    // UI was disposed, ignore
                }
                catch (InvalidOperationException)
                {
                    // UI handle was destroyed, ignore
                }
            }
        }

        /// <summary>
        /// Background thread that handles CSV writing to improve J2534 communication performance
        /// </summary>
        private void RunCSVWriter()
        {
            try
            {
                // Which readings a response yields depends on the PIDs the ECU actually answers, and
                // one PID can produce several — so the columns are discovered from the opening rows
                // rather than derived from the request configuration.
                using ISampleSink sink = WrapSink(new DiscoveringSampleSink(
                    outputFilename, new SampleLogHeader("Lotus Live Data Log", DescribeConfiguration())));

                // Blocks until a batch arrives, and ends only once CompleteAdding() has been called
                // AND the queue is empty — so rows already queued at shutdown are still written.
                foreach ((DateTime timestamp, List<LiveDataReading> readings) in csvWriteQueue.GetConsumingEnumerable())
                {
                    foreach (LiveDataReading reading in readings)
                        sink.Set(reading.name, reading.value_f);

                    sink.WriteRow(timestamp);
                }
            }
            catch (Exception ex)
            {
                OnExceptionOccurred(ex);
            }
        }

        /// <summary>Preamble lines naming the ECUs and requests this session polls.</summary>
        private List<string> DescribeConfiguration()
        {
            List<string> notes = [];
            foreach (var group in multiEcuConfig.ECUGroups)
            {
                notes.Add($"{group.ECU.Name} (0x{group.ECU.RequestId:X3}/0x{group.ECU.ResponseId:X3}): " +
                          $"{group.Requests.Count} request(s)");
                foreach (var request in group.Requests)
                    notes.Add(request is Mode21Request timed
                        ? $"  {timed.Name} (Mode 0x{timed.Mode:X2}, record 0x{timed.RecordId:X2}, every {timed.IntervalMs} ms; "
                            + "blank while unanswered; pressure is the raw sensor reading, zero offset not removed)"
                        : $"  {request.Name} (Mode 0x{request.Mode:X2})");
            }
            return notes;
        }

        /// <param name="channel">The logger's exclusive channel, with its filters set up by Start (OpenChannel).</param>
        private void RunLogger(IJ2534Channel channel)
        {
            try
            {
                // Build all messages grouped by ECU
                var messagesByEcu = multiEcuConfig.BuildAllMessagesByECU();

                // The requests sent on their own interval instead (the ABS record).
                Mode21Poller[] pollers = [.. multiEcuConfig.GetTimedRequests().Select(t =>
                    new Mode21Poller(t.Ecu, t.Request, PrefixReadingsWithEcuName ? $"{t.Ecu.Name}:" : ""))];
                bool onlyTimed = messagesByEcu.All(m => m.messages.Length == 0);

                // Log configuration for debugging
                Debug.WriteLine($"Multi-ECU logging configured with {multiEcuConfig.ECUGroups.Count} ECU(s):");
                foreach (var group in multiEcuConfig.ECUGroups)
                {
                    Debug.WriteLine($"  {group.ECU.Name} (0x{group.ECU.RequestId:X3}/0x{group.ECU.ResponseId:X3}): {group.Requests.Count} requests");
                    foreach (var request in group.Requests)
                    {
                        Debug.WriteLine($"    - {request.Name} (Mode 0x{request.Mode:X2})");
                    }
                }

                uint ui_update_counter = 0;
                while (!cts.IsCancellationRequested)
                {
                    List<LiveDataReading> readings = [];

                    // As with the batches below, a refused send is one missed poll. The replies are picked up by the
                    // reads that follow the batches.
                    foreach (var poller in pollers)
                        if (poller.TakeDue(Environment.TickCount64) is { } due) channel.SendBatch([due]);

                    // Send requests to each ECU and collect responses
                    foreach (var (_, messages) in messagesByEcu)
                    {
                        foreach (var chunk in messages.Chunk(5))
                        {
                            // One DLL call per chunk; a refused batch is one missed poll, as it always was.
                            channel.SendBatch(chunk);
                            readings.AddRange(ReadPendingMessages(channel, pollers));
                        }
                    }

                    // With no batches there are no reads above, and nothing to pace the loop.
                    if (onlyTimed && pollers.Length > 0)
                    {
                        ReadPendingMessages(channel, pollers);
                        cts.Token.WaitHandle.WaitOne(1);
                    }

                    if (readings.Count > 0 || Array.Exists(pollers, p => p.HasNewReading))
                    {
                        foreach (var poller in pollers)
                            readings.AddRange(poller.Current(Environment.TickCount64));

                        // Stamped here rather than on the writer thread, so the row carries the time
                        // the ECU answered instead of the time the row reached the front of the queue.
                        DateTime timestamp = DateTime.Now;

                        if (ui_update_counter++ % LogFileToUIRatio == 0)
                        {
                            OnDataLogged(readings);
                        }

                        // Queue data for background CSV writing (non-blocking)
                        QueueDataForCSVWriting(timestamp, readings);
                    }
                }
            }
            finally
            {
                ReleaseLease();
            }
        }

        /// <summary>
        /// Queue data for background CSV writing (non-blocking operation). When the queue is full the row is dropped
        /// and counted in <see cref="DroppedRows"/>.
        /// </summary>
        /// <param name="timestamp">When the ECU answered</param>
        /// <param name="readings">Data to write to CSV</param>
        private void QueueDataForCSVWriting(DateTime timestamp, List<LiveDataReading> readings)
        {
            try
            {
                // Create a copy to avoid shared memory issues between threads
                if (!csvWriteQueue.TryAdd((timestamp, new List<LiveDataReading>(readings))))
                    Interlocked.Increment(ref droppedRows);
            }
            catch (InvalidOperationException)
            {
                // Stop() called CompleteAdding() between this loop's cancellation check and the TryAdd.
                // The batch is dropped deliberately rather than reopening a queue already draining.
            }
        }

        /// <summary>
        /// Read pending messages and parse them with ECU context
        /// </summary>
        /// <param name="channel">The logger's exclusive ISO 15765 channel</param>
        /// <param name="pollers">Take the replies to their own requests, which are not returned</param>
        private List<LiveDataReading> ReadPendingMessages(IJ2534Channel channel, Mode21Poller[] pollers)
        {
            List<LiveDataReading> readings = [];

            // A zero-timeout read returns an empty list when nothing is buffered, which ends the loop. Unlike
            // the raw ReadMessages it throws on an adapter failure (unplugged), which stops logging with an
            // error instead of polling an absent adapter for ever.
            IReadOnlyList<ReceivedMessage> resp;
            do
            {
                resp = channel.Read(1, 0);
                if (resp.Count > 0)
                {
                    var mesg = resp[0];
                    if (TakenByPoller(pollers, mesg.Data))
                        continue;

                    // Try to find which ECU this response is from
                    var matchingEcu = multiEcuConfig.FindECUForResponse(mesg.Data);

                    if (matchingEcu != null)
                    {
                        // Parse with the matching ECU context
                        readings.AddRange(LiveDataReading.ParseCanResponse(
                            mesg.Data,
                            matchingEcu,
                            PrefixReadingsWithEcuName));
                    }
                    else
                    {
                        // Unknown ECU response - try legacy parsing
                        readings.AddRange(LiveDataReading.ParseCanResponse(mesg.Data));
                    }
                }
            } while (resp.Count > 0);

            return readings;
        }

        private static bool TakenByPoller(Mode21Poller[] pollers, byte[] message)
        {
            foreach (var poller in pollers)
                if (poller.TryAccept(message, Environment.TickCount64)) return true;
            return false;
        }

        public void Dispose()
        {
            Stop();

            // Only release what the workers touch once they have provably exited. A thread that
            // blew its join timeout may still be reading the token or adding to the queue, and
            // disposing underneath it would throw ObjectDisposedException on a background thread.
            // Leaking them in that (already degraded) case is the cheaper failure.
            if (workersStopped)
            {
                cts.Dispose();
                csvWriteQueue.Dispose();
            }

            GC.SuppressFinalize(this);
        }
    }
}
