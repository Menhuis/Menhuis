# Changelog

## 1.7 — November 18, 2026

- Added a separate .NET 10 build for the RimWorld 1.7 unstable beta, compiled against build 1.7.5013 and Harmony 3.0.0-rc.7.
- Fixed exhausted deposits leaving stale labels or throwing an empty-deposit exception when Tunnelers or other modded drills mine through `DeepResourceGrid.SetAt` directly.
- Fixed deposit totals, splits, joins, and labels moving between map sections as resources change.
- Replaced recursive searches over every resource cell with an iterative flood fill using indexed neighboring cells.
- Deferred resource scanning and deposit grouping until the corresponding overlay is needed. Routine count changes update cached totals without regrouping deposits; the overlay no longer runs its own tick callback.
- Reduced label mesh allocations, bounded the historical label cache, and reused section meshes after deposits disappear.
- Fixed opening and closing settings without an active map, including from the main menu, and refresh overview settings on every loaded map.
- Recognize modded drill/scanner components in blueprints, frames, and minified buildings; match AutoDrill names without case sensitivity.
- Included the font in the correct `Textures` folder in release packages.

The fixes are included in the 1.4, 1.5, 1.6, and 1.7 binaries. The historical 1.3 binary is retained.

Validation: all four updated versions compile in Release configuration. Automated regression checks exercise direct `SetAt` depletion, field splitting and merging, cached counts, section invalidation, map isolation, and a synthetic 90,000-cell deposit. Synthetic timings are algorithm checks, not an in-game TPS benchmark.

A RimWorld 1.6 runtime smoke test covers Harmony registration, packaged font loading, near/far mesh generation, direct resource updates and full depletion, and main-menu settings drawing/saving. The 1.7 build is compile-checked against the beta references and has not been runtime-tested in 1.7.
