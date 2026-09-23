# Wafer Metrology Tool Simulator

A simulated semiconductor metrology tool, built to explore the kind of software
described in job postings for equipment/automation engineering roles: multithreaded
C++/C# machine-control software, a Windows GUI, and SECS/GEM-style host
communication over TCP.

Loosely modeled on cassette-to-cassette wafer stress/bow measurement tools (the
kind FSM and similar companies build): load a cassette, scan each wafer with a
simulated laser, compute bow, display a live heatmap, and report everything to a
remote "factory host" over the network.

## What it demonstrates

- **Multithreading**: a dedicated worker thread runs the wafer-processing loop;
  each wafer's scan uses its own producer (`WaferScanner`) and consumer
  (`WaferAnalyzer`) thread pair, connected by a bounded, thread-safe queue
  (`BlockingCollection<ScanPoint>`) — backpressure, cancellation, and a pause
  gate (`ManualResetEventSlim`) are all handled explicitly.
- **A state machine** (`ToolStateMachine`) that only allows legal transitions
  (Idle → Running → Paused/Alarm, etc.), thread-safe, with unit tests.
- **A Windows desktop GUI** (WinForms, built entirely in code — no designer),
  including a custom-drawn wafer heatmap control (GDI+), color-coded cassette
  slots, and safe cross-thread UI updates (`BeginInvoke`).
- **SECS/GEM-inspired networking**: a hand-rolled length-prefixed binary protocol
  over TCP (HSMS-style framing), an equipment-side server and a host-side client,
  supporting remote Start/Stop/Pause/Resume/Reset commands and live event/alarm
  reporting — proven with an interactive `HostSimulator` console client that can
  drive the real GUI app live, over a socket.
- **C++**: a parallel set of programs (`cpp/`) covering the same concurrency
  patterns from first principles (`std::mutex`/`condition_variable`), OOP/RAII,
  STL, and common DSA interview patterns.
- **Automated tests** (xUnit) for the state machine and the network codec.

## Project layout

```
csharp/
  WaferCore/         Class library: domain logic, threading, TCP protocol
    Comms/            SecsMessage, Secs (message catalogue), SecsCodec,
                       EquipmentServer, HostClient
  WaferCore.Tests/    xUnit tests
  WaferConsole/       Console demo of WaferCore (no UI)
  WaferUI/            The WinForms tool itself
  HostSimulator/      Interactive "factory host" console client
cpp/                  Standalone C++17 practice programs (see cpp/README.md)
docs/                 Sample exported scan data
```

## Running it

Requires the [.NET SDK](https://dotnet.microsoft.com/download) (10.0+).

```
cd csharp
dotnet run --project WaferUI
```

In the app: set a wafer count, **Load**, then **Start**. Try **Pause**/**Resume**/**Stop**,
tick **Fault on slot 3** to see the alarm path, click a finished slot to inspect its
heatmap, and **Export CSV** to save scan data.

### Driving it remotely (SECS/GEM-style)

With `WaferUI` running, tick **Server (port 5555)**, then in a second terminal:

```
cd csharp
dotnet run --project HostSimulator
```

Type `PING`, `START`, `PAUSE`, `RESUME`, `STOP`, or `RESET` — the GUI responds live,
and wafer-completion/state-change events print automatically as they happen.

### Running the tests

```
cd csharp
dotnet test WaferCore.Tests
```

## Scope note

The networking layer is **SECS/GEM-inspired, not compliant**. Message naming
(S#F#), the W-bit, system-byte transaction matching, and the length-prefixed
HSMS-style framing follow the real standards. The message *body* is simplified
to key=value text rather than SECS-II's binary typed items. Real HSMS control
messages (Select, Linktest, Separate) aren't implemented — only data messages.

## Author

Md Shafin Ahmed — [GitHub](https://github.com/ShafinRME)
