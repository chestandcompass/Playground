# Code signing policy

Ranch Pals (formerly Playground) is maintained by [Chest & Compass](https://github.com/chestandcompass).

**Current status:** public releases are unsigned. Our application to SignPath Foundation under the name Playground was submitted on 28 November 2026 and is awaiting a response. No certificate has been granted and no SignPath signing is enabled.

The proposed initial scope is **PlaygroundSetup.exe**, compiled from this repository on GitHub-hosted Windows runners. The review workflow is [Installer signing candidate](.github/workflows/signing-candidate.yml). Its outputs are unsigned review candidates, not replacements for public releases.

The installer bundles a hash-pinned, already published Playground mod DLL, MelonLoader and the Microsoft .NET runtime. The mod DLL is currently built locally using references from a legitimate game installation. Those game references are not distributed. **SignPath must confirm whether this packaging and provenance are acceptable before signing is enabled.** Our proposed scope does not independently sign bundled components.

## Responsibilities

- Maintainer, committer and reviewer: [chestandcompass](https://github.com/chestandcompass).
- Proposed release-signing approver: [chestandcompass](https://github.com/chestandcompass).
- External contributions require maintainer review. Every future signing request requires explicit maintainer approval and MFA on the repository and signing accounts.

If accepted, we will add the required attribution: “Free code signing provided by SignPath.io, certificate by SignPath Foundation”, with links to both providers. Until then, this statement is a planned acknowledgment, not a claim of service or endorsement.

See [Privacy](PRIVACY.md), [License and attribution](README.md#license-and-attribution), and the [SignPath Foundation conditions](https://signpath.org/terms).

A valid code signature identifies the signer and protects file integrity. It does not guarantee that every browser, antivirus or SmartScreen warning disappears immediately.
