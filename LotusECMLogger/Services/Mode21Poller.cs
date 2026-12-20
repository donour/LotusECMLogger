using System.Buffers.Binary;
using System.Diagnostics;

namespace LotusECMLogger.Services
{
    /// <summary>
    /// Polls one <see cref="Mode21Request"/> for the OBD logger: when to ask, what the reply means, and the value to log
    /// meanwhile. The logger's other requests go out on every pass without waiting for replies, which would flood the
    /// ABS module and could cut off its multi-frame reply, so this one keeps a single request in flight and an interval.
    /// </summary>
    /// <remarks>
    /// Sends nothing itself and takes the time from its caller. Used only on the logger thread. No failure here ends the
    /// log: a silent module is asked again about once a second, and its channels are blank until it answers.
    /// </remarks>
    internal sealed class Mode21Poller
    {
        /// <summary>How long an unanswered request holds back the next one.</summary>
        internal const int ReplyTimeoutMs = 1000;

        /// <summary>A value older than this (or than three intervals, if longer) is logged as blank.</summary>
        internal const int FreshMs = 1000;

        private readonly string _name;
        private readonly uint _responseId;
        private readonly byte[] _message;
        private readonly int _intervalMs;
        private readonly string _ecuName;
        private readonly string[] _channels;
        private readonly LiveDataReading[] _blank;
        private LiveDataReading[]? _latest;
        private long _receivedAt;
        private long? _sentAt;
        private bool _waiting;

        /// <param name="prefix">Put before each channel name ("ABS:"), or empty.</param>
        public Mode21Poller(ECUDefinition ecu, Mode21Request request, string prefix)
        {
            _name = request.Name;
            _responseId = ecu.ResponseId;
            _message = request.BuildMessage(ecu.GetRequestHeader());
            _intervalMs = request.IntervalMs;
            _ecuName = ecu.Name;
            _channels = [.. AbsLiveRecord.Channels.Select(channel => prefix + channel)];
            _blank = ToReadings([.. _channels.Select(_ => double.NaN)]);
        }

        /// <summary>True once the module has said it will never answer this request, which ends the polling.</summary>
        public bool Refused { get; private set; }

        /// <summary>True when a reply has arrived since the last <see cref="Current"/>.</summary>
        public bool HasNewReading { get; private set; }

        /// <summary>The request to send now, or null when it is not due.</summary>
        public byte[]? TakeDue(long nowMs)
        {
            if (Refused) return null;
            int wait = _waiting ? Math.Max(ReplyTimeoutMs, _intervalMs) : _intervalMs;
            if (_sentAt is long sent && nowMs - sent < wait) return null;
            _sentAt = nowMs;
            _waiting = true;
            return _message;
        }

        /// <summary>Takes <paramref name="message"/> (CAN ID header, then payload) if it answers this request.</summary>
        public bool TryAccept(byte[] message, long nowMs)
        {
            if (message.Length < 7 || BinaryPrimitives.ReadUInt32BigEndian(message) != _responseId) return false;
            ReadOnlySpan<byte> reply = message.AsSpan(4);

            if (reply[0] == AbsProtocol.NegativeResponseSid && reply[1] == AbsProtocol.SidReadDataByLocalId)
            {
                OnNegative(reply[2], nowMs);
                return true;
            }

            if (!AbsLiveRecord.TryDecode(reply, out double[] values)) return false;
            _latest = ToReadings(values);
            _receivedAt = nowMs;
            _waiting = false;
            HasNewReading = true;
            return true;
        }

        private void OnNegative(byte nrc, long nowMs)
        {
            switch (nrc)
            {
                case AbsProtocol.NrcResponsePending:
                    _sentAt = nowMs; // still working on it: the wait starts again
                    break;
                // These do not change while the module runs. Anything else (busy, conditions not correct) may pass,
                // so the request stays unanswered and is sent again once it times out.
                case AbsProtocol.NrcServiceNotSupported:
                case AbsProtocol.NrcSubFunctionNotSupported:
                case AbsProtocol.NrcRequestOutOfRange:
                case AbsProtocol.NrcSecurityAccessDenied:
                    Refused = true;
                    break;
            }
            Debug.WriteLine($"{_ecuName} {_name}: NRC 0x{nrc:X2} ({AbsProtocol.NrcName(nrc)})");
        }

        /// <summary>
        /// Every channel's value for a row written now: the latest reply's, or NaN (a blank cell) once it is too old or
        /// before the first. It goes in every row because the CSV repeats a channel's last value until told otherwise.
        /// </summary>
        public IReadOnlyList<LiveDataReading> Current(long nowMs)
        {
            HasNewReading = false;
            return _latest is not null && nowMs - _receivedAt <= Math.Max(FreshMs, 3 * _intervalMs) ? _latest : _blank;
        }

        private LiveDataReading[] ToReadings(double[] values) =>
            [.. _channels.Zip(values, (channel, value) => new LiveDataReading { name = channel, value_f = value, ecuSource = _ecuName })];
    }
}
