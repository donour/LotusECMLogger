using LotusECMLogger.Models;

namespace LotusECMLogger.Services
{
    /// <summary>One decoded channel value from a high-speed log frame.</summary>
    public sealed class HighSpeedReading
    {
        public string Name { get; init; } = string.Empty;
        public double Value { get; init; }
        public string Unit { get; init; } = string.Empty;
    }

    /// <summary>Event payload for one received 0x351 log frame, with its channels decoded.</summary>
    public sealed class HighSpeedSampleEventArgs : EventArgs
    {
        public DateTime Timestamp { get; init; }

        /// <summary>Frame demux label (group*12 + frameIndex), with the overflow bit stripped.</summary>
        public byte Label { get; init; }

        /// <summary>True if the ECU flagged dropped frames (label bit 7) for this group.</summary>
        public bool Overflow { get; init; }

        public IReadOnlyList<HighSpeedReading> Readings { get; init; } = [];
    }

    /// <summary>
    /// Result of a connection test (open-session + identify handshake) against the ECU.
    /// </summary>
    public sealed class HighSpeedIdentifyResult
    {
        /// <summary>Capability magic the channel logger returns from the identify command (0x17).</summary>
        public const uint ChannelLoggerMagic = 0x0003008E;

        /// <summary>The ECU acknowledged open-session (0x01) → the diagnostic bus is enabled and reachable.</summary>
        public bool SessionOpened { get; init; }

        /// <summary>The ECU acknowledged identify (0x17).</summary>
        public bool Identified { get; init; }

        /// <summary>Length (bytes) of the firmware-ID string the ECU reported.</summary>
        public int FirmwareIdLength { get; init; }

        /// <summary>Capability/protocol magic returned by identify (expected <see cref="ChannelLoggerMagic"/>).</summary>
        /// <remarks>
        /// Not a magic number: EXCHANGE_ID bytes 4–7 are data type 0x00, resource availability 0x03 (CAL+DAQ),
        /// protection 0x00 and driver version 0x8E.
        /// </remarks>
        public uint Magic { get; init; }

        /// <summary>The CCP slave ID string uploaded after EXCHANGE_ID, e.g. "Ccp_T6".</summary>
        public string? SlaveId { get; init; }

        /// <summary>The CCP version the slave reports, e.g. "2.1".</summary>
        public string? CcpVersion { get; init; }

        /// <summary>Calibration ID read from the ECU when it matches a known build, e.g. "C132E0278".</summary>
        public string? CalibrationId { get; init; }

        /// <summary>The calibration's description (CAL_prog_version) when known for the build.</summary>
        public string? CalibrationDescription { get; init; }

        /// <summary>True when identify succeeded and the magic matches the channel logger.</summary>
        public bool IsChannelLogger => Identified && Magic == ChannelLoggerMagic;
    }

    /// <summary>
    /// Service for the T6 high-speed CAN channel logger. Programs the ECU's CCP DAQ lists (commands on
    /// CAN ID 0x350), then streams decoded channel data from 0x351 to a CSV file and to
    /// <see cref="DataReceived"/> subscribers. Protocol per <c>CCP-support.md</c>.
    /// </summary>
    public interface IHighSpeedLogService : IDisposable
    {
        /// <summary>Column/reading names used when AEM wideband polling is enabled.</summary>
        const string AemLambdaChannelName = AemWidebandSource.LambdaChannelName;
        const string AemAfrChannelName = AemWidebandSource.AfrChannelName;

        /// <summary>
        /// Fired (off the UI thread) for each decoded log frame. An exception from a handler is ignored, so it
        /// cannot stop the log.
        /// </summary>
        event EventHandler<HighSpeedSampleEventArgs>? DataReceived;

        /// <summary>
        /// Fired when configuration, streaming or writing the CSV fails. <see cref="IsLogging"/> is already false;
        /// call <see cref="StopLogging"/> to stop the ECU's lists and close the file.
        /// </summary>
        event EventHandler<string>? ErrorOccurred;

        /// <summary>True while a logging session is configured and streaming.</summary>
        bool IsLogging { get; }

        /// <summary>
        /// Stream frames dropped because the writer/CSV thread fell behind and the bounded hand-off
        /// queue filled (e.g. a sustained disk stall), or that match no planned frame. 0 in normal operation.
        /// </summary>
        long DroppedFrames { get; }

        /// <summary>
        /// Builds a channel program from the selected (channel, rateHz) pairs, configures and arms the
        /// ECU, and begins streaming to <paramref name="csvFilePath"/>. Throws if a session is already
        /// active or the selection cannot be packed into the ECU's capacity.
        /// When <paramref name="pollAemWideband"/> is true, an AEM X-Series wideband (OBDII variant,
        /// e.g. 30-0334) is also polled on the same bus — Mode 01 PID 0x24 to 0x7E1 — and its
        /// lambda/AFR are merged into the CSV as extra last-value-hold columns. A missing/silent AEM
        /// does not fail the session; the columns simply stay empty.
        /// <paramref name="notes"/> are added to the log's preamble (e.g. the ECU build).
        /// </summary>
        void StartLogging(IReadOnlyList<(HighSpeedChannel channel, int rateHz)> channels, string csvFilePath,
            bool pollAemWideband = false, IReadOnlyList<string>? notes = null);

        /// <summary>Stops the ECU stream, ends the session, and closes the CSV file.</summary>
        void StopLogging();

        /// <summary>
        /// Probes the ECU on its own temporary CCP session: CONNECT, then EXCHANGE_ID with the ID string and
        /// build identification, reporting whether the diagnostic bus is reachable and whether the channel
        /// logger is present. Must not be called while logging is active (it opens its own channel).
        /// </summary>
        HighSpeedIdentifyResult Identify();
    }
}
