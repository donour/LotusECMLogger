using LotusECMLogger.Services.Logging;

namespace LotusECMLogger.Tests.Fakes
{
    /// <summary>A CSV sink whose first row blocks until <see cref="Resume"/>, as a stalled disk does.</summary>
    internal sealed class StallingSink : ISampleSink
    {
        private readonly ManualResetEventSlim _resumed = new(false);
        private int _rows;
        private volatile bool _stalled;

        /// <summary>The real sink, so the run still closes its file.</summary>
        public ISampleSink? Inner { get; set; }

        /// <summary>Rows written so far.</summary>
        public int Rows => Volatile.Read(ref _rows);

        /// <summary>Whether the writer has taken a row and reached the stall with it.</summary>
        public bool Stalled => _stalled;

        public void Resume() => _resumed.Set();

        public void WriteRow(DateTime timestamp)
        {
            _stalled = true;
            _resumed.Wait();
            Interlocked.Increment(ref _rows);
            Inner?.WriteRow(timestamp);
        }

        public void WriteRow(DateTime timestamp, double relativeTimeMs) => WriteRow(timestamp);
        public void Set(string column, double value) => Inner?.Set(column, value);
        public void SetText(string column, string value) => Inner?.SetText(column, value);
        public void Clear(string column) => Inner?.Clear(column);
        public void Flush() => Inner?.Flush();

        // The test disposes it too; a failed test must not leave the writer thread blocked.
        public void Dispose()
        {
            _resumed.Set();
            Inner?.Dispose();
        }
    }
}
