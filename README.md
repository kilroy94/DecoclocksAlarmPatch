# Decoclocks Alarm Patch

An add-on for [DecoclocksRevival](https://mods.vintagestory.at/decoclocksrevival) that adds audible alarms.

## Using alarms

Right-click a placed clock. You'll notice additional fields below where you can place clock parts. Set the desired time, radius, and number of chimes. Click "save alarm" and check the box to enable it. Clocks will chime once per day.


## Configuration

The server configuration file is `DecoclocksAlarmPatchConfig.json`. `AlarmSoundRadius` supplies the default positional alarm radius for clocks that do not yet have a stored radius. The default is `24`; values are clamped to `1` through `256` when the patch loads. Each clock's radius can then be changed in its right-click alarm controls and is stored with that clock.

## Building

Set `VINTAGE_STORY` to the installed Vintage Story directory, then run:

```powershell
dotnet build .\DecoClockRevival.csproj
```

The development mod output is written to `bin/Debug/Mods/decoclockalarmspatch`. To build and create an installable ZIP in `Releases`, run:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Configuration Release
```
