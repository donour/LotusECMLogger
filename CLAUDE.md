# LotusECMLogger - Project Documentation

## Project Overview

**LotusECMLogger** is a free, open-source diagnostic and logging tool specifically designed for Lotus sports cars. It provides real-time monitoring, logging, and diagnostic capabilities through OBD-II communication.

### Key Capabilities
- Real-time monitoring and CSV logging of engine and vehicle parameters via OBD-II (Mode 01 and Lotus Mode 22)
- High-speed logging of internal ECU channels, memory access and live calibration tuning over CCP (T6, 2011+)
- ECU coding configuration reading and modification
- Vehicle information retrieval (VIN, ECU details via OBD Mode 09), VIN write, dyno mode and learned data reset (OBD Mode 0x11)
- Trouble codes, freeze frames and an emissions pre-check
- ABS/ESP diagnostics, and a passive raw CAN monitor
- Flash snapshots, CRP containers, the HC08 TPS patch, and calibration flashing through the external EFI_PROT

### Technology Stack
- **.NET 10** (`net10.0-windows7.0`, Windows Forms, x86 only because the J2534 DLLs are 32-bit)
- **C# 14** (the SDK default) with nullable reference types enabled
- **J2534-Sharp.Core** 2.0.4 for hardware communication; `Services/Broker/J2534SharpBackend` checks each of its results
  and turns a failure into a `J2534AdapterException` (an `IOException`), so callers catch `IOException` alone
- **Vortice.Direct2D1 / Vortice.DXGI** 3.8.3 for the Live Tuning tab's graphs (GDI+ fallback)
- **System.Text.Json** for configuration management
- **ISO 15765 (ISO-TP)**, **CCP 2.1** and raw CAN over CAN-bus

## Project Structure

| Project | Purpose |
|---|---|
| `LotusECMLogger` | The WinForms app: `Controls/` (tabs and dialogs), `Services/` (protocols and logic), `Models/`, `config/` (JSON presets, symbol catalogs, A2L files, copied to the output) |
| `CrpTools` | CRP container pack/unpack library |
| `CrpCli` | Command line over `CrpTools`: `unpack`, `convert` (CPT to CRP), `create` |
| `Hc08Tools` | HC08 TPS table patch library |
| `A2lTool` | Drafts and checks A2L files and axis inputs |
| `CcpSimulator` | Firmware-backed fake T6 ECU over CCP; see its `README.md` |
| `LotusECMLogger.Tests` | xUnit tests of the app, including UI tests and the broker against a fake adapter |
| `LotusECMLogger.Ccp.Tests` | xUnit tests of CCP, high-speed logging, A2L and tuning against the simulator |
| `Installer` | WiX MSI project (x86, per-machine, Program Files (x86)); built by Release solution builds only |

`A2lTool`, `CcpSimulator` and `LotusECMLogger.Ccp.Tests` compile app sources as linked files, so anything they link
(`Services/Ccp`, `Services/A2l`, `Services/Tuning`, the high-speed logger and symbol catalog) must not depend on WinForms
or J2534.

### Build and Test

```
dotnet build LotusECMLogger.sln -c Release /p:Platform=x86
dotnet test LotusECMLogger.Tests -c Release
dotnet test LotusECMLogger.Ccp.Tests -c Release
dotnet build Installer -c Release     # just the installer: Installer\bin\Release\LotusECMLogger-<version>-x86.msi
```

A Release build of the solution also builds the installer (Windows only); Debug builds skip it. The version lives in
`Directory.Build.props` and is shared by the app and the installer; a tag build overrides it from the tag. The
installer is built with the [WiX Toolset](https://wixtoolset.org/) SDK, restored from NuGet; to open it in Visual
Studio, install FireGiant's free [HeatWave](https://www.firegiant.com/heatwave/) extension. Because
it installs under Program Files, the app must write only under `Documents\LotusECMLogger` (`LoggerPaths`) or
`%LOCALAPPDATA%`, never beside the executable or in the working directory.

The tests run without `/p:Platform=x86`, as in CI (`.github/workflows/dotnet-build.yml`), because an x86 test host needs
the x86 runtime. Pushing a `v*.*.*.*` tag publishes a release with the zip, the MSI and its `.sha256`.

## Key Components

### Core Communication Components

#### J2534LoggingService
The OBD-II logger:
- Holds the adapter on a DeviceExclusive broker lease while it logs, and drives its own ISO 15765 channel
- Background thread sends requests in batches of five and drains replies with zero-timeout reads; the owner wants this
  busy-wait loop kept as it is
- A second thread writes the CSV through `DiscoveringSampleSink`, from a bounded queue: rows past it are dropped and
  counted (`DroppedRows`, shown in red on the tab), never waited for
- Polls every ECU in a `MultiECUConfiguration`, prefixing reading names with the ECU when there is more than one
- Passes data and errors to `OBDLoggerControl` through callbacks
- The ABS is another ECU in the configuration (`lotus-ecm-abs.json`): its `Mode21Request` (KWP `21 04`) goes out on an
  interval with one in flight, through `Mode21Poller`, not in the batches. `AbsLiveRecord` decodes the reply, and every
  row carries the latest values, NaN (blank) once stale; ABS failures never end the log

#### Iso15765Service
OBD-II and Lotus services (Modes 01, 02, 03/07/0A, 04, 09, 0x11, 0x13, 0x3B):
- Builds requests and parses replies; the adapter does the ISO-TP framing, and the link matches replies and timeouts
- Runs over an `IDiagnosticLink` to one ECU; `ReadDtcs` and `ClearDiagnosticInformation` work on any link's ECU (ECM 0x7E0/0x7E8 or TCU 0x7E1/0x7E9), while every other method assumes the ECM. `J2534DtcService` reads the engine and then the TCU on separate links, one open at a time

#### J2534Broker (Services/Broker)
The one owner of the J2534 adapter; design and status in `J2534-session-broker-plan.md`:
- Design A: one device, a shared ISO 15765 channel and a shared raw CAN channel, opened on first use; the device closes
  with the last lease. Leases: Shared, EcuExclusive(ecu), DeviceExclusive, DeviceReleased; a refusal is an immediate
  `BrokerBusyException` naming the holder.
- Services take an `ILinkProvider`: `J2534Broker.Shared.Links(holder)` or `.EcuExclusiveLinks(ecu, holder)` (a lease
  per link). Each one-shot service's `(J2534Broker)` constructor holds its lease choice.
- The ISO reader blocks in the DLL only for a request already sent and only while no other DLL call waits
  (`DllCallers`): the DLL holds one lock through a blocking read. ISO sends are spaced 5 ms apart while CAN is open.
- Tests run against `LotusECMLogger.Tests/Fakes/FakeJ2534Backend.cs` (DLL lock, 10 filters per channel).
- The OBD logger holds DeviceExclusive ("OBD-II logging") and drives its own channel; its loop is unchanged.
- CCP: `BrokerCcpTransport` (Shared, "the CCP session", its CAN link naming the ECM) under `CcpSessionHost`; the CAN
  reader polls at 1 ms only while a CRO awaits its CRM. Keep it out of `Services/Ccp`: the simulator and A2lTool
  compile that folder without the broker.
- ABS: KWP reads and passive telemetry (0xA2/0xA4/0xA8) are Shared; actuation and the bleed hold EcuExclusive(ABS);
  the connection probe and the bus sniff hold DeviceExclusive on their own channel.
- `CanBusMonitor` (the CAN Monitor tab) also holds DeviceExclusive, on a channel that receives 11- and 29-bit IDs.
- `J2534SharpBackend` is the only code that opens a J2534 device; nothing calls the DLL directly.
- UI: controls disable their adapter buttons from `Controls/AdapterAvailability` (`Blocked` while someone else holds
  DeviceExclusive/DeviceReleased), not from flags pushed by MainWindow. `T6EFlasher` holds DeviceReleased while
  EFI_PROT runs. Still to do: Phase 8 (device selection).

#### LiveDataReading
Data model class:
- Represents parsed OBD parameter
- Contains name, float value, long value, source ECU
- Static `ParseCanResponse()` decodes Mode 01/09/22 replies from the PID tables in `ObdPidDecoders`, and AEM UEGO replies

### Configuration System

#### MultiECUConfiguration / MultiECUConfigurationLoader
What the OBD-II logger runs: a list of `ECURequestGroup`s (an `ECUDefinition` with its requests). The loader reads
`config/obdLogger/*.json` in either format, multi-ECU or the older single-ECU one, which it converts.

#### OBDConfiguration / OBDConfigurationLoader
The older single-ECU format:
- ECM header (4 bytes) and a list of `IOBDRequest` objects (`Mode01Request`, `Mode22Request`; `Mode21Request` only in the multi-ECU format)
- `IntArrayByteConverter` for JSON byte arrays, also used by the multi-ECU loader

### ECU Coding System

#### T6eCodingDecoder
Sophisticated bit-level decoder:
- Decodes 64-bit ECU coding field (two 4-byte arrays)
- Supports 40+ vehicle configuration options
- Boolean flags, multi-bit fields, numeric ranges
- `GetValidationIssues()` checks the firmware's own consistency rules; it does not cover every model
- Both property-based and dictionary-based access patterns

#### J2534EcuCodingService
ECU coding service:
- Mode 22 requests for coding read (PIDs 0x0263 low word, 0x0264 high word)
- Raw CAN writing for coding updates: the same eight bytes to 0x500 through 0x505, under EcuExclusive(ECM)
- Creates T6eCodingDecoder from responses


### HC08 TPS Patching (Hc08Tools library)

C# port of `hc08_tps_sync.py`. Neither that script nor its spec (`HC08_TPS_firmware_update.md`, which the code comments
cite) is in this repository; the spec's test vectors are reproduced in the tests.
- `Hc08TpsPatcher.Analyze(prog, cal)`: pure function; runs all safety checks and builds a re-verified patched PROG in memory
- `Hc08TpsPatcher.Apply(path, analysis, backup)`: timestamped backup + atomic replace; refuses if the file changed since analysis
- `Hc08TpsProfiles.Known`: per-firmware table locations keyed by calibration ID (only C132E0278 so far)
- Deliberate divergence from the Python/spec: an rpm axis mismatch is not an error. The CAL axis is converted to HC08 units (never copied raw) and written over the HC08 axis, then the tables are compared on it. Both axes, and the converted one, must be strictly increasing
- UI: `Hc08TpsPatchDialog` (Tools > HC08 TPS Table Patch…); tests: `Hc08TpsPatcherTests` (synthetic images reproduce the spec's vectors)

### A2L tables (CCP live tuning, Phase 6)

`LotusECMLogger/Services/A2l` reads and drafts ASAP2 files; the design and status are in `CCP-client-plan.md` §4 and §6.
- **`A2lGenerator`** drafts an A2L from a build's symbol catalog:
  - `CAL_x` + `CAL_x_X_*`/`CAL_x_Y_*` become a CURVE/MAP with COM_AXIS, `ROW_DIR` (X fastest, as the firmware's
    `lut[y * size_x + x]`);
  - every axis is `NO_INPUT_QUANTITY`; inputs are added by hand after checking the decompile.
- **`A2lTool generate <build>… --out-dir LotusECMLogger/config/a2l`** writes the files (it keeps existing ones unless
  `--force`). **`A2lTool check <file>`** lists what the app will refuse.
- **`A2lParser`** is a tolerant subset reader built on a generic `/begin … /end` tree. **`A2lLayout.Resolve`** turns
  items into `A2lCalibrationItem`s (`CellAddress(x, y)`, axes, conversion). Anything unsupported is unavailable with
  a reason and never defaulted. Conversions without an inverse are read-only.
- **`A2lFormula`** evaluates FORM formulas, including C bit operators.
- **Tests:** `LotusECMLogger.Ccp.Tests/A2lTests.cs` pins the map layout against two firmware lookups.
- **Axis inputs (`AxisInputs`):** `A2lTool extract-inputs <decompile.c> <build> --out-dir LotusECMLogger/config/a2l`
  drafts `<build>.inputs.csv` from the decompile's lookup calls. These are raw expressions as the lookup sees them,
  mask included, kept only where every non-constant call site agrees. Locals are followed to the one variable they
  hold (through trivial getters, ignoring constant defaults and fallbacks) and `DAT_` globals are named by address;
  the `note` column says when. A local the ECU clamps at its maximum is left unmasked (the cursor clamps at the axis
  end; a mask would wrap). Draft from the `t6-patch` decompiles; when the catalog has renamed symbols since the
  decompile, pass `--aliases <the catalog the decompile was named from>` so its names are read by address
  (`git show <rev>:LotusECMLogger/config/highSpeedLogger/database/<build>.csv`). Review the file, then regenerate;
  the generator turns each row into an InputQuantity (a VIRTUAL measurement for an expression).
- **Shared definitions:** `CcpBuildProfile.Catalog` names the build whose catalog, A2L, inputs and `EcuLoadMap` a build
  uses. C132E0077 runs B132E0091's program, so it uses B132E0091's. Look definitions up by `Catalog`, but decide whether
  a calibration belongs on an ECU (live sync, recording) by `Build`.
- **Catalog updates:** a renamed or moved symbol breaks presets that name it. Remap preset channels by their old
  address, and regenerate the inputs (with `--aliases`) and the A2L; `HighSpeedLogGoldenTests` checks the presets.
- **`A2lTool check <a2l> --image <.bin or .CRP>`** also checks the A2L against a real calibration (EPK, segment) and
  lists axes whose points decrease in it.
- **`Services/Tuning/CalibrationImage`** (Phase 6b) is the calibration file being edited:
  - offset = address − CAL_base; it loads raw, CRP-chunk, 64 KB Snapshots and `.CRP` files and saves the same
    layout back (Save As only, never over the source, backing up an existing target);
  - A2L-based physical/raw cell edits are atomic undo steps, refusing read-only items, out-of-limit values,
    decreasing axis points and the CCP enable byte;
  - `Changed` reports the byte spans each edit, undo and redo touched.
- **`Services/Tuning/LiveTuningSession`** (Phase 6c) keeps ECU calibration RAM in step with an image over the shared
  `CcpMaster`:
  - it reads and compares on start (send the file / take the ECU's values), then writes every image change in Live
    mode, or on Apply in Hold mode, as read-back-verified runs;
  - a checksum before each batch catches changes made outside the session, and any failure stops sync until a
    refresh;
  - the enable byte is never written; sending a whole file needs the engine off.
- **Recording and replay** (`Services/Tuning/Recording`, Phase 6f; `CCP-client-plan.md` §4):
  - `TuningRecorder` logs every A2L axis input (and a preset's channels) with its own `HighSpeedLogService`, records
    live sync's verified writes (`LiveTuningSession.Written`) in `X.edits.csv`, and saves `X.cal-start.bin` and
    `X.cal-end.bin`. While it runs it is the live cursor's value source (`IRawValueSource`), so no per-table watch;
  - every high-speed log's preamble has a `# channel:` line per channel (`LoggedChannel`: address, size, signedness,
    scale, offset) and `# build:`, so values turn back into exact raw values;
  - `TuningRecording` reads a log back as per-channel change series; `ReplayCalibration` is the calibration at time t
    (start snapshot plus the writes so far); `CellActivity` is a table's time per cell, split by the lookup's bilinear
    weights on the axes of each moment;
  - `TableInputs` resolves a table's bound inputs once and samples them from any `IRawValueSource`.

### UI Components

#### MainWindow - Pages and sidebar
The pages are tabs of `mainTabControl` (Live Tuning and CAN Monitor are added in `MainWindow.cs`, the rest in the
designer), whose row of tabs is hidden: `MainWindow.Navigation.cs` puts a `PageSidebar` (grouped list, drawn by
itself into a back buffer) on the left and a one-line `PageHeader` above the pages. `MainWindow.Pages.cs` lists every
page and sub-page as an `AppPage` by key, and `ShowPage(key)` opens one; tests open pages that way, not by tab. The
tab control is the one record of the open page: the sidebar and header follow its `SelectedIndexChanged`. Pages
with their own sub-tabs (Performance History, Trouble Codes, Live Tuning, ABS) keep one row; none nests deeper.
1. **Vehicle Information**: VIN, calibration ID, CVN (hex), octane scalers per cylinder, then the TCU's Mode 09 identification (VIN, cal ID, CVN, ECU name) at 0x7E1/0x7E9 in its own list group (`VehicleParameterReading.Module`; a silent or refusing TCU is one Status row after a 1.5 s probe, never a failed load); an HS LOGGER indicator from a CCP probe; Set VIN (Mode 0x3B), Dyno Mode (Mode 0x2F) and Adaptations Reset (Mode 0x11) buttons
2. **Performance History**: Variant-aware Evora Mode 22 0x03xx reader with Overview, Usage, and Events subtabs
3. **High-Speed Log**, **OBD-II Logger** and **OBD-II Log Setup**: the sidebar's Logging group
4. **ECU Coding**: Vehicle configuration bit field editor
5. **Diagnostic Trouble Codes**: Read stored (Mode 03), pending (Mode 07), and permanent (Mode 0A) codes from the engine ECU and the TCU at the standard second OBD-II ECU slot (0x7E1/0x7E9; an absent TCU degrades to "not available"), with a Module column; read the engine freeze frame (Mode 02) captured when a code set — triggering DTC plus decoded parameters, raw hex for undecoded PIDs; clear engine codes and freeze frames (Mode 04) and clear TCU codes with a separate button, each with confirmation. A second sub-tab reads the Lotus service 0x13 list (`J2534Mode13DtcService`, engine only)
6. **Emissions**: OBD-II inspection pre-check (`IEmissionsService` / `J2534EmissionsService`): readiness monitors with support and completion since clear (PID 0x01) and this drive cycle (PID 0x41), MIL, OBD standard, since-cleared counters, stored/pending/permanent DTCs, VIN. `EmissionsCheckEvaluator` judges the read against California Smog Check or federal I/M rules by model year (decoded from the VIN, user-overridable), citing BAR's OBD Test Reference and 40 CFR 85.2207/85.2222; California's "Modified Software" check compares Cal ID / CVN against `StockSoftwareCatalog` (`config/stock_software.json`, ships empty because BAR's list is unpublished); pure decoding lives in `EmissionsDecoder`
7. **Snapshots**: One-shot `.bin` downloads of T6 (2011+) flash regions (Learned Data, Calibration, Program) over the shared CCP session (`CcpFlashSnapshot`, `T6FlashRegion`); each read is checked against the ECU's own BUILD_CHKSUM of the region before it is saved, and the button cancels a running download
8. **Live Tuning**: CCP 2.1 master UI on the shared `CcpSessionHost`. `CcpControl` holds connect/identify (slave ID, version, resources, build from the calibration ID, CAL RAM range) above five sub-tabs and a shared log: **Memory** (read to hex/`.bin`, checksum or byte-level diff against a file with symbol/table-cell names, guarded calibration-RAM writes via `CcpCalibrationWriter` and Restore Backup), **Calibration** (`CcpTuningPanel`, modelled on the owner's RaiderLite editor: open a calibration file with its `config/a2l` A2L, browse items in a tree of A2L GROUPs (`CalibrationTree`), edit in `CalibrationGrid` with a fine/coarse/value toolbar (`StepField`), multiply, interpolate both/vertical/horizontal, smooth, revert, paste and undo, beside a Direct2D graph (`Controls/Plotting`: lines or a 3D surface, GDI+ fallback), Save As, and live sync to the ECU through `LiveTuningSession`; while Calibration is selected the CCP header shrinks to its button row and the log to a one-line strip, giving the editor most of the window; a live cursor (`LiveCursor`, Phase 6e) streams each table's bound axis inputs over DAQ and marks where the ECU is reading it in the grid and graph; an ECU load strip (`EcuLoadMonitor`, Phase 6g; `Services/Tuning/EcuLoad.cs`) shows the firmware's own main-loop and 2 kHz-interrupt timings and stack watermark from per-build addresses (`EcuLoadMap`), with Reset maxima; Record logs a replayable session (`TuningRecorder`, which also logs the ECU load channels) that also feeds the cursor, and Open Recording replays one: a timeline (`ReplayTimeline`) to play or seek, the calibration and cursor as they were, and Cells read shading each cell by time spent there), **Variables** (`CcpVariablesPanel`: catalog joined with the ECU's variable table, live DAQ watch, read once), **Traffic** (`CcpTrafficPanel`: session counters and latency, DAQ list owners, decoded command trace), **Self-Test** (`CcpSelfTestPanel`: read-only `CcpSelfTest` checklist with a saved text report). The session is shared with the High-Speed Log tab, Snapshots, Erase Model Info and the Vehicle Info probe. `CcpControlUiTests` drives the tab end to end against the simulator; design and status in `CCP-client-plan.md`
9. **ABS**: Bosch ESP8 over KWP2000 at 0x6F4/0x6F5 (`IAbsService` / `J2534AbsService`, `AbsKwpSession`) with sub-tabs Module & Faults, Live State, Telemetry (passive, optional CSV) and Pump & Valves (untested actuation and bleeding). Services that change persistent module state are left out on purpose
10. **CAN Monitor**: passive raw CAN capture (`CanBusMonitor`, DeviceExclusive "the CAN bus monitor", 11- and 29-bit, never transmits) in `CanMonitorControl`: a scrolling log or one row per ID (latest data, count, mean period), an arbitration-ID filter (`CanIdFilter`: hex IDs and ranges, `!` to hide, e.g. `7E0-7EF, !0A2`) applied to past and new frames, pause, and CSV export of the filtered log; tests in `CanBusMonitorTests`

#### EcuCodingControl
ECU coding editor:
- Read/write button handlers
- Dynamic UI generation from decoder options
- Change tracking and modification, with invalid combinations highlighted
- Backup creation before writes (`coding_backup_<timestamp>.txt` in the current directory, not `LoggerPaths`)

#### VehicleInfoControl
Vehicle information display:
- Loads off the UI thread through `VehicleInfoService`, then probes for CCP
- ListView grouped by module (ECM, TCU)
- Hosts Set VIN (`SetVinDialog`), Dyno Mode (`J2534DynoModeService`) and Adaptations Reset (`J2534ObdResetService`), each
  with its warnings

#### Tools Menu
`T6EFlasher`, `EraseModelInfoDialog` (CCP; per-build addresses in `config/coding/codingCommands.json`),
`CrpUnpackerDialog`, `CrpCreatorDialog` and `Hc08TpsPatchDialog`. The in-app guide is `HelpDialog`; the README has the
user documentation and the developer TODO list.
