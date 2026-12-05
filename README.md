# BACnet B-SS (Smart Sensor) - C# example

A minimal, copy-paste-friendly example showing how to implement the BACnet
**B-SS (Smart Sensor)** device profile in C# / .NET, using the
[CAS BACnet Stack](https://store.chipkin.com/services/stacks/bacnet-stack). It
listens on **BACnet/IP (UDP 47808)**, answers **ReadProperty** requests, and
is discoverable via **Who-Is / I-Am**. Its three sensor readings change over time
the way real ones do, and a broken sensor shows up as a **fault** a client can
read. The sensors themselves are [simulated](#the-sensor-simulation);
everything BACnet does with their readings is real.

It is the C# edition of
[BACnetProfileExample-B-SS-CPP](https://github.com/chipkin/BACnetProfileExample-B-SS-CPP):
the same device, checked by the same [Wire Tests](#wire-tests). It calls the
CAS BACnet Stack through **P/Invoke**, using the stack's own C# adapter
(see [How the C# binding differs](#how-the-c-binding-differs-from-the-c-and-nodejs-editions)).

- **[TUTORIAL.md](TUTORIAL.md)** - how to extend this example and how to review
  it for conformance. Read it when you start turning this into your own device.
- **[docs/PICS.md](docs/PICS.md)** - the Protocol Implementation Conformance
  Statement: every object, every property, and who answers it.

> **Versions:** this document describes **example v1.2.1**, built and verified
> against **CAS BACnet Stack 6.0.23** (`6.x` @ `1e7dffe2b`, loaded as the
> native library its CMake `windows-x64-dll` preset builds, through the
> stack's own `adapters/csharp/`), at
> **Protocol_Revision 30**, with the vendored C# `common/` helper at **v1.2.0**
> and `wiretest/` at **0.7.0**. Running the example prints all three versions -
> if what it prints disagrees with this line, trust the program and check
> `CHANGELOG.md`.

## What is the B-SS (Smart Sensor) profile?

**B-SS (BACnet Smart Sensor)**, defined in Annex L of ANSI/ASHRAE 135, is the
simplest BACnet device profile - the standard describes it as *"a simple
sensing device with very limited resources."* It is meant for inexpensive,
fixed-function sensors (temperature, humidity, occupancy, a contact, ...) that
mostly just need to **report what they measure** when asked.

A B-SS device answers **ReadProperty** and is discoverable. It does not have
to support **WriteProperty** (a smart sensor is read-only), **alarming /
event reporting**, **scheduling**, or **trending**, and this example
implements none of them on purpose.

**But it is still a full BACnet device.** Even the simplest profile must
present the standard object model - a **Device** object, a **Network Port**
object (every device needs one), and its sensor objects - and each object
must expose all of its **required properties**. The CAS BACnet Stack
generates most of those automatically (Object_Identifier, Object_Type,
Status_Flags, Object_List, Protocol_*, ...); this example supplies the
handful that are application-specific. The result is conformant for
**Protocol_Revision 30**. [docs/PICS.md](docs/PICS.md) lists every property
and who answers it.

More: [the B-SS profile](https://bacnetstack.com/documentation/profiles/b-ss/) on
bacnetstack.com, and [all the profiles](https://bacnetstack.com/profiles/).

## The device this example creates

```
Device 389001  "Chipkin Example B-SS"   (Vendor 389 - Chipkin Automation Systems)
    │
    ├── Analog Input 1       "Bronze"      Present_Value  21.5 -> ramps 18.0 .. 26.0  (REAL, degrees Celsius)
    ├── Binary Input 1       "Emerald"     Present_Value  toggles every 3 s     (0 = inactive / 1 = active)
    ├── Multi-State Input 1  "Hot Pink"    Present_Value  1 -> 2 -> 3 every 4 s (state, 1..3)
    └── Network Port 1       "Vermilion"   the BACnet/IP port     (required on every device)
```

## The scenario: a sensor a controller reads

What a B-SS is for, in one sentence, from Annex L.4.5 of ANSI/ASHRAE 135-2024:
*"Ability to provide values for any of its BACnet objects upon request."* A
controller or workstation (any BACnet client, or the Python client in
[`tests/`](tests/README.md)) reads the sensor and gets what it is measuring
**now**:

1. The client finds the sensor with **Who-Is** and reads its `Object_List`.
2. It reads Analog Input 1 `Present_Value` - say `22.0` - and again a few
   seconds later - `23.5`. The reading follows the (simulated) room temperature,
   0.5 C a second. Binary Input 1 and Multi-State Input 1 change too.
3. **When it fails - a broken sensor.** When the sensor wire breaks, Analog
   Input 1 `Reliability` reads `open-loop` (4) and the **FAULT** bit of
   `Status_Flags` is TRUE (clause 12.2.7 derives FAULT from Reliability). The
   reading stops changing. Repair the wire and `Reliability` returns to
   `no-fault-detected`, FAULT clears, and the reading moves again.
4. **When it fails - a request it cannot serve.** Reading an object or property
   the sensor does not have, or an array element past the end, gets the error
   clause 15.5.1.3.1 names (`unknown-object`, `unknown-property`,
   `invalid-array-index`); a WriteProperty gets a **Reject**
   `unrecognized-service`, because a B-SS is read-only.

### The sensor simulation

A real smart sensor samples a thermistor, a contact and a selector switch. This
example has none of them, so it **simulates** them - scaffolding that is not
BACnet code, in section 2 of [`Program.cs`](Program.cs)
(`SensorSimulationTick()`, called beside `BACnetStack_Tick()`). Once a second:

- the **temperature** (Analog Input 1) moves 0.5 C, ramping up to 26.0 and back
  down to 18.0;
- the **contact** (Binary Input 1) toggles every 3 s;
- the **selector** (Multi-State Input 1) steps 1 -> 2 -> 3 -> 1 every 4 s.

The **broken wire** is a test-only hook, not a feature: if the environment
variable `CAS_EXAMPLE_TEST_SENSOR_FAULT_FILE` names a file, the wire counts as
broken for as long as that file exists. The [Wire Tests](#wire-tests) create and
delete it.
Nothing on the network can break the sensor.

To port the example to hardware, replace `SensorSimulationTick()` with your own
sampling (on a timer or another thread - never block the BACnet callbacks on
slow I/O), and set `Reliability` from your hardware's own diagnostics.

## What this example supports

The example implements the capabilities below: what the B-SS profile requires,
plus one extra, marked as such, that the profile does not require.

### BIBBs (BACnet Interoperability Building Blocks)

The first three are what the B-SS profile requires. DS-RP-B is the profile's
defining BIBB; DM-DDB-B and DM-DOB-B make the device discoverable.

| BIBB | Description | Supported |
|------|-------------|:---------:|
| [DS-RP-B](https://bacnetstack.com/documentation/bibbs/ds-rp-b/) | Data Sharing - ReadProperty - B | ✅ |
| [DM-DDB-B](https://bacnetstack.com/documentation/bibbs/dm-ddb-b/) | Device Management - Dynamic Device Binding - B | ✅ |
| [DM-DOB-B](https://bacnetstack.com/documentation/bibbs/dm-dob-b/) | Device Management - Dynamic Object Binding - B | ✅ |
| [DM-DCC-B](https://bacnetstack.com/documentation/bibbs/dm-dcc-b/) | Device Management - DeviceCommunicationControl - B (extra, not required by B-SS) | ✅ |

The extra, DM-DCC-B, lets a management station tell the device to stop and
resume initiating messages
([DeviceCommunicationControl](https://bacnetstack.com/documentation/using-the-stack/device-communication-control/)).
A B-SS does not have to support it. Section 4 of [`Program.cs`](Program.cs) is
all of it, so you can drop it if your device does not want it.

### Services (executed / B-side)

| Service | Notes |
|---------|-------|
| ReadProperty | Responds to property reads (DS-RP-B). |
| Who-Is / I-Am | Answers Who-Is with I-Am, and broadcasts an I-Am on start-up (DM-DDB-B). |
| Who-Has / I-Have | Answers Who-Has with I-Have (DM-DOB-B). |
| DeviceCommunicationControl | Stops/resumes initiating messages, with an optional password (DM-DCC-B, extra). |

### Object types

| Object type | Instance | Name |
|-------------|:--------:|------|
| Device | 389001 | Chipkin Example B-SS |
| Analog Input | 1 | Bronze |
| Binary Input | 1 | Emerald |
| Multi-state Input | 1 | Hot Pink |
| Network Port | 1 | Vermilion |

Every required property of every object, and who answers it, is in
[docs/PICS.md](docs/PICS.md).

## Requires the CAS BACnet Stack (licensed product)

This example **builds against the CAS BACnet Stack, which is a commercial
Chipkin product** - it is not free or open source, and there is no
public/trial build. The stack is referenced here as the **private** git
submodule `submodules/cas-bacnet-stack` (tracking the `6.x` branch). Unlike
the Node edition (npm workspace, compiles a native addon) or the C++ edition
(compiles the stack's own source straight into the executable), the C#
edition links against a **separately built native shared library**
(`CASBACnetStack_x64_Release.dll` on Windows / `libCASBACnetStack_x64_Release.so`
on Linux) through P/Invoke - see
[Build the native CAS BACnet Stack library](#build-the-native-cas-bacnet-stack-library)
below. **To get the CAS BACnet Stack (and access to build this example),
contact Chipkin:** <https://store.chipkin.com/services/stacks/bacnet-stack> or
sales@chipkin.com.

## What's in this repository

This is a **self-contained** project. It ships:

- `Program.cs` - the example device (section 2 is the sensor simulation).
- `common/` - the shared C# helper (UDP, callbacks, CLI, keys) vendored in.
- `BACnetProfileExampleBSSCS.csproj` - the .NET build (`net8.0`), the same on
  Windows and Linux.
- `docs/PICS.md` - the conformance statement.
- `docs/objects.json` - the input to the objects-and-properties generator.
- `TODO.md` - known gaps and what is not implemented on purpose.
- `tests/` - the [Wire Tests](#wire-tests), and `wiretest/`, the shared Python
  harness they are written against (vendored, like `common/`).
- `submodules/cas-bacnet-stack/` - the **CAS BACnet Stack as a git submodule**
  (private; requires a license - see above). Its `adapters/csharp/` is
  included directly into this project (`<Compile Include>` in the .csproj,
  no NuGet package); its `source/` and CMake build produce the separate
  native shared library this example loads at run time. The adapter's
  `PropertyBufferHelper.cs` packs client requests, which a B-SS never sends,
  so it is compiled in but unused.

## Prerequisites

- **.NET 8 SDK or later** (verified with SDK 8.0.426 building `net8.0`) and
  the .NET 8 runtime.
- **Python 3** (standard library only) to run the Wire Tests.
- Git (to fetch the stack submodule).
- **To build the native library** (see below): **CMake 3.25 or later** (4.2
  or later for the stack's Visual Studio 2026 presets) - the stack's only
  build.

### Windows

- Visual Studio 2026 (or 2022) Build Tools with the C++ workload.

### Linux

- A C++17 toolchain (g++/clang++) and Ninja.

## Build

```bash
git clone --recursive https://github.com/chipkin/BACnetProfileExample-B-SS-CS.git
cd BACnetProfileExample-B-SS-CS

dotnet build -c Release
```

Already cloned without `--recursive`? Run `git submodule update --init --recursive`
first - the build needs the stack submodule's `adapters/csharp/` sources.

`dotnet build` compiles this example and the stack's C# adapter (in place, from
the submodule's `adapters/csharp/`) - it does
**not** build the native CAS BACnet Stack library the adapter calls into via
P/Invoke. That is a separate step (below), because it is a native C++ build,
not a .NET one.

More: [Building the examples](https://bacnetstack.com/documentation/getting-started/building-the-examples/)
and [stack presets](https://bacnetstack.com/documentation/configuration/presets/)
on bacnetstack.com. This example uses a library built with the stack's default
options. For a smaller library, the `STACK_OPTION_PROFILE_B_SS` preset turns on
the services this example uses; choose its object types (Analog, Binary and
Multi-State Input, Network Port) yourself.

### Build the native CAS BACnet Stack library

The C# adapter's P/Invoke declarations resolve
`CASBACnetStack_x64_Release.dll` (Windows) / `libCASBACnetStack_x64_Release.so`
(Linux) from the process's own directory (or the system library search path)
at run time - there is no bundled copy and no NuGet package. **Build it yourself
from the stack submodule**: it lands in `submodules/cas-bacnet-stack/dist/`, and
`dotnet build` copies it from there into this project's build output.

**The stack library is never committed to this repository and never released.**
The CAS BACnet Stack is a separately licensed product, so the DLL / `.so` is not
in git (`.gitignore` covers every library name) and not in any GitHub Release
asset. The only copy of the library outside the submodule is the one the
`.csproj` puts in the gitignored build output (`bin/Release/net8.0/`); `dotnet
publish` never copies it.

### What a release contains (and why it won't run on its own)

Each GitHub Release has:

- `BACnetProfileExampleBSSCS-windows-x64.zip` and
  `BACnetProfileExampleBSSCS-linux-x64.zip` - the app, published
  self-contained as one file (`BACnetProfileExampleBSSCS.exe` /
  `BACnetProfileExampleBSSCS`, plus its `.pdb`; no .NET install needed), with
  `README.md` and `LICENSE`;
- `README.md`, `LICENSE` and `metrics-windows.json` / `metrics-linux.json`.

It does **not** contain the CAS BACnet Stack library
(`CASBACnetStack_x64_Release.dll` on Windows, `libCASBACnetStack_x64_Release.so`
on Linux), because that library is a commercially licensed (paid) product from
Chipkin. **The released app cannot run without it.** Before anything else, it
looks for the library in the folder that holds the executable; if it is not
there, it prints this to stderr and exits with code 1 (`--help` and
`--version` still work):

```
ERROR: This example cannot run without the CAS BACnet Stack library.

  Missing file: CASBACnetStack_x64_Release.dll
  Looked in:    C:\path\to\BACnetProfileExampleBSSCS\

The CAS BACnet Stack is a commercially licensed (paid) library from Chipkin.
It is not included in this release, so the example cannot start without it.

  - To license the CAS BACnet Stack: https://store.chipkin.com/contact-us
  - Licensed customers: build the library from the cas-bacnet-stack submodule
    (see README.md) and place CASBACnetStack_x64_Release.dll next to this executable.
```

To run a release: license the stack from Chipkin
(<https://store.chipkin.com/contact-us>), build the library from the
submodule as below, and put it **next to the executable** - in the same folder
as `BACnetProfileExampleBSSCS.exe` / `BACnetProfileExampleBSSCS`.

The stack has **one build, CMake** (`CMakeLists.txt` and `CMakePresets.json`
in the submodule; its README's "Building and testing" and AGENTS.md
"Building" list the presets). Each preset builds into
`submodules/cas-bacnet-stack/build-<preset>/` (ignored by the stack's own
`.gitignore`), and `cmake --install build-<preset>` copies the library into
the submodule's `dist/`, under exactly the name the adapter loads. It is a
customer-interface build (no test-tool exports; `CASBACNET_LIBRARY_TESTTOOL`
is off by default). Run the commands from the submodule's folder, because
`cmake --preset` reads `CMakePresets.json` from the current directory.

**Windows** - the `windows-x64-dll` preset (Visual Studio 2026, CMake 4.2 or
later; use `windows-x64-dll-vs2022` / `windows-x64-dll-vs2022-release` with
Visual Studio 2022). PowerShell or a Developer Prompt:

```powershell
cd submodules\cas-bacnet-stack
cmake --preset windows-x64-dll
cmake --build --preset windows-x64-dll-release
cmake --install build-windows-x64-dll --config Release   # -> dist\CASBACnetStack_x64_Release.dll
cd ..\..

dotnet build -c Release   # copies submodules\cas-bacnet-stack\dist\CASBACnetStack_x64_Release.dll next to the .exe
```

The install step copies the DLL only: its import library has the stack's
static-library name and stays in the build tree.

**Linux** - the `linux-x64-release-shared` preset (Ninja):

```bash
cd submodules/cas-bacnet-stack
cmake --preset linux-x64-release-shared
cmake --build --preset linux-x64-release-shared
cmake --install build-linux-x64-release-shared   # -> dist/libCASBACnetStack_x64_Release.so
cd ../..

dotnet build -c Release   # copies it next to the executable
```

The `.csproj` copies the DLL (or `libCASBACnetStack_x64_Release.so`) from the
submodule's `dist/` into the build output whenever it exists there, so build the
native library first and `dotnet build` second. Either way it lands in the
same directory as `BACnetProfileExampleBSSCS.dll`/`.exe`
(`bin/Release/net8.0/`, gitignored) - the .NET native-library resolver looks
there first.

### Why only a Release build

The stack's C# adapter selects the native library filename with `#if DEBUG` /
`#else`: `CASBACnetStack_x64_Debug` in a Debug build,
`CASBACnetStack_x64_Release` in Release. The stack's DLL presets build only the
Release configuration (`windows-x64-dll-release`, `linux-x64-release-shared`),
and the stack ships exactly one Windows DLL, x64 Release - and this `.csproj`
copies only the `_Release` library. So build and run this example in
**Release**; a Debug build looks for `CASBACnetStack_x64_Debug` instead, does
not find it, and exits with the missing-library message (see
[Troubleshooting](TUTORIAL.md#troubleshooting)).

### How the C# binding differs from the C++ and Node.js editions

The object model and callback shapes are the same as in the other editions.
What differs is how C# reaches the stack: P/Invoke into a native library,
instead of the stack compiled into the executable (C++) or an N-API addon
(Node.js). See `common/CHANGELOG.md` for the full list; the highlights:

- **No `LoadBACnetFunctions()`.** The C# adapter's `BACnetStack_*` methods are
  plain `[DllImport] static extern` declarations; the .NET runtime resolves
  the native library the first time one is called, not up front. So
  `Main()` checks first that the library file is next to the executable
  (`File.Exists`), then makes its first stack call,
  `BACnetStack_GetAPIMajorVersion()`, in a `try`/`catch` for
  `DllNotFoundException` and `BadImageFormatException`. Either failure prints
  the missing-library message and exits 1, before `PrintVersion()` and
  before a socket is bound.
- **Raw pointers, not managed buffers.** Every `Get*Property` callback takes
  `byte*`/`uint*`/`float*` out-parameters matching the native C ABI directly -
  this project is `unsafe` throughout (`<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`).
- **A separately built native library.** There is no "compile the stack into
  the executable" mode for C# and no addon build step in a package install.
  You build the native shared library once, explicitly (see above), and it has
  to be found next to the executable at run time.
- **Delegates must be rooted** in `static readonly` fields so the CLR cannot
  collect them while native code may still call back into their marshalling
  thunks - see the comments in `common/CASExampleHelper.cs` and `Program.cs`.

## Run

```bash
dotnet run -c Release -- --port 47821 --deviceID 12345
# or, after `dotnet build -c Release`, run the built executable directly:
./bin/Release/net8.0/BACnetProfileExampleBSSCS --port 47821
```

Expected output:

```
BACnet B-SS (Smart Sensor) Example - C# v1.2.1
CAS BACnet Stack version: 6.0.23.0
Common helper (common/) version: 1.2.0
FYI: Listening for BACnet/IP on UDP port 47808 (Network Port 1).
FYI: Device 389001 ("Chipkin Example B-SS") ready. Vendor ID 389. Press 'h' for help.
```

The device listens on UDP **47808** (BACnet/IP) by default. Allow that port
through your firewall. To use a different port, pass `--port`.

### Command-line options

| Option | Default | Meaning |
|--------|---------|---------|
| `--port <n>` | `47808` | UDP port to listen on (BACnet/IP). |
| `--deviceID <n>` | `389001` | The device's BACnet instance number (BACnet requires this to be configurable). |
| `--deviceName <text>` | `Chipkin Example B-SS` | The Device object's `Object_Name`, 1..255 bytes, no control characters. It must be unique across the BACnet internetwork, so give every unit its own (BACnet requires it to be configurable, like the instance). An invalid value prints a warning and keeps the default. |
| `--dcc-password <string>` | `""` (none) | The password DeviceCommunicationControl requires. Empty accepts any request. It crosses the wire in plaintext: a guard against accidents, not security. |
| `--help`, `-h` | - | Show usage and exit. |
| `--version` | - | Print the example and stack versions, then exit. |

The C++ edition's `--xml` option (XML output) is not in this port.

### Interactive commands

While the example runs **in a real console** (not redirected - see
[TUTORIAL.md](TUTORIAL.md#interactive-keys-are-a-simplification) for what that
means), these keys are available:

| Key | Action |
|-----|--------|
| `h` | Show the version information and this command list. |
| `q` | Quit. |
| up arrow | Nudge the simulated Analog Input 1 (`Bronze`) reading up by 1.1. |
| down arrow | Nudge the simulated Analog Input 1 (`Bronze`) reading down by 1.1. |

The up/down keys move the simulated temperature; the simulation carries on
ramping from the new value, and a client re-reading it sees the change. Ctrl+C
also shuts the device down cleanly. With stdin redirected (a pipe, as the Wire
Tests run it) the arrows do not exist, but a `q` written to stdin still quits.

## Verify

Use a BACnet client such as the
[**CAS BACnet Explorer**](https://store.chipkin.com/products/tools/cas-bacnet-explorer):

1. **Discover** - send a **Who-Is**. The device replies with **I-Am** from
   instance **389001** (vendor **389**). It also broadcasts an I-Am at
   start-up.
2. **Browse the object model** - the device shows five objects: the Device
   (`Chipkin Example B-SS`), the three sensors, and the Network Port (`Vermilion`). Reading
   the Device's `Object_List` returns all five.
3. **Read the Device** - ReadProperty `389001` -> `Object_Name` returns
   `"Chipkin Example B-SS"`; `Protocol_Revision` returns `30`; `Description` returns the
   profile description string.
4. **Read a sensor** - ReadProperty Analog Input `1` -> `Present_Value` returns
   the current simulated temperature (`21.5` at start-up, then 0.5 higher each
   second); read it again and it has moved. `Units` returns `degrees-Celsius`;
   `Reliability` returns `no-fault-detected`; `Status_Flags` returns all FALSE;
   `Out_Of_Service` returns `false`; `Object_Name` returns `"Bronze"`. Repeat for Binary Input `1`
   (`"Emerald"`, has `Polarity`) and Multi-State Input `1` (`"Hot Pink"`, has
   `Number_Of_States` = 3). Every required property of every object is
   readable.
5. **Confirm the profile boundary** - a **WriteProperty** to any object is
   rejected. That is correct: a B-SS Smart Sensor is read-only.
6. **DeviceCommunicationControl** (the extra) `disable-initiation` -> accepted;
   the device still answers reads. (The plain `disable` is answered
   `service-request-denied` at Protocol_Revision >= 20 - a deprecation the
   stack applies, not a quirk of this example.)

For a property-by-property review against the conformance statement, see
[TUTORIAL.md](TUTORIAL.md).

## Wire Tests

The **Wire Tests** are the checks above, automated: Python scripts that start the
example and act as a BACnet client, talking to it over BACnet/IP (UDP) from
outside, as a real controller would. Python 3 standard library only. The
scripts are the C++ edition's `tests/`, with one addition in
`tests/bss_setup.py`: `--exe` may be a whole command line (split with `shlex`),
so the example can also be started as `dotnet <dll>`. `configuration_test.py`
starts the example through that, and its `--help` check names the options this
port reads (it has no `--xml`).

| Script | What it proves |
|---|---|
| `discovery_test.py` | Who-Is, the Device's `Object_List`, then for every object its `Property_List` and a ReadProperty of every property it lists - every read comes back as a value. |
| `configuration_test.py` | The Device's identity is configurable at start-up: with `--deviceID 389901 --deviceName "Chipkin Example B-SS Unit 2"`, Who-Is, ReadProperty `Object_Name` and Who-Has by name all see the configured instance and name (and 389001 is gone); without them, the defaults; an empty or 256-byte name keeps the default with a warning, a 255-byte one is kept whole. `--help` lists exactly the options the example reads. |
| `sensing_test.py` | **What a B-SS is for.** Reads the three sensors again and again for 12 s; the readings follow the simulation (0.5 C steps, a toggle every 3 s, states in order). Fails against a sensor that serves constants. |
| `failure_modes_test.py` | **When it fails.** Breaks the simulated sensor wire: `Reliability` `open-loop`, `Status_Flags` FAULT, a frozen reading; repairs it: all clear, the reading moves. Then the errors for an unknown object / property / array index, and the Reject for a WriteProperty. |
| `dcc_test.py` | **The extra, DM-DCC-B.** Started with `--dcc-password`: a wrong or missing password is refused with `password-failure`, the deprecated `disable` with `service-request-denied`; `disable-initiation` and `enable` with the right password are accepted, and the sensor keeps answering reads and Who-Is. Started without it, no password is needed. |

Run them all (after `dotnet build -c Release`, with the native library in the
build output):

```bash
python tests/run_wire_tests.py                     # default --exe bin/Release/net8.0/BACnetProfileExampleBSSCS(.exe)
python tests/run_wire_tests.py --port 47821 --exe "dotnet bin/Release/net8.0/BACnetProfileExampleBSSCS.dll"
```

It ends with `ALL WIRE TESTS PASSED` (exit 0); about 35 seconds.
[tests/README.md](tests/README.md) says what each check proves. **Verified on
Windows only** (54/54 checks at 1.2.0, no `[RETRY]` lines); the
port has not been run on Linux locally. CI (`.github/workflows/release.yml`) runs
them on Linux after the smoke test.

## The BACnet profile example series

<!-- PROFILE-TABLE:BEGIN (the same table is in every example repository: change them all together) -->
There is one example repository per standardized device profile in ASHRAE 135-2024 Annex L. An example marked ⛔ is blocked: the stack cannot yet perform that profile's function through its public API, and the example's README says what it does today. Pick the profile your device claims, then the language you build in. "Ask" means the example hasn't been built yet for that language - [contact Chipkin](https://store.chipkin.com/contact-us) if you need one.

### Controllers (Annex L.4)

| Profile | C++ | Node.js | C# | Rust | Python | Go |
|---|---|---|---|---|---|---|
| [**B-SS**](https://bacnetstack.com/documentation/profiles/b-ss/) Smart Sensor | [B-SS-CPP](https://github.com/chipkin/BACnetProfileExample-B-SS-CPP) | [B-SS-Node](https://github.com/chipkin/BACnetProfileExample-B-SS-Node) | [B-SS-CS](https://github.com/chipkin/BACnetProfileExample-B-SS-CS) | [B-SS-Rust](https://github.com/chipkin/BACnetProfileExample-B-SS-Rust) | [B-SS-Python](https://github.com/chipkin/BACnetProfileExample-B-SS-Python) | [B-SS-Go](https://github.com/chipkin/BACnetProfileExample-B-SS-Go) |
| [**B-SA**](https://bacnetstack.com/documentation/profiles/b-sa/) Smart Actuator | [B-SA-CPP](https://github.com/chipkin/BACnetProfileExample-B-SA-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-ASC**](https://bacnetstack.com/documentation/profiles/b-asc/) Application Specific Controller | [B-ASC-CPP](https://github.com/chipkin/BACnetProfileExample-B-ASC-CPP) | [B-ASC-Node](https://github.com/chipkin/BACnetProfileExample-B-ASC-Node) | Ask | Ask | Ask | Ask |
| [**B-AAC**](https://bacnetstack.com/documentation/profiles/b-aac/) Advanced Application Controller | [B-AAC-CPP](https://github.com/chipkin/BACnetProfileExample-B-AAC-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-BC**](https://bacnetstack.com/documentation/profiles/b-bc/) Building Controller | [B-BC-CPP](https://github.com/chipkin/BACnetProfileExample-B-BC-CPP) | Ask | Ask | Ask | Ask | Ask |

### Life safety controllers (Annex L.5)

| Profile | C++ | Node.js | C# | Rust | Python | Go |
|---|---|---|---|---|---|---|
| [**B-LSC**](https://bacnetstack.com/documentation/profiles/b-lsc/) Life Safety Controller | [B-LSC-CPP](https://github.com/chipkin/BACnetProfileExample-B-LSC-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-ALSC**](https://bacnetstack.com/documentation/profiles/b-alsc/) Advanced Life Safety Controller | [B-ALSC-CPP](https://github.com/chipkin/BACnetProfileExample-B-ALSC-CPP) | Ask | Ask | Ask | Ask | Ask |

### Access control controllers (Annex L.6)

| Profile | C++ | Node.js | C# | Rust | Python | Go |
|---|---|---|---|---|---|---|
| [**B-ACC**](https://bacnetstack.com/documentation/profiles/b-acc/) Access Control Controller | [B-ACC-CPP](https://github.com/chipkin/BACnetProfileExample-B-ACC-CPP) ⛔ blocked on stack #2150, #2044 | Ask | Ask | Ask | Ask | Ask |
| [**B-AACC**](https://bacnetstack.com/documentation/profiles/b-aacc/) Advanced Access Control Controller | [B-AACC-CPP](https://github.com/chipkin/BACnetProfileExample-B-AACC-CPP) ⛔ blocked on stack #2150, #2044 | Ask | Ask | Ask | Ask | Ask |

### Lighting controllers (Annex L.11)

| Profile | C++ | Node.js | C# | Rust | Python | Go |
|---|---|---|---|---|---|---|
| [**B-LD**](https://bacnetstack.com/documentation/profiles/b-ld/) Lighting Device | [B-LD-CPP](https://github.com/chipkin/BACnetProfileExample-B-LD-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-LS**](https://bacnetstack.com/documentation/profiles/b-ls/) Lighting Supervisor | [B-LS-CPP](https://github.com/chipkin/BACnetProfileExample-B-LS-CPP) | Ask | Ask | Ask | Ask | Ask |

### Elevator controllers (Annex L.13)

| Profile | C++ | Node.js | C# | Rust | Python | Go |
|---|---|---|---|---|---|---|
| [**B-EM**](https://bacnetstack.com/documentation/profiles/b-em/) Elevator Monitor | [B-EM-CPP](https://github.com/chipkin/BACnetProfileExample-B-EM-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-EC**](https://bacnetstack.com/documentation/profiles/b-ec/) Elevator Controller | [B-EC-CPP](https://github.com/chipkin/BACnetProfileExample-B-EC-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-AEC**](https://bacnetstack.com/documentation/profiles/b-aec/) Advanced Elevator Controller | [B-AEC-CPP](https://github.com/chipkin/BACnetProfileExample-B-AEC-CPP) | Ask | Ask | Ask | Ask | Ask |

### Authentication and authorization (Annex L.14)

| Profile | C++ | Node.js | C# | Rust | Python | Go |
|---|---|---|---|---|---|---|
| [**B-AS**](https://bacnetstack.com/documentation/profiles/b-as/) Authorization Server | [B-AS-CPP](https://github.com/chipkin/BACnetProfileExample-B-AS-CPP) ⛔ blocked on stack #2043 | Ask | Ask | Ask | Ask | Ask |

### Miscellaneous (Annex L.7, combinable with any one family)

| Profile | C++ | Node.js | C# | Rust | Python | Go |
|---|---|---|---|---|---|---|
| [**B-BBMD**](https://bacnetstack.com/documentation/profiles/b-bbmd/) Broadcast Management Device | [B-BBMD-CPP](https://github.com/chipkin/BACnetProfileExample-B-BBMD-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-ACDC**](https://bacnetstack.com/documentation/profiles/b-acdc/) Access Control Door Controller | [B-ACDC-CPP](https://github.com/chipkin/BACnetProfileExample-B-ACDC-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-ACCR**](https://bacnetstack.com/documentation/profiles/b-accr/) Access Control Credential Reader | [B-ACCR-CPP](https://github.com/chipkin/BACnetProfileExample-B-ACCR-CPP) ⛔ blocked on stack #3934 | Ask | Ask | Ask | Ask | Ask |
| [**B-RTR**](https://bacnetstack.com/documentation/profiles/b-rtr/) Router | [B-RTR-CPP](https://github.com/chipkin/BACnetProfileExample-B-RTR-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-GW**](https://bacnetstack.com/documentation/profiles/b-gw/) Gateway | [B-GW-CPP](https://github.com/chipkin/BACnetProfileExample-B-GW-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-DAP**](https://bacnetstack.com/documentation/profiles/b-dap/) Device Address Proxy | [B-DAP-CPP](https://github.com/chipkin/BACnetProfileExample-B-DAP-CPP) ⛔ blocked on stack #2032 | Ask | Ask | Ask | Ask | Ask |
| [**B-SCHUB**](https://bacnetstack.com/documentation/profiles/b-schub/) BACnet/SC Hub | [B-SCHUB-CPP](https://github.com/chipkin/BACnetProfileExample-B-SCHUB-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-GENERAL**](https://bacnetstack.com/documentation/profiles/b-general/) General device (Annex L.8) | *(satisfied by every example above)* | — | — | — | — | — |

### Operator interfaces and workstations (Annex L.1–L.3, L.9–L.10, L.12)

Client-side profiles.

| Profile | C++ | Node.js | C# | Rust | Python | Go |
|---|---|---|---|---|---|---|
| [**B-OD**](https://bacnetstack.com/documentation/profiles/b-od/) Operator Display | [B-OD-CPP](https://github.com/chipkin/BACnetProfileExample-B-OD-CPP) | Ask | Ask | Ask | Ask | Ask |
| [**B-OWS**](https://bacnetstack.com/documentation/profiles/b-ows/) Operator Workstation | planned | — | — | — | — | — |
| [**B-AWS**](https://bacnetstack.com/documentation/profiles/b-aws/) Advanced Operator Workstation | planned | — | — | — | — | — |
| [**B-XAWS**](https://bacnetstack.com/documentation/profiles/b-xaws/) Extended Advanced Operator Workstation | planned | — | — | — | — | — |
| [**B-LSAP**](https://bacnetstack.com/documentation/profiles/b-lsap/) Life Safety Annunciator Panel | planned | — | — | — | — | — |
| [**B-LSWS**](https://bacnetstack.com/documentation/profiles/b-lsws/) Life Safety Workstation | planned | — | — | — | — | — |
| [**B-ALSWS**](https://bacnetstack.com/documentation/profiles/b-alsws/) Advanced Life Safety Workstation | planned | — | — | — | — | — |
| [**B-ACSD**](https://bacnetstack.com/documentation/profiles/b-acsd/) Access Control Security Display | planned | — | — | — | — | — |
| [**B-ACWS**](https://bacnetstack.com/documentation/profiles/b-acws/) Access Control Workstation | planned | — | — | — | — | — |
| [**B-AACWS**](https://bacnetstack.com/documentation/profiles/b-aacws/) Advanced Access Control Workstation | planned | — | — | — | — | — |
| [**B-LOD**](https://bacnetstack.com/documentation/profiles/b-lod/) Lighting Operator Display | planned | — | — | — | — | — |
| [**B-ALWS**](https://bacnetstack.com/documentation/profiles/b-alws/) Advanced Lighting Workstation | planned | — | — | — | — | — |
| [**B-LCS**](https://bacnetstack.com/documentation/profiles/b-lcs/) Lighting Control Station | planned | — | — | — | — | — |
| [**B-ALCS**](https://bacnetstack.com/documentation/profiles/b-alcs/) Advanced Lighting Control Station | planned | — | — | — | — | — |
| [**B-ED**](https://bacnetstack.com/documentation/profiles/b-ed/) Elevator Display | planned | — | — | — | — | — |
| [**B-EWS**](https://bacnetstack.com/documentation/profiles/b-ews/) Elevator Workstation | planned | — | — | — | — | — |
| [**B-AEWS**](https://bacnetstack.com/documentation/profiles/b-aews/) Advanced Elevator Workstation | planned | — | — | — | — | — |

⛔ = Blocked Example (blocked on the named stack gap). "Ask" = not yet built for that language; contact Chipkin if you need it. Profile definitions: ANSI/ASHRAE 135-2024 Annex L, and each profile's page on <https://bacnetstack.com/profiles/>. BIBB definitions: Annex K. Get the stack: <https://store.chipkin.com/services/stacks/bacnet-stack>.
<!-- PROFILE-TABLE:END -->

## References

- **ANSI/ASHRAE Standard 135** (BACnet) - the protocol standard. Object model
  (Clause 12), services (Clause 15), BACnet/IP (Annex J), device profiles
  (Annex L). Purchase / preview via the [ASHRAE store](https://www.ashrae.org/technical-resources/standards-and-guidelines).
- **What is BACnet?** - the BACnet primer:
  <https://bacnetstack.com/documentation/getting-started/bacnet-primer/>.
- **CAS BACnet Stack documentation** - <https://bacnetstack.com/documentation/>.
- **CAS BACnet Stack** - product page:
  <https://store.chipkin.com/services/stacks/bacnet-stack>.
- **CAS BACnet Explorer** - client for testing this device:
  <https://store.chipkin.com/products/tools/cas-bacnet-explorer>.
- **Shared helper used by this example** - [`common/README.md`](common/README.md).

See also [TUTORIAL.md](TUTORIAL.md), [docs/PICS.md](docs/PICS.md),
[CHANGELOG.md](CHANGELOG.md) and [TODO.md](TODO.md) (known gaps).
