using System.Buffers.Binary;

namespace LotusECMLogger.Services
{
    /// <summary>
    /// The ABS module's live data record, KWP2000 ReadDataByLocalId <c>21 04</c>: 22 bytes, <c>61 04</c> then
    /// little-endian fields. Pure decoding, with no J2534 or WinForms, so other loggers can share it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The layout and pressure conversion were checked against the BB68638 ABS firmware, and replies captured from a
    /// 2011 Evora (B132J0142 / BB64104) have the same layout. The physical scales are the OEM tool's definitions; none
    /// has been checked against a gauge.
    /// </para>
    /// <para>
    /// Pressure is the newest sample of one sensor, unfiltered and before the module's own learned zero offset is
    /// taken off, so a released pedal reads up to about a bar either side of zero. The record has no fault code for it:
    /// a dead sensor input reads about -27 bar.
    /// </para>
    /// <para>The four wheel speeds (bytes 2 to 9) are not decoded: the module broadcasts them at 100 Hz on 0xA2/0xA4.</para>
    /// </remarks>
    internal static class AbsLiveRecord
    {
        public const byte RecordId = 0x04;

        /// <summary>The whole reply, from the 0x61 on.</summary>
        public const int ReplyLength = 22;

        private const double BarPerCount = 0.3255;
        private const double DegreesPerSecondPerCount = 0.2715;
        private const double MetresPerSecondSquaredPerCount = 0.0192;
        private const double VoltsPerCount = 0.08;

        /// <summary>The names of what <see cref="TryDecode"/> returns, in its order.</summary>
        public static readonly IReadOnlyList<string> Channels =
        [
            "BrakePressure(bar)",
            "BrakePressureRaw",
            "YawRate(deg/s)",
            "LongAccel(m/s2)",
            "BrakeLightSwitch(V)",
        ];

        /// <summary>
        /// Decodes a complete reply (no CAN ID or ISO-TP framing). False for anything but a whole <c>61 04</c> record.
        /// </summary>
        public static bool TryDecode(ReadOnlySpan<byte> reply, out double[] values)
        {
            values = [];
            if (reply.Length != ReplyLength ||
                reply[0] != (AbsProtocol.SidReadDataByLocalId | AbsProtocol.PositiveResponseFlag) ||
                reply[1] != RecordId)
                return false;

            short yawRate = BinaryPrimitives.ReadInt16LittleEndian(reply[12..]);
            short pressure = BinaryPrimitives.ReadInt16LittleEndian(reply[14..]);
            short longitudinal = BinaryPrimitives.ReadInt16LittleEndian(reply[16..]);
            values =
            [
                pressure * BarPerCount,
                pressure,
                yawRate * DegreesPerSecondPerCount,
                longitudinal * MetresPerSecondSquaredPerCount,
                reply[18] * VoltsPerCount,
            ];
            return true;
        }
    }
}
