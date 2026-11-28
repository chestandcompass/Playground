# Privacy

This policy covers the Playground mod and its installer. Slime Rancher 2, Steam, Windows and third-party services have their own policies.

## Local data

Playground stores multiplayer worlds, guest inventory profiles, display names, appearance choices and preferences locally under `Playground/SlimeRancher2` in the user's LocalApplicationData directory. Diagnostic messages are written to local MelonLoader logs. Playground does not automatically upload these files or send analytics or advertising telemetry.

## Installing and updating

Running the installer can contact GitHub to check the current release and download the mod. Selecting the in-game update controls contacts GitHub to check or download an update. Providers necessarily process the connection IP address and ordinary request metadata. Playground does not include save contents, player inventory or personal log files in update requests.

The installer can install MelonLoader and the Microsoft .NET runtime. MelonLoader may download its own tooling and generate local game references. These third-party operations are outside Playground's own updater. Installation changes files in the selected game directory and registers an uninstaller; uninstalling preserves save data.

## Playing together

LAN discovery broadcasts a query on the local network. A hosting world answers with its world name, compatibility information and connection details. Hosting or joining a game shares player names, appearance and gameplay state with the other participants. Invitation codes should be shared only with intended players.

Choosing online play connects through the Playground relay hosted on Cloudflare. The relay handles connection addresses, temporary lobby credentials and gameplay traffic. Lobby capability credentials expire after four hours. The relay code does not log or persist gameplay packet contents. Operational counters and temporary lobby state are used to enforce limits. Cloudflare can process infrastructure and connection metadata under its own policies. LAN games do not use this relay.

Playground does not upload your original singleplayer save files for matchmaking or update checks. Multiplayer necessarily transmits the game state needed to play together.

## Signing and external services

The proposed signing service would receive public build artifacts and repository/build information, not players' saves. SignPath is not yet enabled.

Provider information:

- [GitHub privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement)
- [Cloudflare privacy policy](https://www.cloudflare.com/privacypolicy/)
- [Microsoft privacy statement](https://privacy.microsoft.com/privacystatement)
- [MelonLoader project and documentation](https://github.com/LavaGang/MelonLoader)
- [SignPath privacy policy](https://about.signpath.io/privacy-policy)

Privacy questions can be raised through [the project repository](https://github.com/chestandcompass/Playground). Do not post invitation credentials, private logs or save files publicly.
