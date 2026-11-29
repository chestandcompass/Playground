using System.Text;
using HarmonyLib;
using Il2CppMonomiPark.SlimeRancher.Persist;
using Il2CppMonomiPark.SlimeRancher.Options;
using MelonLoader.Utils;

namespace SR2MP.Shared.Managers;

internal static class CoopSaveManager
{
    internal static readonly string Protocol = $"playground/1/{BuildInfo.Version}/{BuildInfo.UpdateBuild}";
    private static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Playground", "SlimeRancher2");
    internal static string Role { get; private set; } = "singleplayer";
    internal static string Profile { get; private set; } = "default";
    internal static bool Enabled => Role is "host" or "guest";
    internal static string? GuestWorld { get; private set; }
    internal static string WorldLabel { get; private set; } = "Not connected";
    private static bool guestWasBound;
    private static bool restorePending;
    private static ToggleOptionDefinition? guestTutorialOption;
    private static string? savedGuestTutorialValue;
    private static bool sessionActive;
    private static string? selectedHostName;
    private static string? selectedHostLabel;
    private static string? localAccount;
    private static string? originalDirectory;

    internal static void Initialize()
    {
        var args = Environment.GetCommandLineArgs();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--compass-role" && i + 1 < args.Length) Role = args[++i];
            else if (args[i] == "--compass-profile" && i + 1 < args.Length) Profile = args[++i];
        }
        if (Role != "singleplayer" && !Enabled) throw new InvalidDataException("Invalid co-op role.");
        if (Profile.Length is < 1 or > 48 || Profile.Any(c => !((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) && c != '-'))
            throw new InvalidDataException("Invalid co-op profile.");
        // IL2CPP constructors cannot be reliably detoured. Guard native storage entry points
        // instead, before any profile/settings/save IO or initialization takes place.
        var harmony = new HarmonyLib.Harmony("compass.coop.storage");
        foreach (var name in new[] { "GetAvailableGames", "GetFullFilePath", "StoreDataStream", "LoadDataStream", "FileExists", "ToPath", "DeleteGameData", "DeleteGamesData" })
        {
            harmony.Patch(AccessTools.Method(typeof(FileStorageProvider), name),
                prefix: new HarmonyMethod(typeof(CoopSaveManager), nameof(EnsureStorage)));
        }
    }

    private static void EnsureStorage(FileStorageProvider __instance)
    {
        if (string.IsNullOrEmpty(__instance.savePath))
            throw new InvalidOperationException("Storage has not been initialized; refusing file IO.");
        var original = Path.GetFullPath(__instance.savePath);
        WorldSlotFiles.Recover(original);
        if (Profile == "worldmanager-smoke" && Environment.GetCommandLineArgs().Contains("--playground-menu-test")
            && originalDirectory == null && !original.StartsWith(Path.GetFullPath(Root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            var isolated = Path.Combine(Root,"tests",Profile,"singleplayer","Saves");
            if(!Directory.Exists(isolated))
            {
                Directory.CreateDirectory(isolated);
                foreach(var file in Directory.EnumerateFiles(original))
                    File.Copy(file,Path.Combine(isolated,Path.GetFileName(file)),false);
            }
            originalDirectory = isolated;
            __instance.savePath = isolated;
            return;
        }
        if (original.StartsWith(Path.GetFullPath(Root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(original,originalDirectory,StringComparison.OrdinalIgnoreCase)) return;
        originalDirectory ??= original;
        if (!Enabled) return;
        // Hash the original path so different store accounts do not share local guest profiles.
        localAccount = CoopFiles.Key(original);
        var redirected = Path.Combine(Root, Role, Profile, localAccount, "Saves");
        WorldSlotFiles.Recover(redirected);
        Directory.CreateDirectory(redirected);
        __instance.savePath = redirected;
        SrLogger.LogMessage($"Playground storage: {redirected}");
    }

    internal static void SelectRole(string role, bool loadProfile = true)
    {
        if (GameHelpers.inGame || Main.Server.IsRunning || Main.Client.IsConnected)
            throw new InvalidOperationException("Return to the main menu before selecting a multiplayer world.");
        if (role is not ("host" or "guest" or "singleplayer")) throw new ArgumentException(nameof(role));
        originalDirectory ??= Storage.savePath;
        Role = role;
        selectedHostName = selectedHostLabel = null;
        HostWorldRules.Reset();
        StorageSynchronization.Reset();
        NetworkAmmoManager.ResetStorageRegistry();
        HostGadgetPlacement.Reset();
        PlayerCosmetics.Reset();
        SessionGuard.Reset();
        GuestRespawn.Reset();
        OnlineSession.Reset();
        GuestWorld = null;
        guestWasBound = false;
        restorePending = false;
        Storage.savePath = originalDirectory;
        EnsureStorage(Storage);
        if(loadProfile) GameContext.Instance.AutoSaveDirector.LoadProfile();
    }

    internal static void EndSession()
    {
        // StartNewGame/BeginLoad may clear an earlier session before a world has
        // actually started. That must not switch new multiplayer IO to singleplayer.
        if (!sessionActive || !Enabled || originalDirectory == null) return;
        sessionActive = false;
        HostWorldRules.Reset();
        StorageSynchronization.Reset();
        NetworkAmmoManager.ResetStorageRegistry();
        HostGadgetPlacement.Reset();
        PlayerCosmetics.Reset();
        SessionGuard.Reset();
        GuestRespawn.Reset();
        OnlineSession.Reset();
        Role = "singleplayer";
        selectedHostName = selectedHostLabel = null;
        GuestWorld = null;
        guestWasBound = false;
        restorePending = false;
        WorldLabel = "Not connected";
        Storage.savePath = originalDirectory;
        GameContext.Instance.AutoSaveDirector.LoadProfile();
    }

    internal static void MarkSessionStarted() => sessionActive = Enabled;

    private static string HostLabelsDirectory
        => Path.Combine(Root, "host", Profile, localAccount ?? throw new InvalidOperationException("No host account."), "WorldLabels");

    internal static string HostDisplayName(string gameName, string fallback)
    {
        if (Role != "host" || localAccount == null) return fallback;
        return WorldLabels.Read(HostLabelsDirectory, gameName, fallback);
    }

    internal static void RenameHostWorld(string gameName, string label)
    {
        if (Role != "host" || GameHelpers.inGame || Main.Server.IsRunning || Main.Client.IsConnected || localAccount == null)
            throw new InvalidOperationException("Return to the multiplayer world menu before renaming.");
        var expected = Path.GetFullPath(Path.Combine(Root, "host", Profile, localAccount, "Saves"));
        if (!string.Equals(Path.GetFullPath(Storage.savePath).TrimEnd(Path.DirectorySeparatorChar), expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("World labels are restricted to multiplayer host storage.");
        var exists = false;
        foreach (var group in GameContext.Instance.AutoSaveDirector.AvailableGamesByGameName())
            if (group.Key == gameName) { exists = true; break; }
        if (!exists) throw new InvalidOperationException("The multiplayer world no longer exists.");
        WorldLabels.Write(HostLabelsDirectory, gameName, label);
    }

    internal static void DeleteHostWorld(string gameName)
    {
        if (Role != "host" || GameHelpers.inGame || Main.Server.IsRunning || Main.Client.IsConnected || localAccount == null)
            throw new InvalidOperationException("Worlds can only be removed from the host world menu.");
        var expected = Path.GetFullPath(Path.Combine(Root, "host", Profile, localAccount, "Saves"));
        if (!string.Equals(Path.GetFullPath(Storage.savePath).TrimEnd(Path.DirectorySeparatorChar), expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Refusing to delete outside multiplayer host storage.");
        if (string.IsNullOrWhiteSpace(gameName)) throw new ArgumentException(nameof(gameName));
        var director = GameContext.Instance.AutoSaveDirector;
        var exists = false;
        foreach (var group in director.AvailableGamesByGameName())
            if (group.Key == gameName) { exists = true; break; }
        if (!exists) throw new InvalidOperationException("The multiplayer world no longer exists.");
        // Let the game remove every autosave belonging to this world, including its
        // native backups. Never enumerate/delete files by a display-name prefix.
        director.DeleteGame(gameName);
    }

    internal static bool ImportSingleplayer(Summary save)
    {
        SelectRole("singleplayer");
        // Resolve through the game's storage provider rather than guessing extensions.
        var source = Path.GetFullPath(Storage.GetFullFilePath(save.SaveName));
        var sourceRoot = Path.GetFullPath(Storage.savePath);
        if (!string.Equals(Path.GetDirectoryName(source), sourceRoot.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Save is outside the singleplayer directory.");
        var gameName = save.SaveIdentifier.GameName;
        SelectRole("host");
        // The native metadata keeps its world identity. A second import must never
        // merge with, roll back, or overwrite a previously played multiplayer copy.
        foreach (var group in GameContext.Instance.AutoSaveDirector.AvailableGamesByGameName())
            if (group.Key == gameName) return false;
        CoopFiles.CopySave(sourceRoot, Storage.savePath, Path.GetFileName(source));
        return true;
    }

    internal static bool CanNetwork(string role)
    {
        if (Role == role && (role != "guest" || !guestWasBound)) return true;
        SrLogger.LogWarning("Use the Compass co-op launcher with the correct role. Restart before joining another session.");
        return false;
    }

    internal static void PrepareHostWorld(string gameName, string displayName)
    {
        if (Role != "host" || GameHelpers.inGame || string.IsNullOrEmpty(gameName))
            throw new InvalidOperationException("Select a host world from the menu first.");
        selectedHostName = gameName;
        selectedHostLabel = displayName;
    }

    internal static (string id, string name) HostWorld()
    {
        var metadata = GameContext.Instance.AutoSaveDirector._currentGameMetadata;
        return ResolveHostWorld(metadata.HasValue ? metadata.Value.GameName : null);
    }

    internal static (string id, string name) ResolveHostWorld(string? metadataName)
    {
        if (Role != "host") throw new InvalidOperationException("Not in a host profile.");
        var saveName = SR2MP.Shared.Utils.HostWorldIdentity.Resolve(metadataName, selectedHostName);
        var id = CoopFiles.Key(SR2MP.Shared.Utils.PlayerIdGenerator.GeneratePersistentPlayerId() + "|" + Profile + "|" + saveName);
        return (id, HostDisplayName(saveName, selectedHostLabel ?? saveName));
    }

    internal static void BindGuest(string id, string name)
    {
        if (Role != "guest" || guestWasBound || localAccount == null)
            throw new InvalidOperationException("Guest profile is not ready.");
        var folder = CoopFiles.Child(Path.Combine(Root, "guest", Profile, localAccount, "Worlds"), id);
        Directory.CreateDirectory(folder);
        // The name is metadata only, never a path supplied by another machine.
        CoopFiles.WriteAtomic(Path.Combine(folder, "world-name.txt"), Encoding.UTF8.GetBytes(name));
        Storage.savePath = folder;
        GuestWorld = folder;
        WorldLabel = name;
        guestWasBound = true;
        restorePending = true;
        RestorePlayer();
        RestoreGuestTutorialPreference(folder);
    }

    private static void RestoreGuestTutorialPreference(string folder)
    {
        guestTutorialOption = null;
        savedGuestTutorialValue = null;
        try
        {
            var target = GameContext.Instance.GameSettingsDirector.tutorialsEnabled;
            var definition = Resources.FindObjectsOfTypeAll<ToggleOptionDefinition>()
                .FirstOrDefault(option => option.TargetBool != null && option.TargetBool.Pointer == target.Pointer);
            if (definition == null) return;
            guestTutorialOption = definition;

            var path = Path.Combine(folder, "tutorial-option.txt");
            if (!File.Exists(path) || new FileInfo(path).Length > 256) return;
            var value = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(value)) return;
            GameState.GetGameSettingsModel().GetOptionModelFromDefinition(definition)
                .Push(new OptionItemDataV01 { PersistenceKey = definition.ReferenceId, OptionValueKey = value });
            savedGuestTutorialValue = value;
        }
        catch (Exception ex) { SrLogger.LogWarning($"Guest tutorial preference could not be restored: {ex.Message}"); }
    }

    private static void SaveGuestTutorialPreference(string folder)
    {
        if (guestTutorialOption == null) return;
        try
        {
            var option = new OptionItemDataV01();
            GameState.GetGameSettingsModel().GetOptionModelFromDefinition(guestTutorialOption).Pull(option);
            var value = option.OptionValueKey;
            if (string.IsNullOrWhiteSpace(value) || value == savedGuestTutorialValue) return;
            CoopFiles.WriteAtomic(Path.Combine(folder, "tutorial-option.txt"), Encoding.UTF8.GetBytes(value));
            savedGuestTutorialValue = value;
        }
        catch (Exception ex) { SrLogger.LogWarning($"Guest tutorial preference could not be saved: {ex.Message}"); }
    }

    internal static FileStorageProvider Storage
        => GameContext.Instance.AutoSaveDirector._storageProvider.Cast<FileStorageProvider>();

    // Player snapshots use the game's own serializer, preserving slime appearance/emotion metadata.
    internal static void SavePlayer()
    {
        if (GuestWorld == null || restorePending || !Main.Client.IsJoined) return;
        SaveGuestTutorialPreference(GuestWorld);
        CoopFiles.WriteAtomic(Path.Combine(GuestWorld, "player.bin"), GuestPlayerProfile.Capture());
    }

    internal static System.Collections.IEnumerator SavePeriodically()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(15);
            try { SavePlayer(); }
            catch (Exception ex) { SrLogger.LogError($"Guest profile checkpoint failed: {ex}"); }
        }
    }

    private static void RestorePlayer()
    {
        var path = Path.Combine(GuestWorld!, "player.bin");
        if (File.Exists(path))
        {
            GuestPlayerProfile.Restore(File.ReadAllBytes(path));
        }
        else
        {
            // The staging world's inventory must never migrate between host worlds.
            var wasHandling = HandlingPacket;
            try
            {
                HandlingPacket = true;
                SceneContext.Instance.PlayerState.Ammo.Clear();
            }
            finally { HandlingPacket = wasHandling; }
        }
        restorePending = false;
    }
}
