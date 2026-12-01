# Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by
[SignPath Foundation](https://signpath.org). (Request in progress: releases are unsigned until it is approved.)

## What gets signed

Only `DBDMap.exe`, built from this repository's source code by GitHub Actions
([.github/workflows/release.yml](../.github/workflows/release.yml)) when a version tag (`v*`) is pushed.
Builds made on a personal computer are never signed. The exe is a self-contained .NET build with no obfuscation
and no packer.

The release zip also contains callout images made by third parties (see the README credits). They are not
executable and are not signed.

## Team roles

| Role | Members |
|---|---|
| Committers and reviewers | [Genesiith](https://github.com/Genesiith) |
| Approvers (approve each signing request) | [Genesiith](https://github.com/Genesiith) |

Every signing request is approved manually after checking that it comes from a tagged commit on `main`.

## Privacy

DBDMap does not transfer any information to other networked systems. It has no telemetry and no update check.
Screen captures used for map detection stay in memory; they are only written to disk (in
`%AppData%\DBDMap\logs\debug`) when the user turns on Debug mode.
