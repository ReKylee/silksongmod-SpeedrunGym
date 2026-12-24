# Packaging

Set the version in `Directory.Build.props` and update `CHANGELOG.md`. Run the [build and tests](../README.md#build), then check the zip in `thunderstore/dist` for the DLL, license and artwork credits.

For a GitHub release, push a new stable version to `main` with a commit subject starting with `chore(release):`. The workflow tags the commit and attaches the ZIP and links the build attestation in the release notes.

Thunderstore and NuGet publishing are separate options in the manual **Build** workflow. Leave both off for a GitHub release.
