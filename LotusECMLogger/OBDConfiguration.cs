namespace LotusECMLogger
{
    /// <summary>
    /// Base interface for all OBD-II requests
    /// </summary>
    public interface IOBDRequest
    {
        /// <summary>
        /// OBD-II mode (0x01 for standard, 0x22 for manufacturer-specific)
        /// </summary>
        byte Mode { get; }
        
        /// <summary>
        /// Human-readable name for this request
        /// </summary>
        string Name { get; }
        
        /// <summary>
        /// Build the complete message bytes including ECM header
        /// </summary>
        /// <param name="ecmHeader">ECM header bytes</param>
        /// <returns>Complete message ready to send</returns>
        byte[] BuildMessage(byte[] ecmHeader);
    }

    /// <summary>
    /// Standard OBD-II Mode 0x01 request (supports multiple PIDs in one request)
    /// </summary>
    public class Mode01Request : IOBDRequest
    {
        public byte Mode => 0x01;
        public string Name { get; }
        public byte[] PIDs { get; }

        public Mode01Request(string name, params byte[] pids)
        {
            Name = name;
            PIDs = pids;
        }

        public byte[] BuildMessage(byte[] ecmHeader)
        {
            var message = new byte[ecmHeader.Length + 1 + PIDs.Length];
            Array.Copy(ecmHeader, 0, message, 0, ecmHeader.Length);
            message[ecmHeader.Length] = Mode;
            Array.Copy(PIDs, 0, message, ecmHeader.Length + 1, PIDs.Length);
            return message;
        }
    }

    /// <summary>
    /// Manufacturer-specific Mode 0x22 request (single PID per request)
    /// </summary>
    public class Mode22Request : IOBDRequest
    {
        public byte Mode => 0x22;
        public string Name { get; }
        public byte PIDHigh { get; }
        public byte PIDLow { get; }

        public Mode22Request(string name, byte pidHigh, byte pidLow)
        {
            Name = name;
            PIDHigh = pidHigh;
            PIDLow = pidLow;
        }

        public byte[] BuildMessage(byte[] ecmHeader)
        {
            var message = new byte[ecmHeader.Length + 3]; // mode + 2 PID bytes
            Array.Copy(ecmHeader, 0, message, 0, ecmHeader.Length);
            message[ecmHeader.Length] = Mode;
            message[ecmHeader.Length + 1] = PIDHigh;
            message[ecmHeader.Length + 2] = PIDLow;
            return message;
        }
    }

    /// <summary>
    /// KWP2000 ReadDataByLocalId (0x21) of a one-byte record ID, as the ABS module speaks. Unlike the other requests it
    /// is sent on an interval with one request in flight, not on every pass: see <see cref="Services.Mode21Poller"/>.
    /// </summary>
    public class Mode21Request : IOBDRequest
    {
        public const int DefaultIntervalMs = 200;
        public const int MinIntervalMs = 50;
        public const int MaxIntervalMs = 10_000;

        public byte Mode => 0x21;
        public string Name { get; }
        public byte RecordId { get; }

        /// <summary>The shortest time between two requests.</summary>
        public int IntervalMs { get; }

        public Mode21Request(string name, byte recordId, int intervalMs = DefaultIntervalMs)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(intervalMs, MinIntervalMs);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(intervalMs, MaxIntervalMs);
            Name = name;
            RecordId = recordId;
            IntervalMs = intervalMs;
        }

        public byte[] BuildMessage(byte[] ecmHeader) => [.. ecmHeader, Mode, RecordId];
    }

    /// <summary>
    /// Configuration for all OBD-II requests used in logging
    /// </summary>
    public class OBDConfiguration
    {
        /// <summary>
        /// ECM header for Lotus vehicles
        /// </summary>
        public byte[] ECMHeader { get; private set; } = [0x00, 0x00, 0x07, 0xE0];

        /// <summary>
        /// All OBD requests to be executed in sequence
        /// </summary>
        public List<IOBDRequest> Requests { get; } = new();

        /// <summary>
        /// Set ECM header (used by configuration loader)
        /// </summary>
        internal void SetECMHeader(byte[] header)
        {
            ECMHeader = header;
        }

        /// <summary>
        /// Load configuration from file
        /// </summary>
        /// <param name="configName">Configuration name (e.g., "lotus-default", "lotus-fast")</param>
        /// <returns>Loaded configuration</returns>
        public static OBDConfiguration LoadFromConfig(string configName)
        {
            return OBDConfigurationLoader.LoadByName(configName);
        }

        /// <summary>
        /// Load configuration from specific file path
        /// </summary>
        /// <param name="filePath">Path to JSON configuration file</param>
        /// <returns>Loaded configuration</returns>
        public static OBDConfiguration LoadFromFile(string filePath)
        {
            return OBDConfigurationLoader.LoadFromFile(filePath);
        }
        /// <summary>
        /// Build all messages ready for transmission
        /// </summary>
        /// <returns>Array of complete message bytes</returns>
        public byte[][] BuildAllMessages()
        {
            return Requests.Select(request => request.BuildMessage(ECMHeader)).ToArray();
        }

        /// <summary>
        /// Get requests of a specific type for batch sending
        /// </summary>
        /// <typeparam name="T">Request type to filter by</typeparam>
        /// <returns>Filtered requests</returns>
        public IEnumerable<T> GetRequests<T>() where T : class, IOBDRequest
        {
            return Requests.OfType<T>();
        }
    }
} 