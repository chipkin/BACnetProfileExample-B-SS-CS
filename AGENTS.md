# AGENTS.md

Guidance for AI coding agents working in this repository. See
<https://agents.md/> for the format. Human contributors should read
[README.md](README.md) first, then [TUTORIAL.md](TUTORIAL.md).

## What this project is

A **tutorial** C#/.NET example that implements the BACnet **B-SS** (Smart
Sensor) profile using the CAS BACnet Stack's C# P/Invoke adapter: a complete
minimal, **read-only** BACnet/IP device (DS-RP-B, DM-DDB-B, DM-DOB-B, plus
DM-DCC-B as a marked extra) whose
readings follow a sensor **simulation**, which can fail one way (a broken
sensor wire -> Reliability `open-loop`, Status_Flags FAULT). It is a
**faithful port** of `BACnetProfileExample-B-SS-CPP` (branch
`profile-functional`): a change to the device's behaviour belongs in the C++
reference first, then here, and the Wire Tests in `tests/` (copied from the
reference) must not be able to tell the two apart. Part of
the BACnet profile example series, and the **first C# example** in it - the
C++ sibling is `BACnetProfileExample-B-SS-CPP` and the Node sibling is
`BACnetProfileExample-B-SS-Node`; this example keeps the same objects, names,
and section layout as both, but the binding mechanism is new: native
P/Invoke, not an embedded C++ link or an N-API addon. The top priority is
that the code reads like a tutorial a customer can learn from and
copy-paste. Favour clarity over cleverness.

## Layout

This repository is self-contained:

- `Program.cs` - the whole application, five numbered sections (§1
  configuration, §2 the sensor simulation, §3 get callbacks, §4
  DeviceCommunicationControl, §5 main), the same layout as the C++
  reference's `main.cpp`. A B-SS registers no `Set*` callback; the
  `DeviceCommunicationControl` handler (§4) is the one extra.
- `tests/` - the Wire Tests, copied from the C++ reference. The one local
  change is in `tests/bss_setup.py` (`default_command()`, `launch_command()`,
  `start()`): the default `--exe` is this build's output, and `--exe` may be a
  command line. Keep the scripts otherwise identical to the reference.
- `wiretest/` - the series' Wiretest Harness (0.7.0), vendored verbatim. Never
  edit it here; report a needed change instead.
- `common/` - the shared C# helper (SimpleUDP, CASExampleHelper, constants),
  vendored in. Never edit here alone: once a second C# example exists, a
  change must be swept to it too and `COMMON_VERSION` bumped with a
  `common/CHANGELOG.md` entry.
- `README.md` - what this example is. Keep it short and about THIS example
  only.
- `TUTORIAL.md` - how to extend and review the example. Long-form material
  that would bloat the README belongs here.
- `docs/PICS.md` - the Protocol Implementation Conformance Statement. Its
  objects-and-properties section is GENERATED from `docs/objects.json`; do
  not hand-edit between the `OBJECTS-PROPERTIES` markers.
- `docs/objects.json` - the input to that generator. Update it in the same
  change as any `Program.cs` change that adds an object or a `Get*` branch.
- `submodules/cas-bacnet-stack` - the **CAS BACnet Stack** as a git submodule
  (private; tracks `6.x`). Its `adapters/csharp/` is compiled directly into
  this project via `<Compile Include>` in the `.csproj` (no NuGet package);
  its `source/`/MSVC build produce the separately-built native shared library
  this example loads via P/Invoke at run time - see README.md
  "Build the native CAS BACnet Stack library". After cloning, run
  `git submodule update --init --recursive`.

The `PROFILE-TABLE` block in README.md is also generated, from the
example-series repository's `docs/profile-table.md`. Edit it there, not here.

## Build

```bash
git submodule update --init --recursive   # once, if not cloned with --recursive
dotnet build -c Release                   # compiles this example + the stack's adapter (in place)
```

`dotnet build` does **not** build the native CAS BACnet Stack library the
adapter P/Invokes into - that is a separate native C++ build with the stack's
CMake, its only build (from `submodules/cas-bacnet-stack/`: `cmake --preset
windows-x64-dll`, `cmake --build --preset windows-x64-dll-release`, `cmake
--install build-windows-x64-dll --config Release` on Windows; the
`linux-x64-release-shared` preset on Linux) - a customer-interface build,
never the test-tool library. The stack no longer has `projects/msvs/` or
`projects/linux/` (removed before `6.x` @ `29b83de6`). See README.md for the
exact commands. `cmake --install` puts the library in the submodule's `dist/`;
the `.csproj` copies it from there into the
build output when it exists there. Do not try to fold that into the `.csproj` as a
pre-build target unless you also make it a no-op when the DLL/.so is already
present - re-running the native build on every `dotnet build` would make the
inner loop painfully slow.

**Release only.** The adapter's DllImport filename is
`CASBACnetStack_x64_Debug` under `#if DEBUG`, else `CASBACnetStack_x64_Release`;
the stack's DLL presets build only Release. Build and run
this example in Release. Do not "fix" this by adding a Debug DLL step here -
that belongs in the stack submodule, not this example.

## Run

```bash
dotnet run -c Release -- --port 47821 --deviceID 12345 [--deviceName "Chipkin Example B-SS"] [--dcc-password <string>]   # run
dotnet build -c Release                                   # compile-check (no separate typecheck step in .NET)
```

Interactive keys while running: `h` help, `q` quit, up/down nudge the
simulated Analog Input 1 (arrows only on a real console; `q` and `h` also work
on a redirected stdin - see TUTORIAL.md "Interactive keys are a
simplification"). Test-only hook: `CAS_EXAMPLE_TEST_SENSOR_FAULT_FILE` names a
file; while it exists the simulated sensor wire is broken.

## Conventions

- Device is named "Chipkin Example B-SS"; objects use the series' colour names; vendor id
  389.
- Implement **only** the services and objects the B-SS profile requires -
  but expose **every required property** of each object.
  The one exception is DM-DCC-B (DeviceCommunicationControl, `Program.cs`
  section 4), an extra every example in the series carries; README and PICS
  mark it "not required by B-SS". `--dcc-password` is read in `Program.cs`
  (the C# `common/` has no password helper), and so is its `--help` line,
  printed after the shared help.
- **This device is read-only.** There is no `RegisterCallbackSetProperty*`
  call and no `SERVICES_SUPPORTED_WRITE_PROPERTY` anywhere in `Program.cs`;
  do not add Set-side plumbing here - that belongs in a different profile
  example (B-SA/B-ASC).
- **No `LoadBACnetFunctions()` call** - unlike the C++/Node editions, the C#
  adapter's `BACnetStack_*` methods are plain `[DllImport] static extern`;
  the runtime resolves the native library on first call. `Main()` first checks
  that the library file is next to the executable (`File.Exists`), then makes
  its first stack call (`BACnetStack_GetAPIMajorVersion()`, building
  Firmware_Revision) in a `try`/`catch` for
  `DllNotFoundException`/`BadImageFormatException`, before `PrintVersion()`. Do not
  add a `LoadBACnetFunctions()`-shaped call that does not exist in this
  adapter.
- Every `BACnetStack_*` setup call's return value is checked; failures print
  which call failed and exit non-zero.
- The stack PULLS: callbacks serve values through **raw pointers**
  (`float* value`, `uint* value`, `byte* value`), not managed buffers - this
  project is `unsafe` throughout (`<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`).
  Every `GetProperty*` callback ends with a trailing `uint* errorCode`
  out-param (stack issue #974) - leave it alone on a catch-all `return false`;
  set it only where this device knows the read is wrong (see the
  `State_Text` branch in `GetPropertyCharacterString`).
- Every delegate passed to a `BACnetStack_RegisterCallback*` call is stored in
  a `static readonly` field, never a bare lambda/method-group expression
  passed inline - the CLR can collect an unrooted delegate while native code
  may still call back into its marshalling thunk.
- The 6-byte IPv4 connection string (4 octets + BIG-endian port) is packed in
  `common/CASExampleHelper.cs` only - never re-derive it.
- Links are identified by **Network Port object instance**, not by a
  transport-type enumeration: `RegisterCommonCallbacks()` and `SendIAm()` both
  take a `networkPortInstance` parameter, and the transport callbacks are
  `BACnetStack_RegisterCallbackReceiveMessageForPort()` /
  `BACnetStack_RegisterCallbackSendMessageForPort()`.
- Reuse enumeration constants already defined in the stack's C# adapter
  (`CASBACnetStack.CASBACnetStackAdapter.OBJECT_TYPE_*`,
  `PROPERTY_IDENTIFIER_*`, `SERVICES_SUPPORTED_*`, ...) rather than
  redeclaring them in `common/CASBACnetStackExampleConstants.cs` - that file
  only adds the handful the adapter does not already have (see its header
  comment for the full mapping).
- Present tense only: no comment or doc references a previous version of this
  example or of the stack.
- **Never edit `common/` in this repo alone once a sibling C# example
  exists** - it will be a vendored copy shared across the series, with its
  own version (`COMMON_VERSION`) and changelog (`common/CHANGELOG.md`).

## How to verify a change

Verification is behavioural, over the wire:

1. `dotnet build -c Release` with 0 warnings, 0 errors.
2. **Wire Tests**: `python tests/run_wire_tests.py --port <free port>` ends with
   `ALL WIRE TESTS PASSED` (67 checks). Any `[RETRY]` line is a lost UDP
   datagram that was resent - note it, do not hide it. A behavioural change
   needs a check that fails without it (README "Wire Tests", tests/README.md).
3. Smoke: with the native library built and copied next to the output (see
   README.md), `dotnet run -c Release -- --port 47821` stays up past the
   ready banner (every failed setup call exits 1, so "still running" proves
   registration).
4. Read back what you changed with a BACnet client (Who-Is, ReadProperty of
   every required property; confirm a WriteProperty is rejected).
5. If you changed the objects or their properties, regenerate
   `docs/PICS.md` (`python tools/gen-objects-properties.py
   BACnetProfileExample-B-SS-CS` from the series root) and confirm no row
   comes out flagged with ⚠.

## Releasing

Bump `APP_VERSION` in `Program.cs` and add an entry to
[CHANGELOG.md](CHANGELOG.md), then tag `vX.Y.Z`. The GitHub Actions workflow
builds the native library, builds + smoke-tests the .NET project, runs the
Wire Tests on Linux, publishes the app (`dotnet publish`, self-contained single
file, windows-x64 and linux-x64), checks that the published app without the
stack library prints the missing-library message and exits 1, and publishes a
release: the app zips, README, LICENSE and `metrics-*.json`.

**Never commit or release the CAS BACnet Stack library**
(`CASBACnetStack_x64_Release.dll` / `libCASBACnetStack_x64_Release.so`, any
`CASBACnetStack*` file, or a `.node`) - it is a separately licensed product.
Licensed users build it from the submodule (README). The `.csproj` never copies
it into a publish folder, and the workflow's guard steps fail if one reaches an
artifact or release asset; `git ls-files | grep -iE '\.(dll|so|node|lib|a)$'`
must print nothing. `Program.cs` checks for the library next to the
executable before any stack call and prints the series' shared
missing-library message (exit 1); keep that text identical to the other
language ports (`docs/ports-session-rules-2026-10-16.md` section 2b in the
series repository). Never copy the adapter (`submodules/cas-bacnet-stack/adapters/csharp/`)
into this repository either - the `.csproj` compiles it in place.

## License

See [LICENSE](LICENSE). The CAS BACnet Stack is a separate, commercially
licensed product and is not covered by it.
