# Signing preparation

Status: **application submitted on 28 November 2026; awaiting a response. Review candidate only**. There is no signing account, token, approved certificate or production signing workflow configured by this change.

## Build the installer review candidate

On Windows with PowerShell 7:

```powershell
./Build-InstallerCandidate.ps1
```

This compiles the installer from checked-in source, without the game, proprietary references or executing downloaded dependencies. The mod, loader and runtime payloads are downloaded from fixed release URLs and checked against `candidate-inputs.json`. A unique staging directory prevents old files entering the payload. Product metadata is checked before writing the candidate and its `provenance.json` to `.local/signpath-candidate/output`.

The GitHub-hosted `Installer signing candidate` workflow also runs `--verify-payload`, which extracts and checks the embedded payload in the disposable runner without installing anything. The workflow uploads the EXE separately from the provenance report. Nothing is published to Releases and `update.json` is not changed.

`provenance.json` is a supporting report, not a cryptographic attestation or proof that the bundled mod DLL was compiled in CI. SignPath must verify GitHub's own workflow/artifact metadata.

## Questions requiring SignPath review

1. Can a source-built installer bundle our hash-pinned, locally built open-source mod DLL when compiling the mod needs nonredistributable game references? The candidate explicitly records `modBuiltInThisWorkflow: false`.
2. Does the mod's origin in Ranching Together / SR2MP require any additional fork provenance? The requested signature is for our installer, not the adapted synchronization DLL. Attribution remains public.
3. Are the bundled MelonLoader and Microsoft runtime acceptable dependencies for this scope?
4. Do installation, updater and relay disclosures meet their requirements? Confirm the owner's MFA and manual approval arrangement during enrollment; do not claim this has been verified here.

Do not enable production signing or assert Foundation acceptance while these questions are unresolved. Do not upload proprietary game references to make CI pass. If the proposed scope is rejected, redesign the distribution/build path with Foundation guidance.

## After acceptance

- Enroll the maintainer with MFA, install the SignPath GitHub integration with the approved repository scope and configure a manual-approval production signing policy.
- Review `artifact-configuration.xml` with SignPath. It restricts signing to the installer EXE and its product/company/version metadata; it does not deep-sign the bundled dependencies.
- Pin the official SignPath GitHub action to a reviewed commit and configure the organization/project/policy identifiers. Store its token only in GitHub Actions secrets; never in a file, artifact or game binary.
- Submit the GitHub artifact using its `artifact-id`, with `version` set to the four-part product version. Require manual approval for each signing request. See [official integration documentation](https://docs.signpath.io/trusted-build-systems/github).
- Download the signed EXE and check its Authenticode status and expected certificate, product metadata, embedded payload and SHA-256.
- Calculate the updater's installer hash **after signing**, then publish the signed installer and matching feed together. Signing changes the EXE hash. Keep the DLL hash unchanged unless the DLL itself changes.
- Add the accepted attribution and signature status to the public signing policy and release pages. Do not replace an existing release silently with a new candidate.
