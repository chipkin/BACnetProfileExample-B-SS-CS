# AGENTS.md

Guidance for AI coding agents in this repository. People should start with [README.md](README.md) and [TUTORIAL.md](TUTORIAL.md).

## What this is

A **tutorial**: the BACnet **B-SS** (Smart Sensor) profile in C#, on the package `Chipkin.CASBACnetStack`. One of a series, one repository per profile and language. The
top priority is that a customer can read the code from top to bottom and copy from it. On the network it is the same device
as `BACnetProfileExample-B-SS-CPP`: the same objects, names, behaviour and Wire Tests. Keep it so.

## Rules

- `Program.cs` is the whole application, in numbered sections. No single-letter names. Comments say why, in the present tense.
- Use `Device` of the package for everything it can do; `Stack` only for the rest.
- Implement what the profile requires and nothing else.
- **Never commit the CAS BACnet Stack**: no package file, no library, no adapter. `git ls-files | grep -iE '\.(whl|nupkg|dll|so|a|lib|node)$'` prints nothing.
- The text about the missing package is the same in every example of the language: do not reword it in one of them.
- `wiretest/` is byte-identical in the whole series. Never edit it.
- `common/` is a copy in every C# example. A change goes into all of them, with a new `COMMON_VERSION` and an entry in `common/CHANGELOG.md`.
- The `PROFILE-TABLE` in README.md is the same in every example repository.
- Do not quote the BACnet standard. Name the clause and say it in your own words.

## Verify a change

`dotnet build -c Release` without a warning, then `python tests/run_wire_tests.py`: it must end with `ALL WIRE TESTS PASSED`. Both need the licensed package; without
it, check the message, and that the build fails. When objects or properties change, update docs/PICS.md from what a client reads.

## Release

Set `APP_VERSION` and `<Version>` in the project file, add an entry to CHANGELOG.md, and tag `vX.Y.Z`: the workflow publishes the source as a zip, without the stack.
