using SAE.J2534;

namespace LotusECMLogger.Services
{
    /// <summary>
    /// Represents a single OBD-II parameter reading with primitive types
    /// </summary>
    public record VehicleParameterReading
    {
        public required string Name { get; init; }
        public required string Value { get; init; }
        public required string Unit { get; init; }

        /// <summary>The module the value came from: <see cref="VehicleModules.Ecm"/> unless set.</summary>
        public string Module { get; init; } = VehicleModules.Ecm;
    }

    /// <summary>The modules the vehicle information tab reads.</summary>
    public static class VehicleModules
    {
        public const string Ecm = "ECM";

        /// <summary>The transmission, read at the second OBD-II ECU slot (0x7E1/0x7E9).</summary>
        public const string Tcu = "TCU";
    }

    public interface IVehicleInfoService
    {
        /// <summary>
        /// Loads vehicle information from the engine ECU, then the TCU's identification. A TCU that
        /// cannot be read adds one <see cref="VehicleModules.Tcu"/> row saying why, and never fails
        /// the load.
        /// </summary>
        /// <returns>The engine's readings, then the TCU's</returns>
        List<VehicleParameterReading> LoadVehicleData();
    }
}