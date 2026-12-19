# CCP client: implementation plan

Design notes for adding a CCP 2.1 master to LotusECMLogger. The ECU side is described in
[`CCP-support.md`](CCP-support.md); this document covers the PC side.

**Status (2026-10-12): Phases 1–5 implemented in code (protocol core, firmware-backed GT430 simulator,
`CcpMaster`, high-speed logger ported onto it with AEM as a separate source, shared session host, CCP tab, guarded
calibration writes) plus diagnostics tooling (trace, statistics, variable watch, memory diff, self-test). Phases 1–5
verified on a car 2026-10-24 (2011 Evora NA, B132E0091), including the J2534 latency fix. Phase 6 started 2026-10-24:
the A2L generator, the 6a reader, the 6b calibration image, 6c live sync, the 6d editor and the 6e live cursor are done;
live tuning and the cursor worked on a GT430 (C132E0278) on 2026-11-03. 6f, recording a tuning session and replaying it
(cursor, calibration at each moment, cells read), is done in code 2026-11-05; not yet used on a car. 6g, an ECU load
monitor on the Tuning page, is done in code (2026-11-17); not yet on a car. Next: record and replay on a car, and review of the drafted axis
inputs. Scope narrowed to T6 2011+ for now (§2).**
The protocol core, target/build profiles, transport contract, J2534 transport and deterministic fake slave
are implemented. Cross-platform tests exercise the command sequence, firmware quirks and runtime-registry format.
The fake loads real PROG/CAL from CRP and exposes `ICcpTransport`; see [`CcpSimulator/README.md`](CcpSimulator/README.md).
`CcpMaster` (session, memory, checksum, identification, registry, DAQ ownership, auxiliary routing) is tested
against the fake through a threaded simulator transport. The high-speed logger now runs on `CcpMaster`; its
configuration frames match the pre-port logger's for every shipped preset. Run `dotnet test LotusECMLogger.Ccp.Tests`.

The decisions below were made with the project owner; the reasons are recorded so they can be revisited deliberately rather than by accident.

---

## Contents
1. [Starting point: the high-speed logger is already a CCP DAQ master](#1-starting-point-the-high-speed-logger-is-already-a-ccp-daq-master)
2. [Decisions](#2-decisions)
3. [Architecture](#3-architecture)
4. [Phases](#4-phases)
5. [Live tuning: findings that shape the design](#5-live-tuning-findings-that-shape-the-design)
6. [Table definitions: A2L](#6-table-definitions-a2l)
7. [Risks and things to verify](#7-risks-and-things-to-verify)
8. [Initial implementation and validation](#8-initial-implementation-and-validation)

---

## 1. Starting point: the high-speed logger is already a CCP DAQ master

`LotusECMLogger/Services/HighSpeedLogService.cs` was written from `ChannelLogger.md`, before the protocol was
identified as CCP. It speaks CCP's DAQ subset under the old names, and it has been validated on a live car
(2026-06-27).

| Name in the existing code | CCP 2.1 name |
|---|---|
| `CmdOpenSession` 0x01 / `CmdEndSession` 0x07 | CONNECT / DISCONNECT |
| `CmdInitGroup` 0x14 | GET_DAQ_SIZE |
| `CmdSelectSlot` 0x15 / `CmdSetChannel` 0x16 | SET_DAQ_PTR / WRITE_DAQ |
| `CmdConfigure` 0x06 mode 2 | START_STOP (prepare) |
| `CmdStartStopAll` 0x08 | START_STOP_ALL |
| `CmdIdentify` 0x17 | EXCHANGE_ID |
| `ChannelLoggerMagic` `0x0003008E` | not a magic number: EXCHANGE_ID bytes 4–7 = data type 0x00, resource availability 0x03 (CAL+DAQ), protection 0x00, driver version 0x8E |
| group / frame / label / slot / divider | DAQ list / ODT / PID / event channel / prescaler |
| `HighSpeedLogPlanner.RateTable` | event channels 0–9 at 100/100/50/50/20/20/10/10/2/1 Hz, prescaler 2 for 5 Hz |

What it does not do:
- Commands: GET_CCP_VERSION, TEST, and the memory commands (SET_MTA, UPLOAD, SHORT_UP, DNLOAD/DNLOAD_6,
  BUILD_CHKSUM).
- Targets: only T6 2011+ on 0x350/0x351. The planner hard-codes 10 lists × 12 ODTs and PID = `list*12`; the
  2010 car (0x200/0x201, 1 × 10) and the IPS TCU (0x360/0x361) are not supported.
- Build identification.
- Concurrency: `ReadAck` (`HighSpeedLogService.cs:555`) discards every frame that isn't the reply it's
  waiting for. Memory can't be read or written while DAQ is streaming.

## 2. Decisions

| Decision | Choice | Why |
|---|---|---|
| Existing high-speed logger | Port it onto the new CCP layer | One CCP implementation; streaming and memory access can share the bus. Guarded by a byte-identical regression test (Phase 3). |
| Targets in v1 | **T6 2011+ only, for now** (2026-10-12) | Only T6 has a live-validated logger, golden CRO bytes and a car to test on. The 2010 Evora C132E0044 and IPS TCU C132F0395 profiles stay in `CcpTarget`/`CcpBuildProfile` (same Vector driver, only IDs and DAQ sizes differ, `CCP-support.md` §2) but are not wired into the logger or UI. |
| AEM wideband | **Separate data source**, not part of CCP or the HSL DAQ program (2026-10-12) | The gauge is not an ECU input. It shares the J2534 channel and receive loop, and its samples are logged and displayed as their own channels alongside DAQ data. |
| Calibration writes | In v1, with guards | Wanted for live tuning. |
| Interactive live tuning | In scope (Phase 6) | Table editor over a calibration file, synced to ECU RAM over CCP, with a live operating-point cursor. |
| Table definition format | **A2L files**, "for now" | Standard format, also usable in CANape/INCA/VISION. Accepts the limits in §6. |
| Source of A2L files | A C# generator in this solution drafts them from the symbol catalogs (added 2026-10-12); the owner reviews them and adds lookup inputs | The catalogs already name tables and axes (`CAL_x`, `CAL_x_X_*`, `CAL_x_Y_*`). Input bindings need per-table checks against the decompile, so they stay manual. The app only *reads* A2L. |
| Existing RMA-based T6 Live Tuning tab and Snapshots | Changed 2026-11-06: RMA removed. T6 Live Tuning and T6 RMA Logging are gone (CCP Tuning, Variables and the High-Speed Log replace them); Snapshots reads flash over CCP (T6 only, T4e/K4/T4 dropped); Erase Model Info writes `coding_cmd` over CCP | The owner's decision: one protocol, which works on stock ECUs. |
| A2L for the high-speed logger | No: it keeps the symbol CSVs | Limits scope; can move later. |

## 3. Architecture

New code goes under `LotusECMLogger/Services/Ccp/`.

**Protocol core (pure, no I/O)**
- `CcpCommandCode`, `CcpError` (0x22, 0x30–0x33), `CcpException`.
- `CcpFrame`: builds 8-byte command frames (CRO) and parses replies `[0xFF, ERR, CTR, …]` and DAQ frames
  `[PID, data…]`, where PID bit 7 is the Vector overrun flag.

**Target profiles**
- `CcpTarget`: CRO/DTO IDs, DAQ lists × ODTs, first-PID rule, event-channel rates, whether an enable byte exists.

  | Target | CRO / DTO | Lists × ODTs | First PID | Events |
  |---|---|---|---|---|
  | T6 2011+ | 0x350 / 0x351 | 10 × 12 | list×12 | 0–9 |
  | 2010 Evora C132E0044 | 0x200 / 0x201 | 1 × 10 | 0 | 0 only (100 Hz) |
  | IPS TCU C132F0395 | 0x360 / 0x361 | 10 × 12 | list×12 | 0–9 |

- `CcpBuildProfile`: per-build CAL_base/size, enable-byte address and `CAL_prog_version` offset
  and a verified symbol-entry-array address (`CCP-support.md` §7). When an A2L is loaded, its `IF_DATA ASAP1B_CCP`, `MEMORY_SEGMENT` and `EPK` take
  precedence for describing the target, after validation against the identified build. A2L memory segments
  must not expand the verified writable range. Unsupported layout/conversion/addressing features disable
  editing of the affected characteristic rather than being silently skipped. The built-in profiles are the fallback
  so the CCP tab and logger work without an A2L.

**Runtime variable registry (located, 2026-10-07)**
- The T6 firmware contains a nameless address/size export registry. The owner supplied a T6-V00BU
  table at 0x000C02B8: 32-byte build ID, 12-byte version, then 753 six-byte records
  `{address: u32 big-endian, size: u8, reserved: u8=0}` at +0x2C. Total size is 4562 bytes,
  excluding any subsequent zero terminator. Decode the six-byte wire stride explicitly rather than
  relying on native struct alignment. Sizes include 1/2/4 and whole objects of 5/6/8/10/32 bytes.
- The sibling project's `lib/ltacc.py:read_varptr_list` already discovers it: send raw CAN 0x53 with
  four zero bytes (DLC 4), receive a four-byte big-endian entries pointer on 0x7A0, then read six-byte
  records until a six-zero-byte terminator. This is the unlock-gated raw-memory interface, not CCP.
  The T6 RX handler selects this behavior by DLC 4; it does not require the four payload bytes to be zero.
- Decompile-confirmed entry pointers: B132E0091 0x000C02E4, C132E0278 0x000CE984,
  E132E0288 0x000D2EF4. `CcpBuildProfile.SymbolEntriesAddress` holds only these verified fallbacks.
  Once CCP is enabled, read the same flash registry through SET_MTA/UPLOAD using the matched profile,
  without opening an additional RMA session or requiring the RMA unlock. Read the 44 bytes preceding
  entries for build identity. Entry counts/headers must be verified per build, not copied from V00BU.
- `T6SymbolRegistry` decodes both counted header/table dumps and bounded zero-terminated entry arrays,
  validates T6 flash/RAM ranges, and retains indexes, aliases and exact byte sizes. Synthetic tests
  exercise the supplied layout. The real C132E0278 CRP additionally confirms 753 entries, their sizes,
  and the six-zero-byte terminator at 0xCFB2A.
- The B132E0091 freeze-frame code uses `entries[(pid & 0x3ff)]` and reads the exported size to select
  1/2/4-byte captures. This establishes diagnostic use; the registry is not merely unused linker residue.
  The existing Python client also uses indexes 253/254 to locate CAL RAM and its size, and documents
  RPM at index 31. The GT430 image disproves that binding: index 31 is one byte at 0x40001769,
  while the decompile-labeled OBD RPM at 0x40001764 is index 55, two bytes. Verify bindings per build.
- Keep physical metadata (address/exported byte count) separate from name, signedness, units, scaling
  and table/input relationships. Validate catalog bindings against the registry; do not infer a name
  from size alone. Sizes greater than four are exported objects, not legal WRITE_DAQ widths: split
  into supported 1/2/4-byte elements and ODTs (seven payload bytes maximum), and reconstruct explicitly.
  Registry membership does not authorize calibration writes or prove complete coverage of every global.

**Transport**
- `ICcpTransport`: send an 8-byte CRO; deliver received frames with the adapter's hardware timestamp.
  Extended in Phase 2a for auxiliary sources: optional extra receive IDs, a raw send to a non-CRO ID,
  and the CAN ID on each `CcpReceivedFrame`. CCP code never sees auxiliary frames.
- `J2534CcpTransport`: raw CAN through `J2534Session`, PASS filters on the target's DTO ID plus any auxiliary IDs.
  Replaced 2026-11-25 by `BrokerCcpTransport` on the shared J2534 broker (J2534-session-broker-plan.md, Phase 5).
- `SimulatedCcpTransport` (`CcpSimulator`): thread-safe wrapper over `FakeCcpSlave` that advances virtual
  time on each `Read`, so the real `CcpMaster` receive thread can drive the deterministic fake.
- `FakeCcpSlave` (`CcpSimulator`, reusable in tests): an in-memory slave that reproduces this firmware's behaviour, so the master
  can be tested without hardware:
  - commands other than CONNECT/TEST are ignored silently until connected;
  - the DNLOAD reply does not contain the post-incremented MTA0;
  - SET_DAQ_PTR element 7 overwrites element 0 of the next ODT;
  - PID bit 7 is set after an overrun;
  - BUILD_CHKSUM replies late (256 bytes per main-loop pass).

**`CcpMaster` (the session)**
- **One receive loop.** Frames starting 0xFF go to the waiting command, matched on CTR; 0xFE is
  handled as an event packet; valid target PIDs go to DAQ subscribers. This is what lets memory access run during streaming.
  Frames on other admitted CAN IDs go to auxiliary subscribers by ID.

**Auxiliary sources (AEM wideband)**
- `AemWidebandSource`: polls OBD Mode 01 PID 0x24 on 0x7E1 and decodes 0x7E9 replies (logic moved out of
  `HighSpeedLogService`). It registers for 0x7E9 and sends polls through the session, not through CCP commands.
- Exposes the same sample/channel shape as DAQ channels (name, unit, hardware timestamp), so the logger
  writes it to the CSV and the UI displays it like any other channel. Keeps last-value-hold columns,
  the 50 ms poll interval and the existing channel names (`AemLambdaChannelName`, `AemAfrChannelName`).
- Independent of DAQ: it can run with or without a CCP connection, and a poll failure never stops DAQ.
- **One command in flight.** CTR matching is not concurrency control: the slave has one CRM buffer,
  shared MTA0, shared DAQ pointer and a checksum worker that uses MTA1 and the CRM buffer. Serialise
  complete operations (SET_MTA plus all transfers/read-back; SET_DAQ_PTR plus WRITE_DAQ; EXCHANGE_ID plus
  UPLOAD). Hold the command gate until BUILD_CHKSUM completes; SHORT_UP would otherwise replace its
  working pointer. After timeout/cancellation, mark the session uncertain and recover before another
  memory operation; never blindly retry a post-incrementing DNLOAD/UPLOAD. DAQ reception continues.
- **DAQ ownership.** Allocate lists centrally for logger and cursor subscribers. GET_DAQ_SIZE clears the
  selected list and resets the shared transmit queue. As implemented, other consumers' lists keep running
  (GET_DAQ_SIZE only stops the selected list) and each start is counted as a possible gap on their
  subscriptions (`CcpDaqSubscription.Gaps`). Lists left configured by a failed start or stop are
  re-initialised before the next START_STOP_ALL, which would otherwise start them. Stop only the releasing consumer's
  lists; DISCONNECT/end-session belongs to the session owner after the last consumer releases it.
  Use bounded subscriber queues so UI/disk work cannot block the receive loop.
- **One instance is shared** by the CCP tab, the High-Speed Log tab, Snapshots and Erase Model Info. Two tabs
  opening separate `J2534Session`s would conflict over the device.
- **Session commands:** CONNECT (station 0x0000 only), TEST, DISCONNECT, GET_CCP_VERSION, and EXCHANGE_ID
  followed by UPLOAD of the ID string (`Ccp_T6`, `Ccp_GD8`, `Ccp_TCU`).
- **Transfer validation:** UPLOAD/SHORT_UP/DNLOAD sizes are constrained by the master to 1–5;
  DNLOAD_6 is exactly 6. The firmware does not enforce the five-byte limit. Reject zero-length checksum
  commands too: they leave the background worker idle and never receive a reply.
- **Memory reads:** SET_MTA then repeated 5-byte UPLOADs; SHORT_UP for single values.
- **Memory writes:** DNLOAD_6 / DNLOAD, always followed by read-back. The DNLOAD reply's MTA field is never
  used, because this firmware leaves it stale (`CCP-support.md` §4).
- **Checksum:** BUILD_CHKSUM split into blocks under 64 KiB, because the firmware silently truncates the size
  to 16 bits. The 16-bit additive checksum is also computed locally to compare. The timeout grows with
  block size.
- **DAQ:** GET_DAQ_SIZE, SET_DAQ_PTR (elements 0–6 only), WRITE_DAQ, START_STOP, START_STOP_ALL.
- **Identification:** the ID string gives the target family. `CAL_prog_version` (CAL_base + 0x59D4, verified
  in C132E0278 and A138E0112 only) is then read for each known CAL_base. If nothing matches, the user picks
  the build.

## 4. Phases

| # | Phase | Hardware needed | Touches existing code |
|---|---|---|---|
| 1 | Protocol core, target profiles, transport, `FakeCcpSlave`. Tests replay the §10 example session from `CCP-support.md` byte for byte. | No | No |
| 2 | `CcpMaster`: session, memory, checksum, DAQ, identification, auxiliary routing. Tests against the fake slave, including memory access while DAQ is streaming. Steps 2a–2d below. | No | No |
| 3 | Port `HighSpeedLogService` onto `CcpMaster` (T6 only). Steps below. The planner takes limits and rates from the target profile and uses the first PID from GET_DAQ_SIZE. Rename to CCP terms internally (UI wording can stay). `Identify()` decodes EXCHANGE_ID fields. **Regression gate:** a test asserts the T6 CRO frames for the sample presets are identical command fields to the current output, after normalising its short payloads to DLC 8 with zero padding. The old builder emits e.g. a four-byte CONNECT; the new transport always emits eight. Also preserve timestamps and bounded CSV queues; AEM moves to `AemWidebandSource`. | One live re-check afterwards | Yes |
| 4 | Shared session host and CCP tab (top level, sharing `CcpMaster` with High-Speed Log): connect panel (target, version, ID, resources/protection, build, CAL range); read a memory region to a hex view or `.bin`; checksum a region against a file. | For final checks | Adds a tab |
| 5 | Guarded writes (see below). | Yes | No |
| 6 | Live tuning (see below). | Yes | No |

**Phase 2 steps**
- **2a, contract gaps.** Auxiliary IDs/raw send on `ICcpTransport` and `J2534CcpTransport`;
  `SimulatedCcpTransport` for threaded tests.
- **2b, session core.** Receive thread and routing, operation-level command gate, uncertain-state recovery
  (TEST, then CONNECT), CONNECT/TEST/GET_CCP_VERSION/EXCHANGE_ID + ID upload/DISCONNECT.
  Tests: §10 session byte for byte, silent wrong-bus timeout, CTR mismatch.
- **2c, memory and identification.** Reads, low-level DNLOAD/DNLOAD_6 with read-back (not exposed in UI
  until Phase 5), blocked BUILD_CHKSUM with local comparison, build identification, registry read over CCP.
  Test: identify GT430 in the simulator and match `CcpSimulationClient`'s registry read.
- **2d, DAQ ownership and auxiliary routing.** List allocator, consumer leases, pause/reconfigure on
  reallocation; auxiliary subscribers. Tests: memory reads during DAQ streaming; auxiliary frames
  interleaved with DAQ and CRMs.

**Phase 3 steps**
1. Before changing the service, capture golden T6 CRO frames for the sample presets (extract the frame
   sequence from `ConfigureEcu`; link `HighSpeedLogPlanner` and its models into the test project).
   Known, intended differences to normalise in the comparison: `CcpFrame.GetDaqSize` fills bytes 4–7 with the
   DTO ID (the old builder sends only the list byte; the slave ignores them), and stopping uses START_STOP per list (plus DISCONNECT by the session owner) instead of an immediate DISCONNECT.
2. Move planner limits/rates onto `CcpTarget.T6`; use GET_DAQ_SIZE's first PID.
3. Re-implement the service on `CcpMaster`; move AEM into `AemWidebandSource`, merged into the CSV and UI.
4. Gate: golden frames match after DLC 8 padding; one live-car re-check including AEM and concurrent reads.

Steps 1–3 and the golden half of step 4 are done; the live-car re-check remains. Until Phase 4's host exists,
the service owns a `CcpMaster` per logging session (and per Identify), as it previously owned its J2534 session.

**Phase 4 session host**
- A reference-counted host in `MainWindow` hands one `CcpMaster` to the CCP and High-Speed Log tabs
  (and since 2026-11-06 Snapshots and Erase Model Info), opening the transport on first lease and disconnecting after the last.
- `VehicleInfoControl` currently creates its own `HighSpeedLogService` for `Identify()`, opening a second
  J2534 session; route it through the host.

Done (2026-10-12): `CcpSessionHost` (`Services/Ccp/CcpSessionHost.cs`) hands out leases on one `CcpMaster`; the first
opens the adapter and connects, later ones join (reconnecting an uncertain session), the last ends the session
and closes the adapter, and a faulted master is replaced on the next acquisition. `MainWindow` owns one host
(disposed on close) and gives it to the High-Speed Log tab, the Vehicle Info probe (via
`VehicleInfoControl.HighSpeedProbeService`) and the CCP tab. The CCP tab (`Controls/CcpControl.cs`, beside
Snapshots) connects and identifies, shows target/slave/version/resources/build/CAL range/enable byte, reads the
variable table, reads memory to a hex view or `.bin`, and checksums a region, optionally against a file's prefix.
Long operations can be cancelled, which leaves the session uncertain until Reconnect, by design. It is
disabled while the OBD logger holds the adapter.

**Phase 5 guards**
- Writes are limited to the CAL RAM range (from the A2L `MEMORY_SEGMENT`, else the build profile).
- An unidentified build disables writes unless the user explicitly turns on an override.
- A confirmation dialog before writing covers engine off and the fact that changes are lost at power-off.
- A backup `.bin` of the region being changed is saved first.
- Every write is read back, and mismatches are reported.
- Single values and whole calibration images can be written. Preserve the active CCP enable/bus-select
  byte during normal writes, including whole-image uploads; changing it can disable or move CCP mid-write.
  An intentional change requires a separate operation after all other writes and verification.
- Validate address plus length without 32-bit wrap, build identity and characteristic layout before
  each operation. Failed verification/partial writes stop live sync and invalidate the affected state.

Done (2026-10-12): `CcpCalibrationWriter` (`Services/Ccp/CcpCalibrationWriter.cs`) plus a write panel on the CCP
tab. Prepare sends nothing: it limits the range to CAL RAM, refuses while the build's `engine_speed_16bit` (from its
symbol catalog, when present) reads above zero, reads the current bytes and computes changed runs (merging runs up
to 4 bytes apart). A value write that would change the enable byte is refused; a whole-image write keeps the ECU's
value. Calibration files must be a raw CAL image or a 64 KB Snapshots download whose calibration ID matches the
build. The user confirms (changed bytes, engine-speed reading, live and lost at power-off, non-atomic, backup
location, override warning); Execute refuses if the ECU's checksum shows the region changed, saves a
self-describing `ccp-backup_<build>_<address>_<length>_<time>.bin` under `Documents/LotusECMLogger/ccp-backups`,
then writes each run with read-back. Restore Backup writes a backup file back to the address in its name. An
unrecognised ECU allows writes only after the user picks a build and accepts a warning. Intentionally changing
the enable byte is not offered. The A2L `MEMORY_SEGMENT` source for the range arrives with Phase 6a.

**Before Phase 6: tooling and checks (done 2026-10-12, at the owner's request).**
- `CcpMaster` keeps a fixed-size trace of commands, replies (with latency), timeouts, strays, events, malformed
  frames and state changes (`CcpTrace`), counters and latency percentiles (`GetStatistics`), and named DAQ
  allocations with per-list samples/overruns (`GetDaqAllocations`).
- `CcpVariableCatalog` joins a build's symbol catalog with the ECU's variable table; `CcpVariableWatch` watches
  variables live over a DAQ subscription packed by the logger's planner; `SymbolAddressLookup` names the symbol and
  `[y][x]` table cell at an address; `CcpMemoryDiff` lists differing runs between ECU memory and a file.
- `CcpSelfTest` is a read-only car checklist (identity, variable table, latency, read throughput, checksum
  consistency and per-pass timing, every event channel's DAQ rate from adapter timestamps with a concurrent read,
  engine speed, session counters) producing a shareable text report. It passes against the real GT430 image in
  the simulator (`dotnet run --project CcpSimulator`).
- The CCP tab gained Memory/Variables/Traffic/Self-Test sub-tabs. `CcpControlUiTests` (app test project) drives the
  real control inside `Application.Run` against the simulator: connect, read, confirmed write, watch, trace,
  self-test, disconnect; `CCP_UI_RENDER_DIR` saves a PNG per sub-tab. `SimulatedCcpTransport` now wakes on send,
  which cut that test from ~58 s to ~8 s.
- Found and fixed while doing this: operation continuations could touch a disposed (or disposing) CCP tab after
  the window closed, crashing the app; they now skip UI work.

**Before Phase 6: A2L generator.** A C# tool in this solution drafts an A2L per build from its symbol catalog:
`MOD_COMMON` MSB_FIRST, `MOD_PAR` with `EPK`/`ADDR_EPK` at the calibration ID and a `MEMORY_SEGMENT` for CAL RAM,
`CHARACTERISTIC` VALUE/CURVE/MAP from the `CAL_x` + `CAL_x_X_*`/`CAL_x_Y_*` naming (length X×Y, X fastest),
`AXIS_PTS` for the separate axes, and `COMPU_METHOD`s from the catalog type names. Every axis is emitted with
`NO_INPUT_QUANTITY`; the owner adds verified `InputQuantity` bindings. The record layout for X-fastest storage
must be pinned by a test against a known table before generated files are trusted (§7).

*Done 2026-10-24.* `Services/A2l/A2lGenerator.cs`, run by `A2lTool generate <build>… --out-dir LotusECMLogger/config/a2l`
(it keeps existing files unless `--force`, since they may carry hand-added inputs; `A2lTool check <file>` reports
what the app will refuse and why). Drafts are committed for B132E0091 and C132E0278 in
`LotusECMLogger/config/a2l/`. What the generator writes:
- Tables become CURVE/MAP with `COM_AXIS` → `AXIS_PTS`, with `ROW_DIR` storage (X fastest). Other `CAL_` arrays become
  VAL_BLK, `char` arrays ASCII, and scalars VALUE. Values whose size was inferred from the next address are
  `READ_ONLY`.
- Non-calibration RAM scalars become MEASUREMENTs, for the owner's `InputQuantity` bindings.
- One RAT_FUNC `COMPU_METHOD` per distinct scaling, named after the catalog type.
- Duplicate catalog names get an `_<address>` suffix, and anything left out or downgraded is listed in a comment
  at the top of the file.

**Layout pin:** `A2lTests.GeneratedMapsPutEachCellWhereTheFirmwareLookupReadsIt` checks every cell address against
`lut[y * size_x + x]` from `lookup_3D_uint8_interpolated`, for two tables:
- `CAL_injtip_transient_throttle_response_time` (8 × 8, `C132E0278.c:10986`);
- `CAL_ign_comp_manifold_temp`, which is non-square (`size_x` 16 on `_X_engine_speed`, `size_y` 12; `:15810`), so it
  also proves which axis is X.

The `ROW_DIR` reading (X fastest when X labels the columns) follows ASAM's example as shown in Intrepid's ASAP2
guide, and `RowDirStoresXFastestAndColumnDirStoresYFastest` encodes it. It is still to be confirmed by loading a
generated file into CANape or INCA.

**Found while generating:**
- `CAL_ecu_cvn` sits at CAL+0x61D8 on B132E0091. These are the two bytes past the RAM range in the CRP
  chunk (0x61DA): the F7CA found there is what the catalog calls the CVN, not part of calibration RAM.
- **Checked against real calibrations** with `A2lTool check <a2l> --image <CRP>`. Every one of B132E0091's 281
  axes is non-decreasing in the stock B132E0091.CRP, as are 323 of C132E0278's 324 in C132E0278.CRP.
- **The exception is a catalog error.** C132E0278's `CAL_ign_comp_coldstart_X_coolant_temp` is labelled at
  0x40008D09, but the firmware looks `CAL_ign_comp_coldstart` up with that label + 5 as its axis (`:15744`), so
  the real 8-point axis is at 0x40008D0E. The 5 bytes at 0x40008D09 are another table, looked up on the 5-point
  axis at 0x40008D04 (`:28676`). Until the catalog is fixed, the draft gives that table the wrong axis.
- C132E0278's catalog types `CAL_idle_air_warmup_factor_ips` as 1 byte and its Y axis as a scalar. The firmware
  looks it up as 16 × 8 (`:28116`, X coolant 0x4000E190, Y 0x4000E1A0, data 0x4000E1A8), so the catalog needs
  `[128]` and `[8]`. Until then it is written as a VALUE.
- `uchar` is now a 1-byte base type in `ChannelTypeParser`; before, its size was inferred from the address gap.

**Phase 6 sub-phases**
- **6a, A2L reader.** See §6. *Done 2026-10-24* (`A2lParser`, `A2lLayout`, `A2lFormula`; `A2lTests`). Not yet read:
  `IF_DATA ASAP1B_CCP` (the generator does not write it; the built-in target profile is used).
- **6b, calibration image.** `CalibrationImage` loads a raw CAL-region image or a 64 KB Snapshots calibration
  download (detected by size); offset = address − CAL_base. Undo/redo; tracks bytes changed against the
  original file. **Save As only**, with a backup; the source file is never overwritten.
  *Done 2026-10-24* (`Services/Tuning/CalibrationImage.cs`; `CalibrationImageTests`). As built:
  - **Loading.** It also opens a CRP calibration chunk (up to 2 bytes past the range) and a `.CRP` itself (the
    calibration chunk is extracted). With no build given, the calibration ID picks the build profile.
  - **Saving.** Save As writes the layout it loaded, so a Snapshots tail or a CRP chunk's trailing CVN is kept (a
    `.CRP` is saved as its chunk). An existing target is backed up first, and the file is written through a
    temporary name.
  - **Editing.** `SetPhysical`/`SetRaw` go through `A2lCalibrationItem.CellAddress` and the item's conversion. Each
    is one undo step and is all-or-nothing: A2L limits, raw range, read-only items and the CCP enable byte are
    checked before any byte changes.
  - **Axes.** An edit that would put an axis point below its predecessor is refused. Equal neighbours are allowed,
    because the lookups handle repeated points and stock axes contain them.
  - **Change tracking.** `Changed` reports the exact byte spans of every edit, undo and redo, for 6c to send to the
    ECU. `CheckAgainst(a2l)` compares EPK, segment and item ranges with the image.
  - **Shared definitions.** C132E0077 runs B132E0091's program, so its profile's `Catalog` is B132E0091: one symbol
    catalog, A2L, inputs file and ECU load map serve both, and `CheckAgainst` accepts either ID for either EPK. Live
    sync and recording still need the file and the ECU to be the same build.
- **6c, live sync** (`LiveTuningSession` on the shared `CcpMaster`).
  - On start, read the whole CAL region (about 27 KB on 2017+ builds) and compare it with the file. The user
    then sends the file to the ECU, takes the ECU's values into the editor, or cancels.
  - *Live* mode writes each edit immediately; *Hold* mode stages edits until Apply.
  - Changed bytes are grouped into contiguous runs, written with DNLOAD and read back. Each cell shows in
    sync / pending / failed.
  - Axis edits that would make an axis non-increasing are blocked (the lookups require increasing raw axes).
  *Done in code 2026-10-24* (`Services/Tuning/LiveTuningSession.cs`; `LiveTuningSessionTests` against the fake slave);
  not yet run on a car. As built:
  - **Start.** The session reads the region, refuses another build's ECU, and saves the read as a `ccp-backup_…bin`
    that Restore Backup understands. It starts *Comparing* when the file differs, else *Syncing*. Edits made while
    comparing are only staged. `TakeEcuValues` is one undo step on the image.
  - **Writing.** Every image change (edit, undo, redo) is copied into the session's target on the editing thread.
    Live mode then writes it in the background, one batch at a time. Each batch is checked first with one
    BUILD_CHKSUM of the region against what the session last wrote. A mismatch (another tool's write, or a reboot
    restoring flash) stops sync instead of overwriting. Runs are merged up to 4 bytes apart, as in Phase 5.
  - **Engine running.** Cell edits are written with the engine running, since that is what live tuning is for.
    Sending the whole file is refused while `engine_speed_16bit` is above zero, because a multi-run write is not
    atomic.
  - **Enable byte.** It is never written: the ECU's value wins, and `EnableByteDiffers` reports a file that
    disagrees.
  - **Failures.** A failed or unverified write, or the CCP session leaving Connected, stops sync and marks the
    failed run's bytes *Failed*. Nothing more is written until `RefreshAsync` re-reads the region (after a
    reconnect).
  - **Cell states.** `StateOf(item, x, y)` reports InSync / Pending / Writing / Failed.
- **6d, editor UI** (a sub-tab of the CCP tab). Table browser with search, units filter and "changed" markers.
  Grid with heatmap colouring and axis headers in real units. Selection operations: set, add, multiply,
  percent change, interpolate, smooth. Paste from Excel, undo/redo, comparison against the original file.
  *Done in code 2026-10-24* (`Controls/CcpTuningPanel*.cs`, the CCP tab's **Tuning** page beside Memory; operations
  in `Services/Tuning/TableEdits.cs`, tested by `TableEditsTests`; end to end in `CcpControlUiTests`). Open
  Calibration loads any `CalibrationImage` format, and the build's A2L comes from `config/a2l/<build>.a2l` (or is
  opened by hand) only if `CheckAgainst` finds no problem. Edits are atomic undo steps. Sync controls: Start/Stop
  Live Sync (with a confirmation naming the backup), Hold edits + Apply, Refresh from ECU, and Send File / Take ECU
  Values while comparing; live sync needs the ECU identified as the file's build. The first editor (flat list,
  plain grid) was replaced the same day:

  *Editor rebuilt 2026-10-24 after the owner's RaiderLite* (`~/source/repos/RaiderLite`, the owner's own GPL
  RomRaider-style editor; its plotting code is the owner's, so it was ported here). It replaced the first editor's flat
  list and plain grid:
  - **Tree.** The generator writes subsystem GROUPs (`CalibrationGroups`: Fuel and injection › inj / injtip /
    closedloop…, Ignition and knock, Throttle, Idle, …) that the owner can rearrange in the A2L.
    `CalibrationTree` builds the browser from ROOT GROUPs and SUB_GROUPs. A2Ls without groups use the same name
    rules, and anything not listed goes under "Ungrouped". There is a filter box, kinds (tables, axes, values,
    all) and "Changed only"; changed items are bold.
  - **Grid.** `CalibrationGrid`, after RaiderLite's `TableGrid`:
    - frozen bold axis cells, RaiderLite's min → max heat colours, and red/blue borders on raised/lowered cells;
    - a corner mark for ECU sync state (orange pending, blue writing, red failed) and a "Changes" view;
    - selecting only axis points edits the shared AXIS_PTS item;
    - typing starts value entry instead of editing in place.
  - **Value toolbar.** RaiderLite's `StepField`s: Fine (one raw count by default) and Coarse (10×), each with −/+;
    Value with Set; then Multiply, Interpolate (both / vertical / horizontal, by axis position), Smooth, Revert
    (to the file), Undo, Redo, Copy and Paste.
  - **Keyboard.** RaiderLite's shortcuts: Ctrl(+Shift)+Up/Down, `[` `]` `+` `_` `*`, Shift+I/V/H, Ctrl+C/V/Z/Y,
    and Ctrl+G for the graph.
  - **Status line.** X, Y, value, raw (hex), address and ECU state of the current cell.
  - **Graph.** RaiderLite's Direct2D plotting (Vortice 3.8.3, GDI+ fallback; `LOTUS_GDI_GRAPHS=1` forces GDI+):
    - lines per row (or per column when transposed), or a 3D surface you drag to rotate;
    - beside a map, below a curve; the file's values are dashed behind a changed curve;
    - selection is linked both ways; right-click copies the graph as an image.
    The UI test checks that Direct2D draws in this x86 app. Rendered against the stock B132E0091.CRP, the AFR base
    map matches RaiderLite's view of the same calibration.
- **6e, live operating point.** Stream each table's `InputQuantity` measurements over DAQ (alongside the
  edits, through the shared `CcpMaster`). Highlight the active cell and the four cells being interpolated,
  with a trail of recent hits. Tables with `NO_INPUT_QUANTITY` can be edited but show no cursor.
  *Done in code 2026-10-24*; not yet used on a car. As built:
  - **Inputs are raw.** The lookups compare raw inputs with raw axis points after their own truncation
    (`lookup_3D_uint8_interpolated` uses `input & 0xff`; the 8-bit 2D lookup and `lookup_3D_uint8` take a byte).
    So a binding is the expression the lookup sees, mask included, and the cursor places it on the raw axis.
    A VIRTUAL measurement's FORM formula therefore reads its inputs' raw values as X1…Xn.
  - **Drafting.** `A2lTool extract-inputs <decompile.c> <build> [--aliases <older catalog>] --out-dir
    LotusECMLogger/config/a2l` writes `<build>.inputs.csv` (`AxisInputs`). It walks every `lookup_*` call, matches the
    axis argument to an AXIS_PTS by name, and keeps an input only when every call site that does not pass a constant
    agrees and it comes down to the catalog's RAM variables, numbers and `>> << & | ^ + - * / ~`. A local of the
    calling function is followed to the one variable it holds (through a getter that only returns it; its constant
    defaults and fault values ignored; one the ECU clamps at its maximum is left unmasked, since the cursor clamps at
    the axis end). `DAT_` and type_address globals are named by catalog address. A narrowing cast followed by a right
    shift or division must keep the bits the lookup reads. `--aliases` reads an older decompile's names by address
    when the catalog has renamed symbols since. The `note` column says how each row beyond a plain call was found.
    Array/struct accesses, other calls, conditionals, offset axis pointers (`CAL_x + 5`) and call sites that disagree
    are listed as skipped.
  - **Coverage (2026-11-05).** From the `t6-patch` decompiles, with `--aliases` for the catalogs' renames: C132E0278
    278 of 365 axes (218 of 273 tables get a cursor), B132E0091 238 of 289 (176 of 213). `references/C132E0278.c`
    predates the catalog's names and binds far fewer. The rest mostly have different inputs at different call sites.
  - **Review.** The CSVs are drafts: delete wrong rows, then `A2lTool generate … --force` (it reads
    `<build>.inputs.csv` beside the A2L). A plain variable becomes the axis's InputQuantity; an expression
    becomes `V_<axis>`, a VIRTUAL MEASUREMENT with a FORM formula.
  - **Limitation: gearbox-specific tables.** Tables looked up only for one gearbox (`COD[0] >> 13 & 7` choosing
    the IPS or manual table) still show a cursor on the other variant: it marks where the lookup would read.
  - **Runtime.** `LiveCursor` streams the bound axes' variables with `CcpVariableWatch` (20 Hz). It evaluates
    VIRTUAL formulas and places each input on the image's raw axis (`OperatingPoint.Locate`: clamped at the ends,
    repeated points give fraction 0).
  - **Display.** The Tuning grid outlines the cells being interpolated, with a dot at the exact point and a fading
    trail; one bound axis draws a line across the grid. The graph draws a dashed line and a dot on the lines view,
    or a dot on the surface. A live line under the grid gives each input (physical and raw) and the interpolated
    value. The Cursor switch frees the DAQ lists, e.g. for the High-Speed Log.
- **6f, recording and replay.** Tune and log at once, then replay the log to see which cells the ECU read.
  *Done in code 2026-11-05*; not yet used on a car. As built:
  - **What a recording is.** `X.csv`, a high-speed log of every variable an A2L axis reads (one DAQ list at
    20 Hz holds either build's 37–45 inputs) plus a chosen preset's channels; `X.edits.csv`, each verified write to
    calibration RAM with its bytes before and after (and runs a refresh found changed); `X.cal-start.bin` and
    `X.cal-end.bin`, the CAL range when recording started and stopped. The snapshots come from live sync's copy of
    the ECU when one checksum confirms it, else from a full read (about 9 s on the GT430).
  - **The log says how to read it back.** Every high-speed log's preamble now has a line per channel
    (`# channel: name @0xADDRESS size=N signed=0|1 scale=… offset=… rate=…Hz unit=…`, `LoggedChannel`) and the
    build, so values (written in physical units) turn back into exact raw values. Older logs give only address,
    size and unit; replay takes their scaling from the A2L measurement at the same address.
  - **One clock.** Writes are stamped on the log's clock (the last row's adapter time plus the time since), not the
    PC's, so they line up with the samples.
  - **Recording (`TuningRecorder`).** Its own `HighSpeedLogService` on the shared session (DAQ owner "Tuning
    recording"), so the High-Speed Log tab can run beside it if the ECU has lists for both. While it runs, the cursor
    reads its latest values (`IRawValueSource`) instead of starting a watch per table, so switching tables
    reconfigures no DAQ and costs the log nothing. It records whichever live sync session is running, started before
    or during the recording.
  - **Replay (`TuningRecording`, `ReplayCalibration`).** Opens the log and its side files. Each channel is kept as
    its changes only, so an hour's log stays small. The calibration at time t is the start snapshot with the writes
    up to t applied (undone when seeking back), so axes edited mid-run are used from the moment they changed. A
    replay is read-only; Close Recording returns to the calibration open before it.
  - **Cells read (`CellActivity`).** For the shown table and the whole recording or a Shift+dragged range: every
    stretch between input changes (or writes) is shared among the cells the lookup interpolates between, by its
    bilinear weights, on the axes of that moment. Cells are shaded white to deep orange by time (square root),
    grey where never read; the tooltip gives seconds and share. An axis with no input spreads its share along it.
  - **Timeline.** Play and pause at 0.25–16×, click or drag to seek, a tick at each write.
  - **Not yet.** Per-cell statistics of another channel (e.g. mean wideband error per cell, from the AEM source),
    and dimming tables that a mode flag says were not in use.
- **6g, ECU load monitor.** *Done in code 2026-11-17*; not yet on a car. While tuning, show whether the ECU is
  keeping up, and what the app's own DAQ lists cost it. Read from both decompiles
  (`t6-patch/disassembly/evora/{C132E0278,B13200091}`), `C132E0278/analysis/RUNTIME_ARCHITECTURE_ANALYSIS.md`, and the
  GT430 program's disassembly of the main loop (the decompile gives two pairs of timestamps the same names).
  - **What the firmware measures.**
    - The **background loop** (`main`) runs with no wait, and it computes load, fuel, spark, torque and throttle
      request. So there is no idle time and no "CPU %". The loop period is the measure that matters: it is how old
      those results can get.
    - The **CCP background step** (`flexcan_diagnostics_tx`, run each loop pass when `CAL_ccp_enable` is set) works
      through a pending BUILD_CHKSUM 256 bytes per pass, then sends the reply. Live sync's checksum before each
      batch therefore adds to the loop.
    - The **2 kHz timer ISR** is the lowest-priority interrupt (INTC priority 1). It runs eleven rate slots and
      times each one. Times are TCR1 ticks of 0.1 µs (24-bit wrap, handled by the firmware). They are wall time,
      including preemption by crank/injection (14), knock (15) and CAN (2–3) interrupts.
    - The slots nest. Slot 0 is the whole ISR (budget 500 µs). Slot 2 (200 Hz) contains slots 3–10, and slot 6
      (10 Hz) contains 7–10. Slot 11 of the max array is the longest ISR entry-to-entry period.

      | Slot | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
      |---|---|---|---|---|---|---|---|---|---|---|---|
      | Rate | ISR | 1 kHz | 200 Hz | 100 | 50 | 20 | 10 | 5 | 3.33 | 2 | 1 |

    - **Maxima are sticky.** The ISR clears the slot maxima and the period min/max when
      `task_timing_stats_reset_request` is non-zero, then clears the request. The main-loop and CCP-background
      maxima are only reset at power-on. Because the ECU holds the peaks, sampling slowly misses none.
    - **Stack watermark.** There is no heap; RAM is laid out statically, so "free memory" means stack headroom.
      `freeram_fill_0x55` fills 0x4000F000–0x4000FDFF with 0x55. Each loop pass, `freeram_counter` walks a scan
      pointer up 16 bytes while the sentinel is intact, and steps it down once the stack (growing down from
      0x40010000) has written there. The pointer therefore sits at the deepest the stack has reached.
      - Used = 0x40010000 − ptr; free = ptr − 0x4000F000. The minimum shown is 512 B, because the top 0x200 bytes
        are not filled.
      - `stack_peak_usage` is (0x40010000 − ptr) × 255 / 4096, the share of the 4 KB used, out of 255.
      - `stack_peak_found` latches in normal running. It means the scan has reached the stack, not that the stack
        overflowed. A pointer below 0x4000F000 would be a real overflow.
    - **DAQ runs inside the 2 kHz ISR** (event channels are countdowns there; `CCP-support.md`), so slot 0 includes
      the cost of every running DAQ list. The monitor measures the app's own load on the ECU.
    - `main` sets `main_diagnostic_flags` bit 1 when `SIU_RSR` bit 4 (0x08000000, WDRS in the MPC5534 manual, to
      confirm) is set: a "the last reset was the watchdog" flag readable from RAM.
  - **Variables** (`EcuLoadMap`; catalog names as of the 2026-11-17 update, addresses are what count):

    | Shown as | C132E0278 | B132E0091 | Scaling | Rate |
    |---|---|---|---|---|
    | Main loop, last | `timing_main_loop_last` 0x40002EF8 | same, 0x40002B60 | u32 × 0.1 µs | 5 Hz |
    | Main loop, max (since power-on) | `timing_main_loop_max` 0x40002EFC | same, 0x40002B64 | u32 × 0.1 µs | 5 Hz |
    | CCP background step, max (since power-on) | `timing_ccp_background_max` 0x40002F0C | same, 0x40002B74 | u32 × 0.1 µs | 5 Hz |
    | ISR period, last | `isr_period_ticks` 0x40002EEC | `etpu_elapsed_time` 0x40002B54 | u32 × 0.1 µs (nominal 500 µs) | 5 Hz |
    | ISR period, min | `isr_period_min_ticks` 0x40001710 | same, 0x400015E8 | u32 × 0.1 µs | 5 Hz |
    | Slot time, last (slots 0, 2) | `task_last_execution_time[0]`, `[2]` 0x40002EC0, EC8 | same, 0x40002B28, B30 | u32 × 0.1 µs | 5 Hz |
    | Slot time, max (slots 0–11) | `task_max_execution_time[]` 0x40002F10 | same, 0x40002B78 | u32 × 0.1 µs | 1 Hz |
    | Stack scan pointer / found | `stack_peak_addr` 0x40001688 / `stack_peak_found` 0x40001680 | same, 0x40001578 / 0x40001570 | address; bool | 5 Hz |
    | CCP transmit stalls | `ccp_tx_stall_count` 0x40002530 | same, 0x40002260 | u8 count (Δ since watching began) | 5 Hz |
    | Engine sync losses | `engine_sync_reset_count` 0x4000173A | same, 0x40001612 | u8 count (Δ since watching began) | 5 Hz |
    | Reset maxima (write only) | `task_timing_stats_reset_request` 0x400016F3 | same, 0x400015D7 | write 1 | — |

    - Two DAQ lists. Each 4-byte value fills a frame, so the three counters and the stack flag ride in the first
      three: 8 frames at 5 Hz and 12 at 1 Hz, about 52 frames a second, under 3% of the 2,000 frames/s the ECU's
      DAQ queue drains. The slow-moving maxima share the fast list because a third list would cost more than the
      frames.
    - The interrupt-period maximum is slot 11 of the max array, so `isr_period_max_ticks` is not streamed.
    - Other builds get a map once their decompile has been checked. The slot structure is assumed to be the same
      in every build: B132E0091's code has the same shape, and its slot 11 is the ISR period.
  - **As built.**
    - **`EcuLoadMap`** (`Services/Tuning/EcuLoad.cs`): the per-build address table and its channels. It is not
      resolved from catalog names, which drift; `EcuLoadTests` checks every address against the build's catalog
      (inside a symbol of the size read).
    - **`EcuLoadSample`**, **`EcuLoadCounters`**, **`EcuLoadText`:** the figures from any `IRawValueSource` (µs, stack
      bytes), the warning levels, counter increases (wrapping at 256, reset when a replay seeks back), and the strip's
      segments. All pure, with tests.
    - **`EcuLoadMonitor`:** the two lists on the shared session (DAQ owner "ECU load"), through a
      `CcpVariableWatch` that now takes a rate per variable and an owner name. `ResetMaximaAsync` writes 1 to the
      reset byte with `WriteVerifiedAsync` allowed exactly that byte; the ISR clears it within 500 µs, so a
      read-back of 0 is taken as success.
    - **Start order.** The page's watch starts once connected and identified, and is not restarted per table.
      GET_DAQ_SIZE resets the ECU's whole transmit queue, so a per-table cursor restart can drop a sample; the
      held maxima make that harmless.
    - **Recording.** With the ECU switch on, Record adds the map's channels to the log and stops the page's own
      watch first, so the lists are not held twice. While recording the strip reads the recorder, and a replay
      shows the strip at time t. Loop time can later be plotted against rpm.
  - **UI.**
    - **Tuning page:** an ECU switch beside Cursor (on by default; off frees the lists). Below the live line, one
      strip, for example: `ECU  loop 1.92 ms (max 3.41)   ISR 118 µs (max 286 of 500)   tick late max +41 µs
      stack 1.2 of 4 KB   CCP stalls 0   sync losses 0`.
    - **Colours:**

      | Signal | Amber | Red |
      |---|---|---|
      | Slot 0 max | over 250 µs | 500 µs or more (a tick overran) |
      | ISR period max | over 550 µs | 1,000 µs or more (a tick was missed) |
      | Stack | 75% used | 95% used (past 100%: below the sentinel area) |
      | CCP stalls | rising | — |
      | Sync losses | — | rising |

      The main loop has no known budget, so it shows its value without a colour.
    - **Clicking the strip** opens the slot table (rate, period, last, max, max as a share of the period), the
      interrupt period, main loop, CCP step and stack, and **Reset maxima** (live watch only).
    - Dropped from the plan: loops per second. The loop never waits, so its rate is 1 / its period, which the
      strip already shows.
  - **Not yet.**
    - The slot table on the Traffic tab, beside the DAQ list owners, to show what starting the High-Speed Log costs
      in slot 0.
    - **MPC5534 registers.** Read them only by memory upload, never in a DAQ list. The DAQ copy runs inside the
      2 kHz ISR, and a bus error there takes the ECU down. Bench-check each address first.
      - `SIU_RSR` 0xC3F9000C (`siu_rsr` in both catalogs) is the cause of the last reset (power-on, external,
        loss of clock/lock, watchdog, checkstop, software). Read it once on connect; "last reset: watchdog" after
        a session is the sign of a crash. `main_diagnostic_flags` bit 1 may give the watchdog case from RAM.
      - FlexCAN A `ECR` 0xFFFC001C holds the transmit and receive error counters of the OBD-II bus, with the
        app's traffic on it. It is safe to read; poll it at 1 Hz by upload. Do **not** read `ESR` (0xFFFC0020):
        its error bits clear on read.
      - Lower value: the eTPU idle count (presence and offset on the MPC5534's eTPU to check; in neither catalog)
        and the eQADC `FISRn` overflow flags (ADC queue overruns).
      - Not available: the e200z3 has no memory-mapped performance counters. The time base, decrementer and
        watchdog are SPRs, which CCP cannot read.
    - Maps for the other builds (C132E0271, A132E0263, E132E0288, A138E0112).
  - **Catalog notes** (the owner's): the 2026-11-17 update applied the renames. Still open in C132E0278: the
    duplicate `timer_main_start1` (0x40002EF0, TCR1 at the top of the loop) and `timer_main_start2` (0x40001A2C, the
    core time base there); the stack symbols keep their old comments, and `stack_peak_usage` could be typed
    `u32_factor_1/255` to read as a percentage.
  - **To check on the car:**
    - The main-loop period at idle and at high rpm (expected to grow with rpm as crank and injection interrupts
      preempt it).
    - Slot 0 with only the Tuning page's lists, against with the High-Speed Log running too.
    - The stack figure after a drive, and that Reset maxima brings the slot maxima down.

## 5. Live tuning: findings that shape the design

All from `references/C132E0278.c` and the symbol catalogs in `LotusECMLogger/config/highSpeedLogger/database/`.
`references/` is gitignored, so the decompile and the line numbers cited below exist only in a local copy.

**The calibration file is a straight copy of CAL RAM.** `copyCAL2RAM` (`C132E0278.c:10127`) copies flash
0x20000 to CAL_base (0x40008654), 0x1A6B words = 0x69AC bytes. File offset = address − CAL_base, for both a
CAL-region dump and the 64 KB Snapshots calibration download. The CVN is a CRC16 over the CAL area computed
at boot (`C132E0278.c:10144`).

**The symbol catalogs already describe table structure by naming convention.** A table is a flat array
`CAL_name`, with axes `CAL_name_X_<qty>` and optionally `CAL_name_Y_<qty>`; the data length is X × Y. For
example `CAL_inj_warmup_factor_ips` is `u8_factor_1/64[192]` with a 12-entry load X axis and a 16-entry
coolant Y axis. C132E0278 has 235 X axes and 90 Y axes; B132E0091 has 199 and 76. This is useful when writing
A2L files, though the app itself will read tables from the A2L.

**2D tables store X fastest.** `lookup_3D_uint8_interpolated` reads `lut[y * size_x + x]`
(`C132E0278.c:22512`), so each Y value is a row and X runs along it.

**Lookups compare raw values and transform their inputs.** `lookup_3D_uint8_interpolated` takes 16-bit
inputs but uses `input & 0xff` (`C132E0278.c:22481`), and compares against raw axis values. Each of the eight
lookup variants handles edges and repeated axis values in its own way.

**What the lookup inputs actually are.** A survey of every `lookup_*` call
(`tools/lookup_survey.py`; a text parse of the decompile, so counts are approximate) found
484 input arguments across 281 tables. These are lexical categories, not proof that an expression is
DAQ-observable: the script recognises generated local names but misses renamed locals. For example
`_load_for_xtau` and `_load_mass_per_time` are declared in `interrupt_timer_2000hz` and classified as globals.
Check declaration scope, RAM symbols, calculations and execution conditions before assigning an A2L input.
The percentages below describe the heuristic output; the observable shares require a scope-aware audit.
The script reports constants separately, but cannot recover conditions selecting alternate inputs:

| Kind | Share | Example | Observable over DAQ? |
|---|---|---|---|
| A. Bare identifier (heuristic global) | ~79% | `CAL_sensor_tmap_expected_temp` X ← `engine_speed_8bit` | Only after confirming a RAM symbol |
| B. Expression without recognised locals | ~14% | `CAL_ign_dwell_time` Y ← `sensor_adc_ecu_voltage >> 2 & 0xff` | Only after verifying every dependency is observable and reproducing its calculation |
| C. Constant input (~5%); conditional alternatives need manual analysis | ~5% | `CAL_ign_comp_tps_*` Y ← `accel_pedal_latched >> 2` or `cruise_tps_commanded >> 2`; `CAL_idle_comp_tps_while_cranking` X ← `baro >> 2` or `0xff` | Only with the condition modelled |
| D. Stack temporary or function return value | ~2% | `CAL_fuel_pump_command` Y ← `estimate_required_injector_flow()` (`C132E0278.c:57469`) | No |

Also:
- **49 tables are looked up from more than one place**, and 42 table axes get different inputs at different
  places.
- **Most lookup results are stored in a global** (e.g. `ign_comp_idle_speed1`). Streaming that output and
  comparing it with a PC-side lookup would verify an input definition. This self-check is not in the plan
  (A2L can't express it) but is the strongest way to catch wrong inputs.
- **DAQ cannot sample stack temporaries.** DAQ samples in the 2 kHz interrupt, not when the lookup runs, so a
  stack slot holds something else by then.

## 6. Table definitions: A2L

CURVE and MAP are ASAP2 (A2L) concepts, not part of the CCP protocol. CCP only moves bytes; the tool learns
where cells and axes are from the A2L.

**Reader (Phase 6a).** Our own tolerant parser for the subset we need. It reads `/begin … /end` blocks and
skips unrelated unknown metadata, so A2Ls from other tools still load. Unsupported features that
affect addresses, record layout, scaling, byte order or inverse conversion make the affected items
read-only/unavailable with an explanation. They must not silently fall back to editable defaults.
No existing .NET parser was evaluated for license or maintenance. It reads:
- `MOD_COMMON` (`BYTE_ORDER`);
- `MOD_PAR` (`EPK`, `ADDR_EPK`, `MEMORY_SEGMENT`);
- `CHARACTERISTIC`: `VALUE`, `VAL_BLK`, `CURVE`, `MAP`, `ASCII`;
- `AXIS_PTS`, and `AXIS_DESCR` with `COM_AXIS`, `STD_AXIS`, `FIX_AXIS_PAR`;
- `RECORD_LAYOUT`;
- `COMPU_METHOD`: `IDENTICAL`, `LINEAR`, `RAT_FUNC`, `TAB_VERB`, `FORM`;
- `MEASUREMENT`, including `VIRTUAL`;
- `InputQuantity`;
- `IF_DATA ASAP1B_CCP`.

Tests use a small hand-written sample A2L until real files are supplied.

*As built:*
- **Supported subset.** Everything listed above except `IF_DATA ASAP1B_CCP`, plus ASCII, `FIX_AXIS_PAR_DIST` and
  `FIX_AXIS_PAR_LIST`, and STD_AXIS records laid out by Position with alignment.
- **Refused, so the item is unavailable with a reason:**
  - record layouts with anything beyond FNC_VALUES, AXIS_PTS_X/Y and FIX_NO_AXIS_PTS (for example NO_AXIS_PTS_X or
    ALTERNATE_*);
  - non-DIRECT addressing;
  - BIT_MASK or an address extension on calibration items;
  - RAT_FUNC with quadratic terms;
  - unknown byte orders and data types.
- **Read-only:** conversions with no inverse (FORM without FORMULA_INV) and READ_ONLY items.
- **Formulas:** they take C operators, including `>>` and `&`, which answers that question in §7.
- **`A2lCalibrationItem.CellAddress(x, y)`** is the single place that turns a cell into an address.

**What the supplied A2L files should contain:**

| A2L item | Used for | If missing |
|---|---|---|
| `MOD_COMMON` `BYTE_ORDER MSB_FIRST` | decoding (the MPC5534 is big-endian) | reader assumes MSB_FIRST and warns |
| `MOD_PAR` `EPK` + `ADDR_EPK` (e.g. at `CAL_prog_version`) | checking the A2L matches the connected build | user confirms the build by hand |
| `MOD_PAR` `MEMORY_SEGMENT` for the CAL RAM range | Phase 5 write guard | falls back to `CCP-support.md` §7 |
| `IF_DATA ASAP1B_CCP` (CRO/DTO IDs, station 0, DAQ lists, `RASTER` events) | CCP settings | falls back to the built-in target profile |
| `CURVE`/`MAP` with `COM_AXIS` → `AXIS_PTS` | table layout (this firmware stores axes separately) | — |
| `FIX_AXIS_PAR` | the `lookup_*_noaxis(shift, …)` tables (raw axis spacing 2^(8−shift) within the unwrapped input range: these routines index `(input << shift) >> 8`. For shift 3 the spacing is 32, not 8) | — |
| `InputQuantity` on each `AXIS_DESCR`, pointing at a `MEASUREMENT` or `VIRTUAL` measurement | live cursor | table editable, no cursor |

The Vector sample A2L referenced in `CCP-support.md` §9 is `MSB_LAST` (C16x); the T6 needs `MSB_FIRST`.

**How the survey's input kinds map onto A2L:**
- A → only after verifying the identifier is a RAM global, `InputQuantity` pointing at a `MEASUREMENT`.
- B → after verifying dependency scope and observability, `InputQuantity` pointing at a `VIRTUAL` measurement with a formula (see the formula item in §7).
- C and D → `NO_INPUT_QUANTITY`.

**What A2L cannot express, dropped for now:**
- more than one input per axis (the 49 tables looked up from several places, some under conditions);
- the lookup-output self-check;
- lookup-specific behaviour (`& 0xff` masking, edge rules), which the app has to know per lookup variant.

A vendor `IF_DATA` block (ignored by other tools) could carry these later without leaving A2L.

## 7. Risks and things to verify

**To verify while building**
- **Runtime variable registry:** validate table header/count, the zero terminator and semantic index
  bindings against each actual firmware image before replacing inferred channel sizes. The decoder
  is implemented; the simulation driver reads the full registry over CCP; hardware-session discovery and catalog reconciliation remain Phase 2 work.
- **A2L map storage order:** pinned 2026-10-24. `ROW_DIR` with the first AXIS_DESCR as X is what the firmware
  reads (§4, "Before Phase 6: A2L generator"). Still to confirm: that CANape/INCA read `ROW_DIR` the same way.
- **A2L formulas:** our reader evaluates `>>`, `&`, `|`, `^` and `~`, so type B inputs can be expressed as VIRTUAL
  measurements. Whether other tools accept those operators is unverified.
- **Reflash checksum:** settled 2026-11-16 (owner): a full calibration dump can be converted to a CRP and flashed.
  So Save As output goes through Tools > Create CRP File… and the T6E Calibration
  Flasher. Not yet done end to end with a live-tuned file.

**Needs hardware** (`CCP-support.md` §12)
- BUILD_CHKSUM reply timing on real ECUs (sets `ChecksumPassTimeout`; 20 ms per 256-byte pass is a guess).
- ~~J2534 receive pattern and command latency.~~ Resolved on a 2011 Evora NA (B132E0091), 2026-10-24. Blocking
  `ReadMsgs(1, 5 ms)` under the I/O lock: 32 ms per command (self-test: min 17, mean 32, p95 36 ms; 25 KB CAL
  read in 160 s). With the Windows timer at 1 ms: 20 ms. Sending without our lock: 59 ms (the DLL holds its own
  lock through the wait). Polling with zero-timeout reads and 1 ms sleeps outside the lock: about 1.7 ms per
  command (5,000-byte read in 1.7 s, previously 20.6 s). ECU side: the 0x350 RX handlers are interrupt handlers
  that dispatch and write the CRM mailbox immediately, so the ECU adds well under 1 ms.
- First car self-test (same car, before the polling fix): all checks passed except latency; DAQ event rates
  99.7/49.9/19.9/10/2/1 Hz, checksum matches read-back at about 1 ms per 256-byte pass, 753-entry registry
  "T6-V00BU 18/12/2014", 0 timeouts, strays or malformed frames across 7,251 commands.
- Self-test after the polling fix (same car and adapter, `dc1f739`): all checks PASS in 15.9 s. Latency min 1.07,
  mean 1.78, p95 2.67 ms (session max 102.5 ms, a single outlier); CAL read 25,048 B in 8.8 s; registry 1.6 s;
  checksum about 1.3 ms per pass; DAQ rates unchanged; 0 timeouts, strays or malformed frames across 7,318 commands.
- Same session: calibration read/save/compare, the variable watch, and the ported High-Speed Log (with AEM, with and
  without the CCP tab sharing the session) all worked. This is Phase 3's live-car re-check. The guarded write also
  worked: refused while the engine turned, then an engine-off single-byte write, read-back and Restore Backup.
  Phases 1–5 are now verified on a car.
- TEST/CONNECT to a non-zero station address. The master only ever uses station 0x0000, so this should not
  arise.
- One live logging re-check after the Phase 3 port, including concurrent reads and AEM polling.
- 2010 Evora and IPS TCU on hardware: deferred with the scope decision in §2.
- Explain the enable-byte prerequisite on connection failure: a disabled T6 cannot enable itself over CCP.
  Enabling requires a calibration that sets the byte, flashed by other means.

**Operational risks**
- **Writes are live.** DNLOAD into CAL RAM changes engine behaviour on the next lookup.
- **Writes are not atomic.** A multi-cell edit takes several DNLOAD commands, so a lookup can see a table that
  is only partly updated. Hold mode only stages edits on the PC; Apply still sends multiple non-atomic
  writes. Recommend engine off for large edits; Hold is not an atomicity guarantee.
- **One J2534 device.** Everything that talks CCP goes through the shared `CcpMaster`.

**Coverage limits**
- Live tuning works only for builds with an A2L.
- The lookup survey covers C132E0278 only, the one decompile in `references/`.

## 8. Initial implementation and validation

Phase 1 code lives in `LotusECMLogger/Services/Ccp/`; the linked-source
`CcpSimulator` project shares the protocol sources; `LotusECMLogger.Ccp.Tests` runs on macOS/Linux/Windows without loading WinForms or J2534.
The fake slave models only these firmware families, not every CCP implementation. It advances checksum
work explicitly in 256-byte passes and emits DAQ frames deterministically, without a real-time scheduler. Oversized transfer buffer corruption and last-ODT metadata corruption
are explicitly outside the fake's coverage; they must be prevented by the master.
Guarded write orchestration is Phase 5 work: neither the frame factories nor `CcpMaster.WriteVerifiedAsync`
(range-limited, read-back verified, but without engine-off/backup/build/enable-byte guards) are safe to expose in the UI.

Static cross-checks on 2026-10-07 used the sibling `LotusECU-T4e` exports:
`disassembly/evora/C132E0278/C132E0278.c`, its `_symbols.csv`,
`disassembly/evora/B13200091/B13200091.c` and `disassembly/evora/E132E0288/C132F0395.c`.
Decompile line numbers vary as labels are updated. No new hardware validation is claimed.

Validation on 2026-10-07: `dotnet test LotusECMLogger.Ccp.Tests --configuration Release`
and a Windows-targeted application cross-build with `-p:EnableWindowsTargeting=true`.
The transport compiles against J2534-Sharp.Core 2.0.4; adapter I/O still requires a Windows bench check.


**Phase 3 (2026-10-12).** The pre-port command sequence was first moved verbatim into a pure builder that the
service used, and its frames for all 11 shipped presets (every channel at its default rate) were frozen in
`LotusECMLogger.Ccp.Tests/Fixtures/HighSpeedLog`. The planner then took its limits, event channels and prescalers
from `CcpTarget` (fixtures unchanged), and `HighSpeedLogService` was rebuilt on `CcpMaster` with AEM polling moved to
`AemWidebandSource`; the builder was deleted. The golden test now runs the ported logger against the simulator and
compares its configuration CROs, normalised only for DLC 8 padding, the GET_CCP_VERSION check and GET_DAQ_SIZE's DTO
bytes, with the frozen frames; a single changed fixture byte fails it. Service tests cover decoding to events and
CSV, the per-list stop plus DISCONNECT, the AEM merge, a silent ECU, identification and timestamp unwrapping (now by
signed difference, so a slightly older AEM frame is not taken for a counter rollover). Not yet run on a car.

**Phase 2 (2026-10-12).** `CcpMaster` lives in `Services/Ccp/CcpMaster*.cs`. `SimulatedCcpTransport` runs the
single-threaded fake under a lock and advances virtual time from `Read` (capped at a multiple of wall time), so tests
exercise the real receive thread. Tests cover the §10 session byte for byte (stop is per list), silent-bus timeouts,
lost/stray/cancelled replies and recovery, error replies, whole-operation serialisation, transport faults,
interrupted and unverified writes, 64 KiB checksum splitting, identification, registry discovery, list allocation,
re-initialisation of lists left prepared by a failure, and memory access while DAQ streams. `dotnet run --project
CcpSimulator` against the GT430 CRP now repeats the verification through `CcpMaster`: it identifies C132E0278
from the CAL ID, reads the 753-entry registry and every symbol, and checksums the CAL while about 5,500 DAQ samples
stream, with no stray, malformed, unrouted or dropped frames. No hardware validation is claimed.

The firmware-backed simulator was verified against `EMS/C132E0278.CRP`: all 753 exported objects
read through CCP, full CAL checksum, RAM writes, ten 100 Hz DAQ samples and reset restoration.
The simulator preserves the stock enable byte (2, FlexCAN C). JSON profiles bind alternate images
by PROG SHA256 and supply boot-copy and registry locations; alternate-address synthetic tests
exercise that path. This does not execute PowerPC code or simulate engine-control physics.
