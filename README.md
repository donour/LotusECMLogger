# LotusECMLogger

**LotusECMLogger** is a free, open-source logging and diagnostic tool designed specifically for Lotus sports cars. It supports both standard OBD-II Mode 01 and manufacturer-specific OBD-II Mode 22, enabling you to capture a wide range of engine and vehicle data.

With LotusECMLogger, you can log not only generic OBD-II parameters, but also Lotus-specific data such as variable cam control, knock control, and other advanced diagnostics. This makes it an invaluable tool for enthusiasts, tuners, and anyone interested in monitoring or troubleshooting their Lotus vehicle.

- **Supports OBD-II Mode 01**: Standard parameters like RPM, speed, coolant temperature, etc.
- **Supports OBD-II Mode 22**: Manufacturer-specific channels, including advanced Lotus data.
- **Performance history**: Read the Evora ECU's persistent usage histograms, standing-start results, top speeds/RPM, and retained low-oil/lateral-G events.
- **Capture Lotus-specific data**: Log unique parameters such as variable cam control, knock control, and more.
- **High-speed channel logging**: Stream internal ECU channels over CAN at up to 100 Hz per channel — far faster than OBD-II polling — with a searchable symbol catalog for picking channels and optional AEM X-Series wideband integration. Needs a calibration that enables the ECU's logger (see [CCP requirements](#ccp-requirements)).
- **ECU configuration & diagnostics**: Read and modify ECU coding, read and clear engine and transmission trouble codes (including pending, permanent, and the Lotus service 0x13 "all codes" list), read freeze frames, program the VIN, and reset learned/adaptive data.
- **Emissions pre-check**: Read every readiness monitor's support and status, the MIL, trouble codes, and the calibration ID and CVN, and judge them against California Smog Check or federal I/M rules before an inspection.
- **ABS/ESP diagnostics**: Read the Bosch ESP8 module's identification, coding and fault records, watch its 100 Hz wheel-speed broadcasts, read its internal state, and run the hydraulic bleed/test routines.
- **CAN bus monitor**: Passively capture every raw frame on the bus, filter by arbitration ID, and save the result to CSV.
- **Dyno mode**: Enable the ECU's diagnostic override to suppress faults from external systems (such as ABS) during dyno runs.
- **Memory snapshots**: Download the T6 ECU's learned-data, calibration, and program flash regions to binary files over CCP, each checked against the ECU's own checksum.
- **Live tuning (CCP)**: Read, checksum and write ECU memory, watch internal variables, and edit calibration tables live with the engine running - with a cursor showing where the ECU is reading each table, and recordings you can replay to see which cells were used.
- **Advanced T6e tools**: calibration flashing, CRP container pack/unpack, model-info erase for firmware migration, and the HC08 throttle-monitor TPS table patch.
- **Free and open source**: No cost, no restrictions, and community-driven development.

![GUI](screenshots/Screenshot-20261217.png)

## Requirements

- **Lotus Vehicle with CAN**: This should be any 2008+ model.
- **Windows 10 or 11 PC**: .NET 10 does not support Windows 7 or 8.1. The app is 32-bit, because J2534 drivers are. For Windows 11 on ARM, see the [OpenPort 2.0 setup guide](Windows_11_ARM_OpenPort_J2534_Setup_Guide.md).
- **.NET 10 Desktop Runtime (x86)**: Released builds are framework-dependent, so the 32-bit desktop runtime must be installed.
- **J2534-compliant Pass-Thru Device**: This is a widely supported industry standard. Beware cheap devices that are not standards compliant.

### Install

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (**x86**) if you don't have it. LotusECMLogger prompts with a download link if it's missing.
2. Install your adapter's J2534 driver from its maker. The installer does not include one.
3. Download `LotusECMLogger-<version>-x86.msi` from [Releases](https://github.com/donour/LotusECMLogger/releases) and run it. It installs to `Program Files (x86)\LotusECMLogger` and adds a Start menu shortcut.

To **upgrade**, run a newer installer: it replaces the installed version in one step (and puts the old one back if anything fails). An older installer won't install over a newer version. Logs, backups and saved logging configurations are kept in `Documents\LotusECMLogger` and survive upgrades and uninstalling. The release zip still works too: unzip it anywhere and run `LotusECMLogger.exe`.

Each release lists the installer's SHA-256 checksum and includes it as a `.sha256` file. To check a download in PowerShell, run `Get-FileHash .\LotusECMLogger-<version>-x86.msi -Algorithm SHA256` and compare the hash with the release page.

### CCP requirements

The High-Speed Log, Snapshots, the Live Tuning tab and Erase Model Info all talk to the ECU over CCP, the calibration protocol built into T6 engine ECU firmware from 2011 on. OBD-II logging and the other diagnostics do not need it. CCP needs no unlocked ECU, but the calibration must enable it on the CAN bus at the OBD-II port: `CAL_ccp_enable` must be `1`.

**Stock calibrations do not have it at 1.** The stock 2011 Evora NA and S calibrations (B132E0091, C132E0077) ship with `0` (off), and the stock Evora 400, GT430 and GT calibrations (C132E0271, A132E0263, C132E0278, E132E0288) with `2`, which selects a second CAN bus that is not at the OBD-II port. A stock car therefore does not answer: the first step is to flash a calibration with the value set to `1`. It cannot be turned on over CCP, and the Live Tuning editor refuses to change it, so set it in your calibration editor. **Test Connection** on the High-Speed Log tab, or the HS LOGGER indicator on Vehicle Information, shows whether the ECU answers.

## Supported Adapters

LotusECMLogger should work with any J2534-compliant pass-thru device connected via USB. Popular options include:

- **Tactrix OpenPort 2.0**: (discontinued) A widely used J2534 device known for its reliability and performance.
- **TopDon RLink X3**: Requires J2534 driver download from TopDon

## Known Incompatible Adapters

- **GO-DIAG GD101**: Low-cost device. Known to have driver issues and is not recommended.

## Using Features Together

The app opens the J2534 adapter once and shares it between features, so most of them work at the same time: a connected CCP session (the Live Tuning tab, High-Speed Log, Snapshots) alongside DTC reads, vehicle information, the emissions check and ABS telemetry, for example. A few need more:

- **OBD-II logging**, the **CAN Monitor**, the ABS **Test Connection** and **Sniff Bus**, and the **T6E Calibration Flasher** need the whole adapter. While one runs, the other features' buttons are greyed out, and starting one while anything else is using the adapter is refused with the name of what is in the way.
- **Operations that change an ECU** hold that ECU to themselves while they run: clearing engine or transmission trouble codes, writing the VIN or ECU coding, the learned-data reset, dyno mode, and ABS pump/valve actuation and bleeding. They are refused while something else is talking to that ECU (for example a connected CCP session blocks an engine DTC clear, but not a transmission one), and the message says what to stop.

## Output Files

Every logger writes beneath one folder — `Documents\LotusECMLogger` — with per-mode, timestamped file names: `HighSpeed_<timestamp>.csv`, `LiveData_<timestamp>.csv`, and `ABS_Telemetry_<timestamp>.csv`. Memory snapshots default to the same folder as `.bin` files. The Live Tuning tab saves a backup before every write in `ccp-backups`, and tuning recordings in `recordings`. The backup made before an ECU Coding write (`coding_backup_<timestamp>.txt`) goes there too, and logging configurations saved from the *Logging Config* editor go in its `config\obdLogger` folder; one saved under the name of a shipped configuration is used in its place. A CAN Monitor capture goes wherever you choose in its **Save CSV…** dialog. If the application hits an unexpected error it also drops a `crash_<timestamp>.txt` report in `Documents\LotusECMLogger` and, where the fault is recoverable, keeps running rather than closing.

## User Interface Features

LotusECMLogger provides a tabbed interface with specialized tools for different diagnostic and logging tasks.

### Vehicle Information
The Vehicle Information tab retrieves static and learned data from the ECU. It queries OBD-II Mode 09 for identification data — VIN, ECU name, calibration ID, and calibration verification number (displayed as hex) — and Mode 22 for per-cylinder octane scaler values, which indicate how much knock-based fuel correction has been accumulated for each cylinder. It then asks the transmission control unit (TCU) for its own Mode 09 identification (VIN, calibration ID, CVN, ECU name) at the standard second OBD-II ECU slot (0x7E1/0x7E9), the same address the trouble-code tab uses, and lists it in its own group; a car with no TCU, or one that does not answer there, shows a single "not available" row and takes about a second and a half longer to load. An aftermarket device on that address, such as an AEM wideband, can answer instead, so check the ECU name. After a load, the tab probes the ECU over CCP and shows an **HS LOGGER indicator**: whether the ECU answers over CCP, which the High-Speed Log, Snapshots and the Live Tuning tab need (see [CCP requirements](#ccp-requirements)).

The tab also hosts three operations:

- **Set VIN** — Opens a dialog that programs a new VIN using OBD-II Mode 0x3B. The Lotus firmware only allows positions 4–17 to be rewritten (the `SCC` WMI is fixed), validates the entry as you type, and requires the engine to be off; the result is verified by reading the VIN back after programming.
- **Dyno Mode** — Enables the ECU's diagnostic override (OBD-II Mode 0x2F), which inhibits fault reactions triggered by external systems such as ABS. This is useful on a chassis dyno, where driven and undriven wheels turning at different speeds would otherwise raise faults and trigger torque intervention. Dyno mode is not persistent — it clears when the vehicle is powered off, and there is no explicit disable command, so cycle the ignition to return to normal operation. Only enable it on a dyno or during controlled testing: suppressing ABS-related faults on the road removes safety interventions.
- **Adaptations Reset** — Performs an OBD-II Mode 0x11 reset to clear adaptive learning values (octane scalers, knock retard, alpha-N load trim, torque-to-throttle scaling, per-bank fuel trim, and idle learning), which may be necessary after certain repairs or modifications.

### Performance History
The Performance History tab reads the persistent statistics published by Evora engine firmware through Mode 22 PIDs 0x0300–0x0361. Its **Overview** shows total engine runtime, recorded distance where the firmware provides it, standing-start counts and fastest/latest 0–100 and 0–160 km/h results. **Usage** presents the ECU's time-at-throttle, RPM, road-speed, coolant-temperature, and lateral-acceleration histograms. **Events** combines the five highest RPM and road-speed records with the three retained low-oil-pressure and high-lateral-G events, including the speed, RPM, peak lateral acceleration, and engine-runtime timestamp stored with each event.

The exact layout differs between the analysed B132E0091 (S1), C132E0271 (Evora 400), C132E0278 (GT430), and E132E0288 (late Evora GT) firmware. The reader selects a profile from the calibration/program identifier so that PID 0x033A/0x0341 is interpreted as distance or the sixth lateral-G bucket as appropriate. Histogram thresholds are calibration constants that are not transmitted in the 0x03xx data; the Usage view shows the physical range values verified in each of the analysed firmware images alongside the ordered ECU band. An unrecognised calibration still reads, but only the fields whose meaning is common to every analysed variant are shown.

### Logging
All logging tools live under a single Logging tab, with sub-tabs for each logging mode.

**High-Speed Log** — Streams internal ECU channels directly over CAN at up to 100 Hz per channel, far faster than OBD-II polling. Instead of request/response messages, it programs the ECU as an autonomous sampler that broadcasts the channels you select, making it possible to capture fast transients such as per-cylinder ignition advance and knock retard, throttle and pedal movement, AFR, MAF, load, and torque.

Channels can be loaded two ways. JSON presets (per ECU calibration version, from `config/highSpeedLogger`) provide ready-made channel sets for tasks such as ignition and dyno tuning, fuel and closed-loop fuel diagnostics, fuel learning, load, throttle and DPM diagnostics, and A/C diagnosis. **Add Channels…** opens a searchable picker backed by per-ECU symbol catalogs (Ghidra CSV exports in `config/highSpeedLogger/database`, shipped for B132E0091 and C132E0278), where you filter named ECU variables by text and unit, hide arrays and calibration constants, multi-select, and add them with size, scale, and unit derived automatically from each symbol's type. Either way the channels land in a spreadsheet-style grid where you check the ones to log and pick a per-channel rate from 1, 2, 5, 10, 20, 50, or 100 Hz.

The selection is compiled into a logging program that respects the firmware's packing rules — at most 7 payload bytes per frame, 12 frames per group, and 10 groups — and same-rate groups are staggered across scheduler slots so they do not burst onto the bus together. A **Test Connection** button verifies that the ECU answers before you start — on a stock calibration it does not (see [CCP requirements](#ccp-requirements)). An **AEM Wideband** toggle polls an AEM X-Series wideband (OBDII variant) over OBD-II in parallel and merges lambda/AFR into the CSV as extra columns, with live λ/AFR shown in the status panel. Live status also shows frame counts, drop counts, and last-update time while logging.

**OBD-II Logging** — Contains two sub-tabs:

- *Logger* — Displays real-time OBD-II parameters from your Lotus vehicle in an easy-to-read list, with current, minimum and maximum values per channel and a refresh-rate readout in the status bar. You can start and stop logging sessions, which automatically saves data to CSV files for later analysis. The active logging configuration is selected from a dropdown; configurations determine which ECUs and PIDs are polled each session. Wideband sensors are fully supported: live lambda and air-fuel ratio (Mode 01 PIDs 0x24/0x25) plus the per-bank calibration parameters (slope and offset, Mode 22 PIDs 0x0403/0x0404). Shipped configurations cover general-purpose and fast polling, misfire, knock-learning, fuel, torque, throttle and O2-sensor diagnostics, and AEM wideband setups. `lotus-ecm-abs` (experimental) adds brake pressure, yaw rate, longitudinal acceleration and brake light switch voltage read from the ABS module about five times a second. Its pressure is the raw sensor reading, so subtract the released-pedal value; the cells are blank while the module is not answering. It only reads, but ABS and traction control have not been checked while the module is being polled, so try it stationary first.
- *Logging Config* — A full configuration editor for creating and managing logging configuration files. You can add and remove ECUs, set each ECU's CAN request and response IDs, and build a list of OBD requests (Mode 01, Mode 22, or Mode 21 for the ABS record) with names, descriptions, categories, units, and PID values. Configurations are saved as JSON files in `Documents\LotusECMLogger\config\obdLogger` and are immediately available in the Logger sub-tab without restarting the application. Saving a shipped configuration saves your copy there, which then replaces it.

### ECU Coding
The ECU Coding tab allows you to read and modify ECU configuration settings for Lotus T6e ECUs. You can view current coding values, make changes to vehicle configuration options, and write the updated settings back to the ECU with automatic backup creation for safety.

### Diagnostic Trouble Codes
The Diagnostic Trouble Codes tab has two sub-tabs.

**Standard OBD-II** reads stored trouble codes (Mode 03), pending codes (Mode 07) that have not yet confirmed into stored faults, and permanent trouble codes (Mode 0A) from both the engine ECU and the transmission control unit (TCU), listing each code with its module (ECM or TCU), a plain-English description, and its category to help you diagnose issues and monitor faults. The engine is addressed at 0x7E0/0x7E8 and the TCU at 0x7E1/0x7E9 — the standard OBD-II second-ECU slot. A car with no TCU, or a transmission module that does not answer those services at that address, is reported as `TCU: not available` and does not fail the engine read. Descriptions come from a table of roughly 3,000 codes shipped in `config/obd_ii_code_descriptions.json`, compiled from the [LotusECU-T4e](https://github.com/donour/LotusECU-T4e) OBD code documentation. The **Read Freeze Frame** button retrieves the engine snapshot (Mode 02) the ECU captured at the moment a code set — the triggering DTC plus engine parameters such as RPM, coolant temperature, and fuel trims, with raw bytes shown for any parameter the application cannot decode. The **Clear Engine Codes** button clears the engine's stored codes and freeze-frame data (Mode 04) after confirmation; the **Clear TCU Codes** button sends the same service to the TCU only. Permanent codes cannot be cleared directly and only extinguish after the module verifies the underlying fault is gone over subsequent drive cycles.

**Mode 0x13 (All Codes)** uses the Lotus proprietary service 0x13, which returns the current, confirmed and TPMS codes in a single round-trip. The response carries no group markers, so the codes are presented as one de-duplicated list next to the raw response bytes. Because this service exists only in Lotus firmware, the request form is selectable (`03 13 FF 00` or the bare `01 13`) and each choice is shown with the CAN frame it produces, which matters when a car does not answer.

### Emissions
The Emissions tab runs an OBD-II emissions pre-check: it reads what a smog-check or I/M inspection station reads from the engine ECU and judges it against a chosen program's rules, so you can find out whether the car is ready before paying for an inspection.

**Run Emissions Check** lists every readiness monitor defined for the engine's ignition type with its support level and status — complete, incomplete, or not supported — both since codes were last cleared (PID 0x01) and for the current drive cycle (PID 0x41). Alongside the monitors it shows the MIL state, the OBD standard the car was certified to (PID 0x1C), the distance, time and warm-ups since codes were cleared, the stored, pending and permanent trouble codes, the VIN, and the calibration ID and CVN (Mode 09 PIDs 0x04 / 0x06).

The model year is decoded from the VIN and can be overridden. Changing it or the program re-judges the last read without querying the car again. The verdict is **Pass**, **Fail**, **Not Ready** (federal only), or **Inconclusive** when a check cannot be judged, and each check is listed with the reason for its result.

- **California Smog Check (CARB / BAR)** — follows 16 CCR 3340.42.2 and BAR's [On-Board Diagnostic Test Reference](https://www.bar.ca.gov/obd-test-reference).
  - Fails a MIL commanded on, and any confirmed (stored) trouble code even with the MIL off. Pending codes don't count.
  - Readiness: 1996-1999 gasoline cars may have any one incomplete monitor, 2000 and newer only the EVAP monitor; 1998-2006 diesels none, 2007 and newer only the particulate filter and NMHC catalyst.
  - 2010 and newer cars fail with a permanent code, unless they have done at least 15 warm-ups and 200 miles since codes were cleared.
  - **Modified Software**: since July 2021, 2000 and newer cars fail when their calibration ID and CVN don't match a factory or CARB Executive Order configuration. On the T6 the CVN is a CRC of the calibration, so any calibration change, including a tune, alters it.
- **Federal OBD-II I/M (EPA)** — follows 40 CFR 85.2207 and 85.2222. Fails a MIL commanded on for trouble codes. A 1996-2000 car with three or more incomplete monitors, or a 2001 and newer car with two or more, is *not ready*: it is sent away to drive and return, and fails only if still not ready on the retest. There is no software check.

Continuous monitors (misfire, fuel system, comprehensive components) are never counted against readiness. An October 2025 amendment to 3340.42.2 removes the per-model-year readiness allowances from the regulation, but BAR is phasing that in and still applies the allowances above. Station equipment also applies per-vehicle exceptions by make and model; none cover a Lotus.

**Stock software list.** BAR doesn't publish its list of approved configurations, so the software check uses `config/stock_software.json`, a map from calibration ID to its stock CVNs, e.g. `{ "C132E0278": ["0x0000ABCD"] }`. The file ships empty. Until a car's calibration ID is listed, the software check reads *Unknown* and the California verdict is Inconclusive. Record the values from a car known to be running stock software, or ask a Lotus dealer.

This is a pre-check only. It reads the engine ECU alone, while a station queries every emissions module (on an automatic, also the transmission controller). A station also checks visually that the MIL bulb lights with the key on and goes out with the engine running. The check needs the ignition on and OBD-II logging stopped.

### Snapshots
The Snapshots tab takes one-shot binary downloads of a T6 (2011+) ECU's flash over CCP, saving each to a `.bin` file named after the ECU's build:

- **Learned Data** — the persisted adaptive fuel, idle and knock trims.
- **Calibration** — the active calibration (fuel and ignition maps, limiters, and so on).
- **Program** — the compiled firmware. This is the largest region and may take several minutes.

No unlocked ECU is needed, but the calibration must enable CCP on the OBD-II bus, so a car on a stock calibration cannot be downloaded this way (see [CCP requirements](#ccp-requirements)). After each read, the ECU checksums the region itself and the download is saved only if the two agree. At CCP's roughly 3 KB/s, learned data takes about 17 seconds, the calibration about 23 seconds and the program about 4½ minutes; a download's button cancels it.

### Live Tuning
The Live Tuning tab talks to the T6 (2011+) engine ECU's built-in CCP 2.1 calibration interface. It needs no unlocked ECU, only a calibration that enables CCP on the OBD-II bus, which stock calibrations do not (see [CCP requirements](#ccp-requirements)). One CCP session is shared by this tab, the High-Speed Log, Snapshots and Erase Model Info.

- **Memory** — read memory to a hex view or `.bin` file, checksum or byte-compare it with a file (named by symbol and table cell), and write calibration RAM with guards: engine off, a backup first, read-back verification, and the CCP enable byte never changed.
- **Calibration** — open a calibration file and edit its tables in a grid beside a lines or 3D-surface graph (modelled on RaiderLite), with step, multiply, interpolate, smooth, paste and undo. **Live sync** writes each edit to the ECU's calibration RAM as you make it, verified by read-back. A **cursor** shows where the ECU is reading the shown table, and an **ECU load** line shows the firmware's own timings (main loop, 2 kHz interrupt per rate, against its budget) and stack watermark, including what the app's own logging costs it (GT430 and 2011 Evora NA). **Record** logs every table input, every calibration write and the calibration at start and end; **Open Recording** replays it on a timeline with the cursor, the tables as they were at each moment, and **Cells read** shading each cell by the time the ECU spent there. Tables come from A2L files in `config/a2l` (shipped for C132E0278 and B132E0091).
- **Variables** — browse the firmware's variables and watch any of them live.
- **Traffic** — session counters, command latency, DAQ list owners and a decoded command trace.
- **Self-Test** — a read-only checklist of the connection with a saved report.

Everything written goes to calibration RAM and is lost at power-off. To keep a tune, save the calibration from the Calibration page (**Save As**), build a CRP from it with **Tools > Create CRP File**, and flash that with the **T6E Calibration Flasher**.

### ABS
The ABS tab talks to the Bosch ESP8 ABS/ESP module over KWP2000 (ISO 14230) on CAN. Everything except the actuation sub-tab is read-only: no service that alters persistent module state — variant recoding, memory writes, DTC clearing — is offered.

- **Module & Faults** — reads the module's identification and coding records and its fault codes, plus the addressing-discovery tools (**Test Connection** probing and a passive bus **sniff**) used to confirm which addresses a given car answers on.
- **Live State** — reads the module's internal RAM through ReadMemoryByAddress: surface friction (mu) estimates, EDC accumulators, valve positions, and brake pressures. Read-only and safe while driving.
- **Telemetry** — passively decodes the module's 100 Hz wheel-speed and status broadcasts, transmitting nothing, with an optional **Log to CSV** toggle.
- **Pump & Valves (untested)** — runs the hydraulic actuation routines used for brake bleeding and testing: quick valve cycle, pressure-hold test, bleed circulation, per-wheel cycle, full system test, and the published three-phase bleed sequence (30 s circulate, 10 s hold, 5 s cycle). These drive the pump motor and solenoid valves, so they demand a stationary vehicle with the ignition on, engine off, and brake released; a preconditions check and a stop control are provided.

### CAN Monitor
The CAN Monitor tab captures every frame on the CAN bus, with both 11-bit and 29-bit IDs. It only listens and never transmits. It needs the whole adapter, so it can't start while another feature is using the adapter, and the other features are unavailable while it runs.

- **One row per ID** shows the latest data, frame count and mean period for each arbitration ID. Turn it off for a scrolling log of individual frames, with optional auto-scroll. The log keeps up to 500,000 frames and drops the oldest when it is full.
- **Arbitration ID filter** takes hex IDs and ranges separated by commas or spaces, with `!` to hide one: `7E0-7EF, !7E8`. It applies to frames already captured as well as new ones.
- **Pause display** freezes the view while capture continues.
- **Save CSV…** exports the individual frames that pass the filter, with timestamps from the adapter's own clock.

## Tools Menu

### T6E Calibration Flasher
The T6E Calibration Flasher provides a convenient interface for flashing ECU calibrations to Lotus T6e engine control units. The tool supports both .CRP and .CPT file formats, automatically converting .CPT files to XTEA-encrypted .CRP format (CRP08) before flashing to ensure compatibility with the ECU's flash programming protocol.

The flasher does not program the ECU directly. It prepares the calibration file and launches **EFI_PROT.EXE** — the external T6 flash programming utility (part of the T6_ECU_FIX package) — which then carries out the flash from its own console window. When EFI_PROT starts, you select the J2534 pass-thru device to use, so make sure the device is connected first. The vehicle must be powered off for the flashing procedure. Note that EFI_PROT must establish communication with the ECU within a limited time window; if it times out, the ECU locks out flashing. An ignition cycle does **not** clear this lockout — you must remove power from the ECU or wait several minutes before retrying — so be ready to proceed promptly once the tool launches. EFI_PROT opens the adapter itself, so LotusECMLogger releases it for as long as EFI_PROT runs: the other features are greyed out until its window closes, and launching is refused while OBD-II logging, a CCP session or another feature is using the adapter.

### Erase Model Info
Erase Model Info clears the model identification stored in the ECU's variant coding so the currently installed firmware can re-initialize it. This is primarily used when migrating firmware versions: flashing a new calibration does not update the stored model info, so the ECU reports a program-version mismatch and the new firmware is not fully activated. Erasing the field (filling it with 0xFF) causes the firmware to re-seed it from the freshly flashed calibration's program version on its next coding-initialization cycle, committing the change to EEPROM. The command is written over CCP, so the calibration must enable CCP on the OBD-II bus (see [CCP requirements](#ccp-requirements)). The firmware acts on it only when the ECU is unlocked (its calibration's unlock field is set), so the dialog checks that first where the build's symbol catalog says where to look, refuses if it recognises the connected ECU's build and it is not the selected firmware, and afterwards confirms the firmware took the command (it clears the command register) - otherwise it clears the register again so nothing runs later. It is unavailable while OBD-II logging or another whole-adapter tool is running, and cannot be undone.

### Unpack CRP File
Opens a .CRP flash container, decrypts it, and shows its chunk metadata as text. The decrypted firmware and calibration payloads can then be extracted to .bin files. This is a read-only inspection tool that never talks to the ECU.

### Create CRP File
Builds a .CRP flash container from a calibration (calrom) file, a firmware (prog) file, or both. You pick the target ECU type and the input files; each input is matched to that ECU's calrom/prog reference address automatically. Like the unpacker, it only reads local files and writes a CRP — it never talks to the ECU. This is also how a live tune is kept: a calibration saved from the Live Tuning tab's Calibration page, or a full calibration download from Snapshots, is packed into a CRP here and then flashed.

### HC08 TPS Table Patch
The T6 ECU contains a second processor, an HC08 that independently monitors the electronic throttle, and its firmware is embedded in the main firmware (PROG) file with its own copy of the "TPS max vs rpm" table. Calibration editors only change the calibration's copy, so raising that table leaves the monitor enforcing its old, lower limit. This tool compares the two tables in a PROG file and a calibration file, raises the HC08 copy wherever the calibration is higher (it never lowers it), rewrites the HC08 rpm axis if the calibration's breakpoints have moved, and fixes the HC08 checksum that the main processor verifies. It refuses to patch if any of its safety checks fail, saves a timestamped backup, and works on files only — the patched PROG must then be packed with the calibration (**Create CRP File**) and flashed. Only C132E0278 (GT430) firmware is supported so far.

## Help Menu

**User Guide** opens an in-application, navigable guide to the tabs and tools. **About LotusECMLogger** shows version and license information.

## Developer TODOs


### Stability
- **`OBDLoggerControl.SafeUIInvoke` uses blocking `Invoke`.** The J2534 polling thread blocks until the UI thread has processed each batch, so any UI hitch costs sample rate directly. It also stalls the error path: `Logger_ExceptionOccurred` is raised on the logger thread and marshalled with `Invoke`, and its handler calls `Stop()`, which joins the very thread parked inside that `Invoke` — the UI freezes until the 2 s and 1 s join timeouts expire. Fix: `BeginInvoke`, or better, have the worker publish to a snapshot and let a UI timer render it at a fixed rate.
- **A single adapter error ends the OBD-II logging session permanently.** A refused send or an unanswered request only costs one poll, but any exception in the logger loop, such as a failed adapter read, stops logging and raises a modal dialog; there is no retry or reconnect. A momentary interface glitch should not end a dyno pull.
- **`SetThreadExecutionState` is called on the hot path and cleared on the wrong thread.** `OBDLoggerControl.Logger_DataLogged` P/Invokes it on every UI batch where once at start and once at stop would do. `StopLogger` then clears it from the UI thread, but the flag is per-thread, so the logger thread's sleep-prevention request is only released as a side effect of that thread exiting. Fix: set and clear once, on a single thread.
- **Shutdown has several different teardown routes.** `MainWindow_FormClosing` explicitly stops only the OBD logger and the CAN monitor; the CCP session and the J2534 broker are disposed in `FormClosed`; the high-speed and ABS loggers stop through control disposal (`HighSpeedLogService.Dispose()` and `J2534AbsService.Dispose()`). That works, but it is an implicit ordering dependency that is easy to break by moving a control. There is also no confirmation when closing the window mid-log. Fix: one explicit shutdown path that stops every active logger and prompts if any were running.

### Performance
- **`LiveDataReading.ParseCanResponse` allocates on every sample.** It runs `ecu.Name.Contains("UEGO", OrdinalIgnoreCase)` — a string search — on every CAN response, and the multi-ECU path rebuilds each reading's name with `$"{prefix}{reading.name}"` every sample. At 100 Hz across ~30 readings that is thousands of short-lived strings per second. Fix: precompute an `IsUego` flag and the prefixed channel names once on `ECUDefinition`.

### Logging & Data Integrity
- **Log timing still follows the wall clock.** `RelativeTime_ms` is derived from `DateTime.Now` at the session start, so a system clock correction mid-session shifts it. (The midnight wrap is gone: rows now carry a full ISO 8601 timestamp with its UTC offset.) Fix: a `Stopwatch` started when the log file opens, for the loggers that do not already pass an adapter hardware timestamp.
- **Stale values are indistinguishable from fresh ones.** `CsvSampleSink` carries the last value forward for every column on every row — the behaviour the ECU's partial responses require — so a channel that stops responding keeps emitting its last reading with nothing marking it stale.

### UI / UX
- **Tab and button icons are not visible in the Visual Studio designer.** Icons are applied at runtime using Segoe MDL2 Assets glyph rendering (`GuiIcons.cs`), but the WinForms designer only executes `InitializeComponent()` and does not run post-constructor code. Fix: pre-render glyphs to PNG and store them as embedded resources in the project `.resx` file, then reference them via `Properties.Resources` in `InitializeComponent()` so the designer can read and re-serialize them.
- **Nothing persists between runs.** `Properties/Settings.settings` is still an empty profile, so window size and position, the last-used OBD configuration, the high-speed preset, the ECU variant selection and the output directory all reset on every launch.
- **No J2534 device selection.** `J2534SharpBackend` (the broker's only way to the hardware) uses the first installed driver and its first device, so anyone with two interfaces registered cannot choose between them. A missing driver is now reported as such. Fix: a device picker, remembered between runs (broker plan, Phase 8).
- **Most errors are reported through modal dialogs.** A `MessageBox` mid-drive or mid-pull blocks everything until someone reaches over to dismiss it. The Live Tuning tab's log and the CAN Monitor's status line already report inline; a shared status strip with a scrollback pane would suit the other tabs better.

### Code Quality
- **`T6eCodingDecoder` validation rules are incomplete.** Coding validation only covers a subset of models. Add validation rules for S2, Exige, and Emira variants.
- **`J2534EcuCodingService` program-mismatch repair is unimplemented.** When the ECU is unlocked, read the program-mismatch flag and, if set, optionally clear it by issuing the reset command through the coding handler (command register accepts values 1–7).
- **Test coverage is uneven.** `LotusECMLogger.Tests` now covers `CsvSampleSink`, `DiscoveringSampleSink`, `LiveDataReading.ParseCanResponse`, the OBD configuration loaders, `PerformanceHistoryDecoder`, `FreezeFrameDecoder`, `Mode13Decoder`, the emissions check (`EmissionsDecoder`, `EmissionsCheckEvaluator`, `StockSoftwareCatalog`), CRP pack/unpack round-trips and corrupt containers, the HC08 TPS patcher, the one-shot diagnostic services and their reply matching, the engine and TCU trouble-code read, the CAN monitor, and the Live Tuning tab end to end against a simulated ECU. `LotusECMLogger.Ccp.Tests` covers the CCP stack: the protocol master and session sharing, the high-speed log planner and service (with golden fixtures for 11 of the 14 shipped presets, and a check that every preset's symbols resolve in its catalog), the A2L reader and generator, the calibration image, live tuning, the live cursor, the ECU load figures, and recording and replay. The J2534 broker, and the OBD-II logger and ABS service on top of it, are tested against a fake adapter (`FakeJ2534Backend`) that reproduces the OpenPort 2.0's measured behaviour. Those tests check adapter sharing rather than decoded values, so the option decoding and validation in `T6eCodingDecoder` and the values from the ABS decoders are still verified only by hand against a car. Both are pure functions over bytes and need no hardware, so extending coverage is the cheapest available safety net.
