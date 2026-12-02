using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using LotusECMLogger.Models;

namespace LotusECMLogger.Services.Logging
{
    /// <summary>
    /// One channel of a high-speed log as its CSV preamble describes it, so the log can be read back exactly: the
    /// column holds raw × <see cref="Scale"/> + <see cref="Offset"/> of the <see cref="Size"/> bytes at
    /// <see cref="Address"/>. Written as
    /// <c># channel: coolant_temp @0x40001836 size=1 signed=0 scale=0.625 offset=-40 rate=20Hz unit=°C</c>.
    /// A line that does not give a usable scaling (a log from before that line was added) is an
    /// <see cref="UnscaledChannel"/> instead.
    /// </summary>
    public sealed record LoggedChannel(string Name, uint Address, int Size, bool Signed, double Scale, double Offset,
        int RateHz, string Unit)
    {
        public static LoggedChannel From(HighSpeedChannel channel, int rateHz)
        {
            ArgumentNullException.ThrowIfNull(channel);
            return new(channel.Name, channel.Address, channel.Size, channel.Signed, channel.Scale, channel.Offset, rateHz, channel.Unit);
        }

        public string ToNote() => string.Create(CultureInfo.InvariantCulture,
            $"{ChannelNote.Prefix}{Name} @0x{Address:X8} size={Size} signed={(Signed ? 1 : 0)} scale={Scale:R} offset={Offset:R} " +
            $"rate={RateHz}Hz unit={Unit}");

        /// <summary>
        /// The channel a preamble line (without its "# ") describes, when it gives the channel's scaling and that
        /// scaling can be inverted. A channel line that does not is read by <see cref="UnscaledChannel.TryParse"/>.
        /// </summary>
        public static bool TryParse(string note, [NotNullWhen(true)] out LoggedChannel? channel)
        {
            ArgumentNullException.ThrowIfNull(note);
            channel = null;
            if (ChannelNote.Current().Match(note) is not { Success: true } m) return false;
            if (!ChannelNote.TryNumber(m.Groups["scale"].Value, out double scale) || !IsInvertible(scale) ||
                !ChannelNote.TryNumber(m.Groups["offset"].Value, out double offset) || !double.IsFinite(offset))
                return false;
            channel = new(m.Groups["name"].Value, ChannelNote.Address(m), ChannelNote.Size(m), m.Groups["signed"].Value == "1",
                scale, offset, ChannelNote.Rate(m), m.Groups["unit"].Value);
            return true;
        }

        /// <summary>
        /// The raw bits behind a column value (its <see cref="Size"/> bytes, unsigned, two's complement when negative).
        /// False when the value is not one this channel can hold, or its scaling cannot be inverted.
        /// </summary>
        public bool TryBitsOf(double value, out ulong bits)
        {
            bits = 0;
            if (!double.IsFinite(value) || !IsInvertible(Scale) || !double.IsFinite(Offset)) return false;
            double raw = Math.Round((value - Offset) / Scale);
            int width = Size * 8;
            double min = Signed ? -Math.Pow(2, width - 1) : 0, max = Signed ? Math.Pow(2, width - 1) - 1 : Math.Pow(2, width) - 1;
            if (raw < min || raw > max) return false;
            long whole = (long)raw;
            bits = Size >= 8 ? (ulong)whole : (ulong)whole & ((1UL << width) - 1);
            return true;
        }

        private static bool IsInvertible(double scale) => scale != 0 && double.IsFinite(scale);
    }

    /// <summary>
    /// A channel line that does not give a usable scaling: the old <c>name: 0xADDRESS size=N RATEHz unit=U</c> form, or a
    /// <c>channel:</c> line whose scale or offset cannot be inverted. Its values cannot be turned back into raw values
    /// until a scaling is supplied (<see cref="WithScaling"/>), e.g. from the A2L.
    /// </summary>
    public sealed record UnscaledChannel(string Name, uint Address, int Size, int RateHz, string Unit)
    {
        /// <summary>The channel a preamble line (without its "# ") describes, when it is a channel line
        /// <see cref="LoggedChannel.TryParse"/> does not accept.</summary>
        public static bool TryParse(string note, [NotNullWhen(true)] out UnscaledChannel? channel)
        {
            ArgumentNullException.ThrowIfNull(note);
            channel = null;
            if (LoggedChannel.TryParse(note, out _)) return false;
            if (ChannelNote.Current().Match(note) is { Success: true } m)
                channel = new(m.Groups["name"].Value, ChannelNote.Address(m), ChannelNote.Size(m), ChannelNote.Rate(m), m.Groups["unit"].Value);
            else if (!note.StartsWith(ChannelNote.Prefix, StringComparison.Ordinal) && ChannelNote.Legacy().Match(note) is { Success: true } legacy)
                channel = new(legacy.Groups["name"].Value, ChannelNote.Address(legacy), ChannelNote.Size(legacy), ChannelNote.Rate(legacy),
                    legacy.Groups["unit"].Value);
            return channel is not null;
        }

        public LoggedChannel WithScaling(bool signed, double scale, double offset) =>
            new(Name, Address, Size, signed, scale, offset, RateHz, Unit);
    }

    /// <summary>The two forms of a log's channel line.</summary>
    internal static partial class ChannelNote
    {
        public const string Prefix = "channel: ";

        [GeneratedRegex(@"^channel: (?<name>.+) @0x(?<address>[0-9A-Fa-f]{1,8}) size=(?<size>\d+) signed=(?<signed>[01]) " +
            @"scale=(?<scale>\S+) offset=(?<offset>\S+) rate=(?<rate>\d+)Hz unit=(?<unit>.*)$")]
        public static partial Regex Current();

        [GeneratedRegex(@"^(?<name>.+): 0x(?<address>[0-9A-Fa-f]{1,8}) size=(?<size>\d+) (?<rate>\d+)Hz unit=(?<unit>.*)$")]
        public static partial Regex Legacy();

        public static uint Address(Match m) => uint.Parse(m.Groups["address"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        public static int Size(Match m) => int.Parse(m.Groups["size"].Value, CultureInfo.InvariantCulture);
        public static int Rate(Match m) => int.Parse(m.Groups["rate"].Value, CultureInfo.InvariantCulture);
        public static bool TryNumber(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
