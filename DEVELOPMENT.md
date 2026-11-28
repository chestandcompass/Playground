# Developer guide

## Build requirements

- Windows and .NET SDK 8.
- Your own legitimate Slime Rancher 2 1.3.0 installation.
- MelonLoader 0.7.3. Launch the game with the loader once to generate local IL2CPP references.

```powershell
./Prepare-References.ps1 -GameDirectory 'path-to-game'
dotnet build SR2MP -c Release
dotnet run --project tests/StorageTests -c Release
./Build-Installer.ps1 -GameDirectory 'path-to-game'
```

Game libraries must remain local and must not be committed or distributed. The installer includes the loader and the required Microsoft .NET 6 runtime.

## Releases

Update release.json for a new binary release. The builder synchronizes version constants and generates the installer, DLL, and update manifest with hashes. Publish the manifest together with its matching release assets. Installation checks game-build compatibility and SHA-256 hashes.

Documentation-only changes do not require a new game build.

## Saves and guest profiles

Multiplayer data is stored under the user's LocalApplicationData directory in Playground/SlimeRancher2, separately from the game's original LocalLow saves. Display names are metadata separate from stable world identifiers.

Guest snapshots use native PlayerV12 serialization and native reference tables inside a checksummed atomic envelope. Legacy snapshots remain readable through the native load-reference factory. Restoration changes only personal vacuum contents; it preserves shared progression, currencies, health, position, slot definitions, and unlock state. Failed restoration must preserve the existing file.

Do not commit player profiles, save files, private logs, screenshots from personal sessions, or local regression fixtures.

## Networking and session state

LAN discovery uses UDP 19190; game connections use UDP 1919 by default. Invitation codes do not implement relay or NAT traversal.

The HUD distinguishes transport connection attempts from acknowledged sessions. Disconnected guests are blocked from interaction and returned to the menu. Host silence is measured with a monotonic clock; the timeout is ten seconds. Guest disconnect cleanup runs on the game thread, and queued client packets are ignored after disconnect.

World rules and storage snapshots are host-authoritative and use revisions. New gadget placement reserves stock on the host, deduplicates accepted requests, and restores stock after failed creation. Player cosmetics use validated identifiers and wait for remote models to become available.

## Validation

Preview 18 passed 99 automated assertions and eight native regression checks: legacy profile restoration, preservation of state outside inventory, self-contained reference tables, non-empty inventory round-tripping, corruption rejection, remote model initialization, compass/name initialization, and native menu return after disconnect.

A brief two-computer session confirmed remote character and marker visibility. This does not establish complete multiplayer correctness. Reconnection, concurrent interactions, appearance delivery, imports, deletion, and broader world synchronization require continued testing. Historical checks are recorded in CHANGELOG.md and individual release notes.

## Repository rename compatibility

Preview 19 reads the update feed through immutable GitHub repository ID 1472210540. Release downloads allow only the original and studio account names, with exact HTTPS repository and asset paths. SHA256 validation is retained. Generated manifests deliberately retain the original owner URL so earlier installers can accept the transition release through GitHub redirects. Preview 19 passed 110 automated assertions.


## World management

Save Files reuses the native six-slot list, summary panel and delete confirmation. Tabs switch the storage role without loading another role's options profile. Leaving the screen restores singleplayer storage. Selecting a world opens Playground actions only after the native landing menu finishes rebuilding.

Display names are sidecar metadata. Copies use the native GameV11 serializer, preserve existing reference-table ordering, normalize absent legacy tables to empty tables, and validate a complete native roundtrip before publication. Each copy receives a fresh native world identity and destination slot index. Guest inventories remain tied to their original host world.

WorldSlotFiles stages a complete destination directory and retains the previous directory as a sibling backup. A journal recovers interrupted directory swaps. Fingerprints reject stale confirmations, including changed profile settings; linked paths are refused. Source files are never rewritten.

The developer-only `--playground-menu-test --compass-profile worldmanager-smoke` configuration seeds a separate singleplayer test directory under Playground/tests before storage access. `slots-smoke` checks native copies in both directions, overwriting, fresh identities and sidecar renaming. It refuses to run against the original singleplayer directory. This does not replace a full gameplay test of every imported world.


## Online preview 22


The local test build uses built-in ClientWebSocket and bounded PGD1 datagram batches over the dedicated playground-relay service. No probe key or room signing secret is included in the mod. Room creation and traffic are bounded; capabilities are role-bound and expire after four hours. Only one host and one guest are supported. Ending either connection ends that lobby; a fresh lobby uses a fresh packet session, while guest progress remains bound to the stable world identity.

Build the current installer using `Build-Installer.ps1`. Online is an experimental preview, not a completed two-network gameplay validation. Do not ship a changed DLL under build 21. Keep generated download URLs compatible with old installers.

Evidence on 2026-11-27: 118 storage assertions; 6 relay policy tests; live .NET relay tests preserve 128 varied datagrams in both directions, reject protocol mismatch and ended codes, and close the opposite connection when either peer leaves. Native isolated single-instance test opened a real lobby, showed Copy online code without clipping at 2560x1440, and closed the host on native Save & Quit. A second native run used the real pause button, connected and disconnected a synthetic guest through the live service, and reopened a different lobby code without leaving the world or increasing NetworkTime component count. Final log-level and offline-broadcast guards were compiled after that run. The first new-world smoke logged a native missing-save lookup before its first save; the second existing-world run reached hosting without that lookup error. The synthetic traffic is not a two-computer gameplay test. Full world synchronization and latency across separate networks remain to be tested.


## Preview 23 readiness fix

A host reported UDP 1919 active but no UDP 19190 listener. Its log recorded Host world metadata is not ready during the one-shot discovery start. LAN discovery now retries once per second until ready and stops retries on transport switching or shutdown. Existing saves retain their selected native GameName as a validated identity fallback while metadata is absent; mismatched stale metadata is rejected. New host worlds checkpoint before opening the server. No random world IDs or guest profile resets are introduced. Continue selects the newest saved multiplayer slot from host storage and restores the previous menu storage role after enumeration.

Preview 23 checks: 122 pure storage/network/identity assertions; native Continue selected and loaded a host-only save, UDP 1919 and 19190 were present, an actual UDP discovery request received the correct protocol/port, and the runtime identity resolver retained the same ID with absent native metadata. The final Continue & Host caption and translations were compiled after the native Continue test. Two-PC confirmation of the reported failure remains pending.


## Preview 24 cyclic work and held objects

Short hitches were reported approximately every one to two seconds, followed by a host-held VacuumItem object dropping. Inspection found half-second global PaletteDirector/VacPaletteTarget searches, repeated storage setters, and a two-second ownership-maintenance loop. Ownership replacement explicitly releases the local VacuumItem grip. This update caches valid palette references with reset/invalidation, avoids equal-value native storage writes while retaining drift correction, respects recently heard owners during maintenance and scene acquisition, and rejects remote ownership/movement updates for an object held by the host. Held-actor detection is cached once per frame for movement packets and refreshed for transfer decisions. This is not a complete multi-guest ownership-lock protocol. No checkpoint cadence or save format changes are included. User-observed frame-time improvement still requires a real session comparison.

Native preview 24 checks passed for held-object claim rejection and unlocking after release, cached local style changes, all native Vacpack palettes, and storage updates/rebinding/out-of-order snapshots. During that run, an imported world's native metadata differed from its selected save identifier, keeping discovery pending. Preview 24 now treats the explicitly selected host save as authoritative instead of rejecting that mismatch; pure identity tests cover stale/imported metadata. These checks do not establish a measured frame-time improvement or reproduce a real two-PC hold session.

Final native run: the previously mismatched imported save started LAN on UDP 19190 immediately; metadata-independent identity and held-object protection checks passed. Installer payload/hashes verified.

## Preview 25

Guest death uses native ResetPlayer recovery without the ranch-house sleep screen. Guest sleep actions and local fast-forward calls are blocked; the host rejects client fast-forward requests while clients still accept host-directed time advancement. Native recovery clears all ammo slots and checkpoints the guest profile.

Vacpack use adds one byte to existing 8 Hz movement updates: two mode bits and a six-bit shot counter, including counter wrap and shots shorter than the send interval. The remote held model uses cached arm/coil bones for suction motion and recoil. It does not run a second VacuumItem or physics simulation. Stale updates, gadget mode and different scene groups stop use animations. Both computers must use the same preview. End-to-end two-PC timing and frame-time comparisons remain user tests.

Validation: 122 storage assertions and 12 transport checks pass in the sanitized checkout. Isolated native checks pass for host rejection of guest fast-forward packets, unchanged host sleep choices, removed guest sleep choices, blocked guest time advancement, native recovery, empty ammo, living health and no ranch-house screen after death. The real remote-spawn path passes model/marker checks, cached held-model bones, packet/handler state propagation, suction activation, short-shot counter wrap, stale-state recovery and the native local ShootEffect hook. A rendered suction-pose screenshot was inspected. Installer payload and hashes verified. These native tests simulate a guest in one game instance and do not replace a two-PC session test.

## Code signing preparation

See [signing preparation](signing/README.md) for the hosted installer review build, pinned dependencies, proposed artifact restrictions, application draft and unresolved provenance questions. The candidate workflow does not publish or sign releases and does not rebuild the game-dependent mod DLL. Existing release assets and update feed are unchanged.

## Historical validation notes moved from the player changelog

## Preview 18

- Validation: 99 automated assertions and eight native regression checks passed, including the reported legacy profile and native return to menu. A brief two-computer check confirmed remote character/marker visibility; broader multiplayer testing remains pending.

## Preview 16

- Validation: 90 automated assertions and 40 in-game cosmetic checks passed in one instance. Menu typing and color previews were inspected; two-PC delivery remains unverified.

## Preview 15

- Validation: 87 automated assertions and 29 cosmetic checks passed in one instance, including 23 native styles.

## Preview 14

- Validation: 87 automated assertions and 12 native checks passed: nine storage checks and three gadget-placement checks.

## Preview 13

- Validation: 79 automated assertions and seven native checks passed in one instance with a simulated guest role.

## Preview 12

- Check pointer confirmation, cancellation, Enter, and remembered-name prefill in-game for that release.

## Preview 1

- Check host creation, saving/loading, save isolation, and initial file/UDP behavior. Internet NAT traversal was not supported.
