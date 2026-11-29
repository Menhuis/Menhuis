# DDI — Deep Drill Indicator

See your discovered underground resources at a glance, without hovering over every deposit. Updated for **RimWorld 1.7 (unstable beta)**, with performance and depleted-deposit fixes also included for **1.4, 1.5 and 1.6**.

[Subscribe on Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=2566736688) · [Download the latest release](https://github.com/Georodin/DDI-DeepDrill-Indicator/releases/latest) · [Report a bug](https://github.com/Georodin/DDI-DeepDrill-Indicator/issues)

## How it works

With a powered ground-penetrating scanner on the map, select a scanner or deep drill, or place a deep drill blueprint, to show the overlay.

- Zoom out to see deposit icons, resource names, total amounts and tile counts.
- Zoom in to see resource icons and amounts on individual cells.
- Change the view distance and overview icon size in Mod Settings, or hide steel from the overview.
- Use the overlay across multiple colony maps, with support for modded drills and scanners that use the standard deep-resource system.

## Compatibility

Requires [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077), loaded before DDI. Current fixes are included for RimWorld 1.4–1.7; the historical 1.3 binary is retained.

RimWorld 1.7 support targets the unstable beta. The 1.7 build is compile-checked against the beta references and has not yet been tested in-game. Release builds for 1.4–1.7 and 23 automated regression checks pass; a RimWorld 1.6 runtime smoke test also covers the overlay and main-menu settings. Actual TPS gains have not been benchmarked in a player colony.

Thanks to the [RimWorld Discord](https://discord.gg/rimworld) #mod-development community and Falconne's [LabelsOnFloor](https://github.com/Falconne/LabelsOnFloor) for the original label rendering work.

## Changelogs
### Update Nov 2026 — 1.7
- RimWorld 1.7 beta support with a separate .NET 10 assembly
- fixed depleted-deposit crashes with Tunnelers and other modded drills
- reduced load-time and overlay work with indexed, lazy resource caches
- fixed main-menu settings and refreshed settings across multiple maps
- fixes backported to 1.4, 1.5, and 1.6

See [CHANGELOG.md](CHANGELOG.md) for details. RimWorld 1.7 support currently targets the unstable beta; 1.3 retains its historical binary.

### Update Apr 2024
- feature: hide Steel in overview
- added multiple colony/map support
- fixed fields displaying when exhausted
- performance improvement when many fields on map

### Update Mar 2024
- major indicator changes
- added large overview indicator
- new display system using vanilla SectionLayers
- performance improvement
- using deviant of https://github.com/Falconne/LabelsOnFloor

### Update Sep 2023
- fixed display of resource amount
- fixed display while in build mode with DeepDrill
- fixed display when DeepDrill blueprint is selected
- fixed display when minified DeepDrill is selected

### Update Oct 2022
- added mod setting for icon size
- added language translate templates (please add your translation at github)
- added AutoDrill to supported drills

## Building

On Windows, install Visual Studio MSBuild with the .NET Framework 4.7.2 targeting pack and the .NET 10 SDK. Run `./Build.ps1` to build 1.4–1.7 and run the resource regression checks, or `./Build.ps1 -Package` to also create the clean release ZIP under `dist/`. A specific SDK executable can be selected with `-DotnetPath`.

The 1.4–1.6 project uses the existing versioned references under `Source/DeepDrill-Indicator/ref`. The 1.7 project restores pinned RimWorld reference assemblies and Harmony from NuGet. Release packages include only mod files; development tools, reference assemblies, source caches, and tests are excluded.
