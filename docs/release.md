# Packaging

Set the version in `Directory.Build.props` and update `CHANGELOG.md`. Follow the [build instructions](../README.md#building-from-source)
to package the mod. Check the ZIP in `thunderstore/dist` for `plugins/SpeedrunGymPlus.dll`, its dependencies
in `plugins/lib/`, the licenses and artwork credits. Keep the package name out of the ZIP's folder structure.
Cogfly and Thunderstore Mod Manager create `BepInEx/plugins/ReKylee-SpeedrunGymPlus/` when extracting `plugins/`.
Test the packaged DLLs in a separate game profile before publishing.

For a GitHub release, push a new stable version to `main` with a commit subject starting with `chore(release):`. The
workflow tags the commit and attaches the ZIP and links the build attestation in the release notes.

Thunderstore and NuGet publishing are separate options in the manual **Build** workflow. Leave both off for a GitHub
release.
