using System.Text.Json;
using System.Text.Json.Serialization;
using LotusECMLogger.Services;

namespace LotusECMLogger
{
    /// <summary>
    /// JSON structure for multi-ECU configuration file
    /// </summary>
    public class MultiECUConfigurationJson
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// List of ECU groups (new multi-ECU format)
        /// </summary>
        public List<ECUGroupJson>? Ecus { get; set; }

        /// <summary>
        /// Legacy single-ECU header (for backward compatibility)
        /// </summary>
        [JsonConverter(typeof(IntArrayByteConverter))]
        public byte[]? EcmHeader { get; set; }

        /// <summary>
        /// Legacy single-ECU requests (for backward compatibility)
        /// </summary>
        public List<OBDRequestJson>? Requests { get; set; }

        /// <summary>
        /// Determine if this is a multi-ECU configuration
        /// </summary>
        [JsonIgnore]
        public bool IsMultiECU => Ecus != null && Ecus.Count > 0;
    }

    /// <summary>
    /// JSON structure for an ECU group
    /// </summary>
    public class ECUGroupJson
    {
        public string Name { get; set; } = "ECU";
        public uint RequestId { get; set; } = 0x7E0;
        public uint ResponseId { get; set; } = 0x7E8;
        public List<OBDRequestJson> Requests { get; set; } = [];
    }

    /// <summary>
    /// Loads multi-ECU configurations from JSON files with backward compatibility
    /// </summary>
    public static class MultiECUConfigurationLoader
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip
        };

        /// <summary>
        /// Load configuration from JSON file (auto-detects legacy vs multi-ECU format)
        /// </summary>
        public static MultiECUConfiguration LoadFromFile(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException($"Configuration file not found: {filePath}");

            try
            {
                var jsonText = File.ReadAllText(filePath);
                var jsonConfig = JsonSerializer.Deserialize<MultiECUConfigurationJson>(jsonText, JsonOptions);

                if (jsonConfig == null)
                    throw new InvalidOperationException("Failed to deserialize configuration file");

                return ConvertFromJson(jsonConfig);
            }
            catch (JsonException ex)
            {
                throw new JsonException($"Invalid JSON in configuration file '{filePath}': {ex.Message}", ex);
            }
        }

        private const string ConfigSubDir = "config\\obdLogger";

        /// <summary>
        /// Get list of available configuration files
        /// </summary>
        public static List<string> GetAvailableConfigurations()
        {
            var configs = new List<string>();

            // Try working directory first
            if (Directory.Exists(ConfigSubDir))
            {
                var files = Directory.GetFiles(ConfigSubDir, "*.json");
                configs.AddRange(files.Select(f => Path.GetFileNameWithoutExtension(f)));
            }

            // Try relative to executable if nothing found
            if (configs.Count == 0)
            {
                var exeDir = AppDomain.CurrentDomain.BaseDirectory;
                var exeConfigDir = Path.Combine(exeDir, ConfigSubDir);
                if (Directory.Exists(exeConfigDir))
                {
                    var files = Directory.GetFiles(exeConfigDir, "*.json");
                    configs.AddRange(files.Select(f => Path.GetFileNameWithoutExtension(f)));
                }
            }

            // Configurations saved from the Logging Config editor; one named like a shipped one replaces it.
            if (Directory.Exists(LoggerPaths.UserObdConfigDirectory))
            {
                var saved = Directory.GetFiles(LoggerPaths.UserObdConfigDirectory, "*.json")
                    .Select(f => Path.GetFileNameWithoutExtension(f))
                    .Where(name => !configs.Contains(name, StringComparer.OrdinalIgnoreCase));
                configs.AddRange(saved);
            }

            return configs;
        }

        /// <summary>
        /// Load configuration by name from config directory
        /// </summary>
        public static MultiECUConfiguration LoadByName(string configName)
        {
            // A configuration saved from the Logging Config editor replaces a shipped one with the same name
            var configFile = Path.Combine(LoggerPaths.UserObdConfigDirectory, $"{configName}.json");
            if (File.Exists(configFile))
            {
                return LoadFromFile(configFile);
            }

            // Then the shipped ones: config directory first (working directory)
            configFile = Path.Combine(ConfigSubDir, $"{configName}.json");
            if (File.Exists(configFile))
            {
                return LoadFromFile(configFile);
            }

            // Try relative to executable
            var exeDir = AppDomain.CurrentDomain.BaseDirectory;
            configFile = Path.Combine(exeDir, ConfigSubDir, $"{configName}.json");
            if (File.Exists(configFile))
            {
                return LoadFromFile(configFile);
            }

            throw new FileNotFoundException($"Configuration '{configName}' not found in {ConfigSubDir}");
        }

        /// <summary>
        /// Convert JSON structure to MultiECUConfiguration
        /// </summary>
        private static MultiECUConfiguration ConvertFromJson(MultiECUConfigurationJson jsonConfig)
        {
            var config = new MultiECUConfiguration
            {
                Name = jsonConfig.Name,
                Description = jsonConfig.Description
            };

            if (jsonConfig.IsMultiECU)
            {
                // New multi-ECU format
                foreach (var ecuJson in jsonConfig.Ecus!)
                {
                    var ecuDef = new ECUDefinition
                    {
                        Name = ecuJson.Name,
                        RequestId = ecuJson.RequestId,
                        ResponseId = ecuJson.ResponseId
                    };

                    var group = new ECURequestGroup
                    {
                        ECU = ecuDef,
                        Requests = ConvertRequests(ecuJson.Requests)
                    };

                    config.ECUGroups.Add(group);
                }
            }
            else if (jsonConfig.Requests != null)
            {
                // Legacy single-ECU format - convert to multi-ECU
                var header = jsonConfig.EcmHeader ?? [0x00, 0x00, 0x07, 0xE0];
                uint requestId = (uint)((header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3]);
                uint responseId = requestId + 8;

                var ecuDef = new ECUDefinition
                {
                    Name = "ECM",
                    RequestId = requestId,
                    ResponseId = responseId
                };

                var group = new ECURequestGroup
                {
                    ECU = ecuDef,
                    Requests = ConvertRequests(jsonConfig.Requests)
                };

                config.ECUGroups.Add(group);
            }

            ValidateTimedRequests(config);
            return config;
        }

        /// <summary>
        /// Refuses Mode21 requests that could only waste bus time: a record nothing here decodes, or the same one twice.
        /// </summary>
        private static void ValidateTimedRequests(MultiECUConfiguration config)
        {
            var abs = ECUDefinition.ABS;
            var seen = new HashSet<byte>();
            foreach (var (ecu, request) in config.GetTimedRequests())
            {
                if (ecu.RequestId != abs.RequestId || ecu.ResponseId != abs.ResponseId || request.RecordId != AbsLiveRecord.RecordId)
                    throw new InvalidOperationException(
                        $"Mode21 request '{request.Name}' cannot be decoded. Only record 0x{AbsLiveRecord.RecordId:X2} of the ABS " +
                        $"module (request ID 0x{abs.RequestId:X3}, response ID 0x{abs.ResponseId:X3}) is supported.");
                if (!seen.Add(request.RecordId))
                    throw new InvalidOperationException($"Mode21 record 0x{request.RecordId:X2} is requested more than once.");
            }
        }

        /// <summary>
        /// Convert JSON requests to IOBDRequest objects
        /// </summary>
        private static List<IOBDRequest> ConvertRequests(List<OBDRequestJson> jsonRequests)
        {
            var requests = new List<IOBDRequest>();

            foreach (var jsonRequest in jsonRequests)
            {
                IOBDRequest request = jsonRequest.Type.ToLower() switch
                {
                    "mode01" => CreateMode01Request(jsonRequest),
                    "mode22" => CreateMode22Request(jsonRequest),
                    "mode21" => CreateMode21Request(jsonRequest),
                    _ => throw new InvalidOperationException($"Unknown request type: {jsonRequest.Type}")
                };

                requests.Add(request);
            }

            return requests;
        }

        private static Mode01Request CreateMode01Request(OBDRequestJson jsonRequest)
        {
            if (jsonRequest.Pids == null || jsonRequest.Pids.Length == 0)
                throw new InvalidOperationException($"Mode01 request '{jsonRequest.Name}' must have PIDs");

            return new Mode01Request(jsonRequest.Name, jsonRequest.Pids);
        }

        private static Mode22Request CreateMode22Request(OBDRequestJson jsonRequest)
        {
            if (!jsonRequest.PidHigh.HasValue || !jsonRequest.PidLow.HasValue)
                throw new InvalidOperationException($"Mode22 request '{jsonRequest.Name}' must have PidHigh and PidLow");

            return new Mode22Request(jsonRequest.Name, jsonRequest.PidHigh.Value, jsonRequest.PidLow.Value);
        }

        private static Mode21Request CreateMode21Request(OBDRequestJson jsonRequest)
        {
            if (!jsonRequest.RecordId.HasValue)
                throw new InvalidOperationException($"Mode21 request '{jsonRequest.Name}' must have a RecordId");

            int intervalMs = jsonRequest.IntervalMs ?? Mode21Request.DefaultIntervalMs;
            if (intervalMs is < Mode21Request.MinIntervalMs or > Mode21Request.MaxIntervalMs)
                throw new InvalidOperationException($"Mode21 request '{jsonRequest.Name}' must have an IntervalMs between " +
                    $"{Mode21Request.MinIntervalMs} and {Mode21Request.MaxIntervalMs}");

            return new Mode21Request(jsonRequest.Name, jsonRequest.RecordId.Value, intervalMs);
        }

        /// <summary>
        /// Save multi-ECU configuration to JSON file
        /// </summary>
        public static void SaveToFile(MultiECUConfiguration config, string filePath)
        {
            var jsonConfig = new MultiECUConfigurationJson
            {
                Name = config.Name,
                Description = config.Description,
                Ecus = []
            };

            foreach (var group in config.ECUGroups)
            {
                var ecuJson = new ECUGroupJson
                {
                    Name = group.ECU.Name,
                    RequestId = group.ECU.RequestId,
                    ResponseId = group.ECU.ResponseId,
                    Requests = []
                };

                foreach (var request in group.Requests)
                {
                    var jsonRequest = new OBDRequestJson
                    {
                        Name = request.Name,
                        Type = request switch
                        {
                            Mode01Request => "Mode01",
                            Mode22Request => "Mode22",
                            Mode21Request => "Mode21",
                            _ => "Unknown"
                        }
                    };

                    switch (request)
                    {
                        case Mode01Request mode01:
                            jsonRequest.Pids = mode01.PIDs;
                            break;
                        case Mode22Request mode22:
                            jsonRequest.PidHigh = mode22.PIDHigh;
                            jsonRequest.PidLow = mode22.PIDLow;
                            break;
                        case Mode21Request mode21:
                            jsonRequest.RecordId = mode21.RecordId;
                            jsonRequest.IntervalMs = mode21.IntervalMs;
                            break;
                    }

                    ecuJson.Requests.Add(jsonRequest);
                }

                jsonConfig.Ecus.Add(ecuJson);
            }

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            var jsonText = JsonSerializer.Serialize(jsonConfig, options);
            File.WriteAllText(filePath, jsonText);
        }
    }
}
