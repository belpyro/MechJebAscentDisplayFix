# MechJeb Ascent Display Fix

A KSP 1.12.5 plugin that wraps MechJeb PSG ascent phase labels and displays the
remaining delta-v in the orbit status line.

## Dependencies

- Kerbal Space Program 1.12.5.
- HarmonyKSP (CKAN identifier `Harmony2`), tested with 2.2.1.0.
- MechJeb, tested with development build `2.16.0.0-2128`.

The patch discovers MechJeb UI members through reflection. If the expected API
is unavailable, it removes its patches and writes a warning to `KSP.log`.

## Build

Install Python 3 and Mono with `mcs` and .NET Framework 4.8 reference assemblies.
Run from this repository's root:

```sh
python3 build.py --ksp-root /path/to/KSP
```

The build creates `dist/MechJebAscentDisplayFix-1.0.0.zip`. Extract its `GameData`
folder into KSP and restart the game. Dependency plugins are installed separately.

## License

MIT. Copyright (c) 2026 belpyro.

## Release packages and CKAN metadata

`release.json` defines version 1.0.0, KSP 1.12.5 compatibility, required
dependencies and the exact list of packaged files. A successful build also runs
`scripts/package.py`. Its outputs are:

- `dist/MechJebAscentDisplayFix-1.0.0.zip`
- `dist/MechJebAscentDisplayFix-1.0.0.zip.sha256`
- `dist/MechJebAscentDisplayFix-1.0.0.ckan`
- `dist/MechJebAscentDisplayFix.version`

The ZIP installs only `GameData/MechJebAscentDisplayFix`. It includes this mod's DLL,
version file, README and MIT license; dependency DLLs and user settings are excluded.
`NetKAN/MechJebAscentDisplayFix.netkan` is ready for GitHub release indexing but does not
register the mod in the public CKAN catalog by itself. Metadata URLs use the tag
`v1.0.0` and become downloadable when that release is published.

After changing `release.json`, synchronize source metadata before building:

```sh
python3 scripts/package.py --sync-metadata
```

The supported dependency is **MechJeb2-dev 2.16.0.0-2128**. In CKAN settings,
add the optional `MechJeb2-dev` repository:
`https://ksp.sarbian.com/ckan/MechJeb2-ci.tar.gz`. The current stable MechJeb
release is not supported. This pin avoids installing an unverified UI/API version.
See the [upstream installation instructions](https://github.com/MuMech/MechJeb2#via-ckan).

## CI/CD

`.github/workflows/ci.yml` builds on pushes, pull requests and manual workflow
runs. It uses GitHub-hosted Ubuntu 24.04, Python 3.12 and Mono/.NET Framework
4.8 references. Official Actions are pinned to verified commit SHAs. Public KSP
API archives, mod dependencies and CKAN schemas are pinned by SHA-256 in `ci.json`.
No private game DLLs or personal access token are required.

To run the same pipeline locally, install Mono (`mcs`, `mono`, `monodis`) and run:

```sh
python3 -m pip install -r requirements-ci.txt
python3 scripts/ci.py check
```

The pipeline recreates `dist/`, runs the cloud-safe checks, validates metadata
and archive contents, and writes `dist/ci-report.json`. That report explicitly
lists integration checks that need real KSP/Unity. The CI artifact contains the
release ZIP, SHA-256 file, `.ckan`, `.version`, and the report.

To release, update `release.json` and assembly versions, synchronize metadata
with `python3 scripts/package.py --sync-metadata`, commit the change and push
a matching `vX.Y.Z` tag. The tag must exactly match `release.json`. Only a
tag push to this mod's `belpyro` repository can publish; PRs, forks and manual
checks cannot. A successful build is uploaded to a draft release, every remote
asset digest is verified, and only then is the release made public. Retries may
repair drafts but never overwrite an existing public release.

The first-release compatibility fix targets MechJeb's `BuildGuidanceDetails`
phase callbacks and `Core.PSGAutopilot.Solution`. Delta-v display no longer
depends on an English `Orbit:` prefix. CI checks the pinned upstream API and
exercises formatting/unknown-state behavior with plain managed fixtures.
Actual Harmony patching and visible Unity rendering still require an in-game check.
