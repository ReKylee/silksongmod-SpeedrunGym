# Packaging

Set the version in `Directory.Build.props` and update `CHANGELOG.md`. Follow the
[build instructions](../README.md#building-from-source) to create the ZIP in `thunderstore/dist/`.

The ZIP root is the installed mod folder. Keep `manifest.json`, `SpeedrunGymPlus.dll`, `lib/`, the icon,
README, changelog, licenses and artwork credits together. Do not wrap them in `plugins/` or a package folder.
Cogfly preserves `lib/`. Managers that flatten subfolders install those libraries beside the plugin DLL.

Import the ZIP in a separate profile before publishing. Check the name and version in Cogfly and test the mod
in game. Setting `SilksongPluginsFolder` to an existing plugins directory also extracts the finished ZIP into
its `ReKylee-SpeedrunGymPlus/` subfolder.

For a GitHub release, push a new stable version to `main` with a commit subject starting with `chore(release):`. The
workflow tags the commit and attaches the ZIP and links the build attestation in the release notes.

Thunderstore and NuGet publishing are separate options in the manual **Build** workflow. Leave both off for a GitHub
release.
