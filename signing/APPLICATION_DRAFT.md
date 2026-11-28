# SignPath application reference

**Submitted by the maintainer on 28 November 2026 through https://signpath.org/apply; awaiting a response.** This is the preparation reference, not an exact copy of the submitted form. Contact details are intentionally excluded.

Project: Playground

Repository: https://github.com/chestandcompass/Playground

Downloads: https://github.com/chestandcompass/Playground/releases

License: GPL-3.0

Maintainer / proposed approver: https://github.com/chestandcompass

Code signing policy: https://github.com/chestandcompass/Playground/blob/main/CODE_SIGNING.md

Privacy policy: https://github.com/chestandcompass/Playground/blob/main/PRIVACY.md

Build workflow: https://github.com/chestandcompass/Playground/actions/workflows/signing-candidate.yml

## Suggested project description and scope question

Playground is an unofficial, experimental co-op mod for Slime Rancher 2 on Windows. It began as a project to play a game enjoyed in our home together. It supports LAN play and an experimental two-player online relay, integrates with the game's menus and keeps multiplayer saves separate from singleplayer progress. It is publicly released and actively maintained by Chest & Compass, an independent creator.

We would like to apply for free signing of PlaygroundSetup.exe. The installer is compiled from public repository source on GitHub-hosted Windows runners. We can provide an unsigned workflow artifact and its build provenance for review. Every signing request would receive explicit maintainer approval.

Before requesting production signing, please confirm whether the following packaging is acceptable. The installer embeds a hash-pinned Playground.dll from our public release, MelonLoader and the Microsoft .NET runtime. Playground.dll is built locally from our GPL source using IL2CPP references generated from a legitimate local game installation; those game references are neither committed nor included in downloads. The candidate workflow does not rebuild that DLL. We are not claiming complete hosted-build provenance for it, and propose signing only the source-built installer EXE.

The mod's synchronization code was adapted from Ranching Together / SR2MP by Shark (py8) and contributors, with public attribution and GPL licensing. Our installer is maintained in this repository. Please also advise whether this origin affects the proposed installer-only signing scope.

No game files or save files are included in the installer. Uninstallation is provided. Networking and third-party services are described in the privacy policy. We understand acceptance is subject to your review and that signatures would use the Foundation's certificate. We will complete MFA, manual approval and integration requirements before enabling signing.
