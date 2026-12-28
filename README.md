# PsyOps for Sea Power

Psychological warfare for the helicopters of Sea Power: loudspeakers that play *Ride of the Valkyries*, or any song you choose, and unsettle exposed enemy crews. And two surfers.

- **Steam Workshop:** not published yet
- **Version:** 1.0.0
- **Requires:** Keel (or Anchor Chain), and a helicopter with loudspeakers, such as the UH-1H of *Charlie Don't Surf*
- **Manual:** [docs/MANUAL.md](docs/MANUAL.md)

This repository holds the source code of `PsyOps.dll`. To play, use the Workshop: you do not need anything from here.

## Building

You need the .NET SDK 8 (see `global.json`), Sea Power with BepInEx 5, and Anchor Chain from the Workshop.

```
dotnet build src/PsyOps/PsyOps.csproj -c Release
```

If the game is not in the default Steam folder:

```
dotnet build src/PsyOps/PsyOps.csproj -c Release /p:GameDir="D:\SteamLibrary\steamapps\common\Sea Power"
```

The result is in `src/PsyOps/bin/Release/netstandard2.1/`. The build is deterministic: the same source, the same game and Anchor Chain versions and the same SDK give the same file. No game, BepInEx or Anchor Chain files are included here; they are read from your own installation.

## What the code does outside the game

- It opens the web addresses that the player types in the *Choose song...* window, and no others. Nothing is sent.
- `MediaReader.cs` calls Windows' own audio decoder (Media Foundation: `mfplat.dll`, `mfreadwrite.dll`, `ole32.dll`).
- It lists the folders that the player opens in that window, to show the songs in them.
- It writes its settings and its log in `BepInEx`.

## Bench

`tests/LogicBench` runs the mod's own `Logic.cs` outside the game: web addresses, nerves of the crews, nearest shore, the surfers' ride.

```
dotnet run --project tests/LogicBench -c Release
```

## Files made by the tools

`tools/surfers.py` makes the figures of the surfers, `tools/theme.py` the synthesized theme.

## Published builds

The DLL on the Workshop is the one this source gives. Its SHA-256:

| Version | File | SHA-256 |
|---|---|---|
| 1.0.0 | `PsyOps.dll` | `7834673b0b4d2d7a4a4611219a3ae97ca034c550f51709a6c348f89fe2e7bc36` |

## License

[MIT](LICENSE). Sea Power is by Triassic Games and published by MicroProse; this is an unofficial mod.
