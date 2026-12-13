using System.Collections;
using SR2MP.Shared.Transport;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.Attributes;
using Il2CppMonomiPark.SlimeRancher.UI.ButtonBehavior;
using Il2CppMonomiPark.SlimeRancher.UI.MainMenu;
using Il2CppMonomiPark.SlimeRancher.UI.Framework.Data;
using Il2CppMonomiPark.SlimeRancher.UI.Pause;
using Il2CppMonomiPark.SlimeRancher.UI;
using Il2CppMonomiPark.SlimeRancher.Persist;
using Il2CppMonomiPark.SlimeRancher.SceneManagement;
using SR2MP.Shared.Managers;
using SR2MP.Shared.Utils;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace SR2MP.Runtime;

[MelonLoader.RegisterTypeInIl2Cpp]
public sealed class PlaygroundMenuItem : ButtonBehaviorModel
{
    private LocalizedString caption = null!;
    private Action? action;
    public PlaygroundMenuItem(IntPtr pointer) : base(pointer) { }
    [HideFromIl2Cpp]
    public PlaygroundMenuItem(ButtonBehaviorDefinition definition, string text, Action? onClick)
        : base(ClassInjector.DerivedConstructorPointer<PlaygroundMenuItem>())
    {
        ClassInjector.DerivedConstructorBody(this);
        _Definition_k__BackingField = definition;
        caption = NativeMenu.Text(definition.Label, text);
        action = onClick;
    }
    public override LocalizedString Label => caption;
    internal bool IsInformational => action == null;
    [HideFromIl2Cpp]
    internal void SetCaption(string text)
    {
        var updated = NativeMenu.Text(caption, text);
        caption.TableEntryReference = updated.TableEntryReference;
        caption.RefreshString();
    }
    public override void InvokeBehavior()
    {
        if (action != null) NativeMenu.Navigate(action);
    }
}

[MelonLoader.RegisterTypeInIl2Cpp]
public sealed class PlaygroundPauseItem : PauseItemModel
{
    private Action action = null!;
    public PlaygroundPauseItem(IntPtr pointer) : base(pointer) { }
    [HideFromIl2Cpp]
    public PlaygroundPauseItem(LocalizedString template, string text, Action onClick)
        : base(ClassInjector.DerivedConstructorPointer<PlaygroundPauseItem>())
    {
        ClassInjector.DerivedConstructorBody(this);
        label = NativeMenu.Text(template, text);
        shouldPlayCueOnSubmit = true;
        action = onClick;
    }
    [HideFromIl2Cpp]
    internal void SetCaption(string text)
    {
        var updated = NativeMenu.Text(label, text);
        label.TableEntryReference = updated.TableEntryReference;
        label.RefreshString();
    }
    public override bool DisplayItem() => true;
    public override void InvokeBehavior()
    {
        try { action(); }
        catch (Exception ex) { SrLogger.LogError($"Playground pause action: {ex}"); }
    }
}

internal static class NativeMenu
{
    private static MainMenuLandingRootUI? root;
    private static readonly List<ButtonBehaviorModel> originals = new();
    private static readonly List<PlaygroundMenuItem> keepAlive = new();
    private static bool customPage;
    private static bool homeVisible;
    private static string? pendingJoin;
    private static bool joinLoading;
    private static bool enteringWorld;
    private static bool pendingHost;
    private static bool navigationPending;
    private static int pageRevision;
    internal static int LandingGeneration { get; private set; }
    private static bool lanVisible, lanRefreshPending;
    private static int lanOffset;
    private static string lanSignature = "";
    private static string? smokeOriginalName;
    private static bool smokeOriginalConfirmed;
    private static readonly Dictionary<string, string> localizedSources = new();

    internal static LocalizedString Text(LocalizedString template, string text)
    {
        var table = LocalizationSettings.StringDatabase.GetTable(template.TableReference);
        if (table == null) throw new InvalidOperationException("The game's menu localization table is unavailable.");
        var key = "playground." + CoopFiles.Key(text);
        localizedSources[key] = text;
        // Register one stable entry in every locale, so existing native buttons
        // also update when the player changes language without restarting.
        table.AddEntry(key, PlaygroundLocalization.Translate(LocalizationSettings.SelectedLocale?.Identifier.Code, text));
        foreach (var locale in LocalizationSettings.AvailableLocales.Locales)
        {
            var localizedTable = LocalizationSettings.StringDatabase.GetTable(template.TableReference, locale);
            if (localizedTable != null)
                localizedTable.AddEntry(key, PlaygroundLocalization.Translate(locale.Identifier.Code, text));
        }
        return new LocalizedString(template.TableReference, key);
    }

    internal static string RefreshCaption(LocalizedString caption)
    {
        var key = caption.TableEntryReference.Key;
        if (key == null || !localizedSources.TryGetValue(key, out var source)) return "";
        var translated = PlaygroundLocalization.Translate(LocalizationSettings.SelectedLocale?.Identifier.Code, source);
        // Unity may unload runtime table entries when switching locales. Restore
        // the entry in the newly loaded table before refreshing the native label.
        var table = LocalizationSettings.StringDatabase.GetTable(caption.TableReference);
        if (table != null) { table.AddEntry(key, translated); caption.RefreshString(); }
        return translated;
    }

    internal static void AddVersionLabel()
    {
        const string labelName = "Ranch Pals Version Label";
        var gameVersion = Resources.FindObjectsOfTypeAll<Il2CppTMPro.TextMeshProUGUI>()
            .FirstOrDefault(label => label.name == "Version Label" &&
                label.gameObject.scene.name == "MainMenuUI");
        if (!gameVersion || gameVersion.transform.Find(labelName))
            return;

        var labelObject = new GameObject(labelName);
        labelObject.transform.SetParent(gameVersion.transform, false);
        var label = labelObject.AddComponent<Il2CppTMPro.TextMeshProUGUI>();
        label.font = gameVersion.font;
        label.fontSharedMaterial = gameVersion.fontSharedMaterial;
        label.fontSize = gameVersion.fontSize;
        label.alignment = gameVersion.alignment;
        label.color = Color.white;
        label.raycastTarget = false;
        label.text = $"Ranch Pals {BuildInfo.Version} preview {BuildInfo.UpdateBuild}";

        var rect = label.rectTransform;
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f, 0);
        rect.sizeDelta = new Vector2(0, gameVersion.rectTransform.rect.height);
        rect.anchoredPosition = new Vector2(0, 3);

        var notice = SessionGuard.TakeNotice();
        if (notice == null) return;
        var noticeObject = new GameObject("Multiplayer session notice");
        var noticeLabel = noticeObject.AddComponent<Il2CppTMPro.TextMeshProUGUI>();
        var noticeRect = noticeLabel.rectTransform;
        noticeRect.SetParent(gameVersion.canvas.transform, false);
        noticeRect.anchorMin = new Vector2(.1f, 1f);
        noticeRect.anchorMax = new Vector2(.9f, 1f);
        noticeRect.pivot = new Vector2(.5f, 1f);
        noticeRect.sizeDelta = new Vector2(0, 80);
        noticeRect.anchoredPosition = new Vector2(0, -22);
        noticeLabel.font = gameVersion.font;
        noticeLabel.fontSharedMaterial = gameVersion.fontSharedMaterial;
        noticeLabel.fontSize = gameVersion.fontSize * 1.25f;
        noticeLabel.alignment = Il2CppTMPro.TextAlignmentOptions.Center;
        noticeLabel.color = Color.white;
        noticeLabel.raycastTarget = false;
        noticeLabel.text = PlaygroundLocalization.Translate(LocalizationSettings.SelectedLocale?.Identifier.Code, notice);
        Object.Destroy(noticeObject, 12f);
    }

    internal static void AddEntry(MainMenuLandingRootUI menu)
    {
        LandingGeneration++;
        root = menu;
        originals.Clear();
        keepAlive.Clear();
        customPage = false;
        lanVisible = false;
        homeVisible = false;
        pageRevision++;
        foreach (var model in menu._models)
        {
            originals.Add(model);
            if (MenuSmokeTest.Enabled) SrLogger.LogMessage($"Native menu item: {model.Definition.name} / {model.Label.TableEntryReference.Key}");
        }
        if (originals.Count == 0) return;
        var entry = Item("Multiplayer", ShowHome);
        menu._models.Insert(Math.Min(1, menu._models.Count), entry);
        SrLogger.LogMessage("Playground: installed native main-menu entry.");
    }

    private static PlaygroundMenuItem Item(string text, Action? action)
    {
        var revision = pageRevision;
        var item = new PlaygroundMenuItem(originals[0].Definition, text, action == null ? null : () =>
        {
            if (revision == pageRevision) action();
        });
        keepAlive.Add(item);
        return item;
    }

    private static void Page(params (string text, Action? action)[] options)
    {
        if (root == null) return;
        PlayerNameEntry.Close();
        homeVisible = false;
        customPage = true;
        lanVisible = false;
        pageRevision++;
        var models = new Il2CppSystem.Collections.Generic.List<ButtonBehaviorModel>();
        foreach (var (text, action) in options) models.Add(Item(text, action));
        var provider = new GenericListViewDataProvider<ButtonBehaviorModel>(
            models.Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<ButtonBehaviorModel>>());
        root._models = models;
        root._listView.Interface.DataProvider = provider.Cast<IListViewDataProviderBase>();
        root._listView.Interface.FocusedIndex = 0;
        root._subListContainer.SetActive(false);
    }

    internal static void ShowHome()
    {
        var options = new List<(string, Action?)>();
        Il2CppMonomiPark.SlimeRancher.Persist.Summary? latest = null;
        var previousRole = CoopSaveManager.Role;
        try
        {
            foreach (var slot in WorldSlots.Read("host"))
                if (slot.Save != null && (latest == null || slot.Save.SaveTimestamp.CompareTo(latest.SaveTimestamp) > 0))
                    latest = slot.Save;
        }
        finally { CoopSaveManager.SelectRole(previousRole, false); }
        if (latest != null)
        {
            var save = latest;
            options.Add(("Continue & Host", () =>
            {
                CoopSaveManager.SelectRole("host");
                void Load()
                {
                    pendingHost = true;
                    CoopSaveManager.PrepareHostWorld(save.SaveIdentifier.GameName, WorldName(save));
                    GameContext.Instance.AutoSaveDirector.BeginLoad(save.SaveIdentifier, null);
                }
                if (Main.HasPlayerName) Load();
                else AskPlayerName(Load, ShowHome);
            }));
        }
        options.Add(("Create a world", CreateHost));
        options.Add(("My worlds", ShowWorlds));
        options.Add(("Join a friend", ShowJoin));
        options.Add((UpdateManager.Caption,
            UpdateManager.CanActivate ? () => { UpdateManager.Activate(); ShowHome(); } : null));
        options.Add(("Back", Back));
        Page(options.ToArray());
        homeVisible = true;
    }

    private static void ShowWorldManager()
    {
        WorldSlotMenu.Open();
    }

    internal static void OpenSaveFiles()
        => originals.First(m => m.Definition.name == "SaveFilesDisplay").InvokeBehavior();

    internal static void ClearWorldIntent() { pendingHost=false; pendingJoin=null; }

    internal static void CreateManagedWorld(string role, ButtonBehaviorModel native)
    {
        CoopSaveManager.SelectRole(role);
        if(role == "host") AskPlayerName(() => { pendingHost = true; native.InvokeBehavior(); },()=>WorldSlotMenu.Open(role));
        else native.InvokeBehavior();
    }

    internal static void ManageSelectedWorld(WorldSlot slot, Il2CppMonomiPark.SlimeRancher.UI.MainMenu.Model.LoadGameBehaviorModel native)
    {
        Page(("Play: " + slot.Label, () =>
        {
            CoopSaveManager.SelectRole(slot.Role);
            if(slot.Role == "host") AskPlayerName(() =>
            {
                pendingHost = true;
                CoopSaveManager.PrepareHostWorld(slot.Save!.SaveIdentifier.GameName, slot.Label);
                GameContext.Instance.AutoSaveDirector.BeginLoad(slot.Save!.SaveIdentifier,null);
            },()=>WorldSlotMenu.Open(slot.Role));
            else native.InvokeBehavior();
        }),
        ("Rename selected world",()=>RenameManagedWorld(slot)),
        (slot.Role == "host" ? "Copy to Singleplayer" : "Copy to Multiplayer",
            ()=>WorldSlotMenu.Open(slot.Role == "host" ? "singleplayer" : "host",slot)),
        ("Back",()=>WorldSlotMenu.Open(slot.Role)));
    }

    internal static void ConfirmWorldCopy(WorldSlot source,WorldSlot target)
    {
        string L(string text)=>PlaygroundLocalization.Translate(LocalizationSettings.SelectedLocale?.Identifier.Code,text);
        var from=L(source.Role=="host"?"Multiplayer":"Singleplayer")+" "+(source.Index+1)+": "+source.Label;
        var to=L(target.Role=="host"?"Multiplayer":"Singleplayer")+" "+(target.Index+1)+": "+(target.Save==null?L("Empty"):target.Label);
        Page(("Cancel",()=>WorldSlotMenu.Open(target.Role,source)),
            ("Copy from: "+from,null), ("Copy to: "+to,null),
            (target.Save==null?"Confirm copy":"Confirm overwrite",()=>
            {
                WorldSlots.Copy(source,target);
                Page(("World copied",null),("Continue",()=>WorldSlotMenu.Open(target.Role)));
            }));
    }

    internal static void RenameManagedWorld(WorldSlot slot)
    {
        void Confirm()
        {
            if(!PlayerNameEntry.Read(out var label)) return;
            WorldSlots.Rename(slot,label);
            PlayerNameEntry.Close();
            WorldSlotMenu.Open(slot.Role);
        }
        Page(("World name",PlayerNameEntry.Focus),("Continue",Confirm),("Back",PlayerNameEntry.Cancel));
        PlayerNameEntry.OpenWorld(slot.Label,Confirm,()=>WorldSlotMenu.Open(slot.Role));
    }

    internal static void RefreshUpdateStatus()
    {
        // An asynchronous update check must not replace a page the child just opened,
        // or move keyboard/controller focus back to the first button.
        var revision = pageRevision;
        Navigate(() =>
        {
            if (!homeVisible || revision != pageRevision || root == null || !root.gameObject.activeInHierarchy) return;
            var focus = root._listView.Interface.FocusedIndex;
            ShowHome();
            root._listView.Interface.FocusedIndex = focus;
        }, false);
    }

    internal static void Navigate(Action action, bool userAction = true)
    {
        if (userAction && navigationPending) return;
        if (userAction) navigationPending = true;
        MelonLoader.MelonCoroutines.Start(AfterSubmit());
        IEnumerator AfterSubmit()
        {
            // Let the native list finish its submit/selection callbacks before rebinding.
            yield return null;
            try { action(); }
            catch (Exception ex) { SrLogger.LogError($"Playground menu: {ex}"); ShowError(); }
            finally { if (userAction) navigationPending = false; }
        }
    }

    internal static void AfterSaveFiles(int generation,Action action)
    {
        MelonLoader.MelonCoroutines.Start(WaitForLanding());
        IEnumerator WaitForLanding()
        {
            var deadline=Time.realtimeSinceStartup+5f;
            while(LandingGeneration<=generation || root==null || !root.gameObject.activeInHierarchy)
            {
                if(Time.realtimeSinceStartup>deadline) { SrLogger.LogError("Save Files did not return to the landing menu."); yield break; }
                yield return null;
            }
            yield return null;
            Navigate(action,false);
        }
    }

    internal static void ShowError() => Page(
        ("That didn't work. Try again", ShowHome),
        ("Back", Back));

    private static ButtonBehaviorModel NewGameButton()
        => originals.FirstOrDefault(m => m.Definition.name.Contains("NewGame", StringComparison.OrdinalIgnoreCase)
            || m.Definition.Label.TableEntryReference.Key?.Contains("new_game", StringComparison.OrdinalIgnoreCase) == true)
            ?? Resources.FindObjectsOfTypeAll<ButtonBehaviorDefinition>()
                .First(d => d.name == "BeginNewGameDisplay").CreateButtonBehaviorModel();

    private static void CreateHost()
        => AskPlayerName(CreateHostWithName, ShowHome);

    private static void AskPlayerName(Action continueAction, Action backAction)
    {
        void Confirm()
        {
            if (PlayerNameEntry.Save()) continueAction();
        }
        Page(("Your name", PlayerNameEntry.Focus), (HairColors.Caption(Main.HairColor), PlayerNameEntry.CycleHair),
            ("Continue", Confirm), ("Back", PlayerNameEntry.Cancel));
        PlayerNameEntry.Open(Confirm, backAction);
    }

    internal static void RefreshHairCaption(int choice)
    {
        if (root != null && root._models.Count == 4)
            root._models[1].Cast<PlaygroundMenuItem>().SetCaption(HairColors.Caption(choice));
    }

    private static void CreateHostWithName()
    {
        CoopSaveManager.SelectRole("host");
        pendingHost = true;
        NewGameButton().InvokeBehavior();
    }

    private static void ShowWorlds()
    {
        WorldSlotMenu.Open("host");
    }

    private static void ShowWorldActions(Il2CppMonomiPark.SlimeRancher.Persist.Summary save) => Page(
        ("Play: " + WorldName(save), () => AskPlayerName(() =>
        {
            pendingHost = true;
            CoopSaveManager.PrepareHostWorld(save.SaveIdentifier.GameName, WorldName(save));
            GameContext.Instance.AutoSaveDirector.BeginLoad(save.SaveIdentifier, null);
        }, () => ShowWorldActions(save))),
        ("Rename multiplayer world", () => RenameWorld(save)),
        ("Delete multiplayer world", () => Page(
            // Cancel gets initial keyboard/controller focus. Removing a world always
            // requires a separate submit on the button carrying its actual name.
            ("Cancel", () => ShowWorldActions(save)),
            ("Yes, delete: " + WorldName(save), () =>
            {
                CoopSaveManager.DeleteHostWorld(save.SaveIdentifier.GameName);
                ShowWorlds();
            }))),
        ("Back", ShowWorlds));

    private static string WorldName(Il2CppMonomiPark.SlimeRancher.Persist.Summary save)
        => CoopSaveManager.HostDisplayName(save.SaveIdentifier.GameName, save.DisplayName);

    private static void RenameWorld(Il2CppMonomiPark.SlimeRancher.Persist.Summary save)
    {
        var current = WorldName(save);
        void Confirm()
        {
            if (!PlayerNameEntry.Read(out var name)) return;
            CoopSaveManager.RenameHostWorld(save.SaveIdentifier.GameName, name);
            PlayerNameEntry.Close();
            ShowWorldActions(save);
        }
        Page(("World name", PlayerNameEntry.Focus), ("Continue", Confirm), ("Back", PlayerNameEntry.Cancel));
        PlayerNameEntry.OpenWorld(current, Confirm, () => ShowWorldActions(save));
    }

    private static void ShowJoin() => Page(
        ("Find games on LAN", ShowLanGames),
        ("Paste code and join", JoinCopiedCode),
        ("How do I get a code?", ShowJoinHelp),
        ("Back", ShowHome));

    private static void ShowLanGames()
    {
        lanOffset = 0;
        LanDiscovery.StartBrowsing();
        RenderLanGames();
    }

    private static string LanSignature() => (LanDiscovery.Searching ? "search" : "done") + (LanDiscovery.Failed ? "error" : "")
        + string.Join("|", LanDiscovery.Worlds.OrderBy(w => w.Id).Select(w => w.Id + ":" + w.Name + ":" + w.Address + ":" + w.Port));

    private static void RenderLanGames()
    {
        var options = new List<(string, Action?)>();
        var worlds = LanDiscovery.Worlds.OrderBy(w => w.Name, StringComparer.CurrentCulture).ThenBy(w => w.Id).ToArray();
        if (lanOffset >= worlds.Length) lanOffset = 0;
        foreach (var world in worlds.Skip(lanOffset).Take(3))
            options.Add(("Join: " + world.Name, () =>
            {
                // Do not load a staging world for an entry that has already expired.
                var current = LanDiscovery.Worlds.FirstOrDefault(w => w.Id == world.Id && LanDiscovery.Now - w.LastSeen < 4);
                if (current == null) { RenderLanGames(); return; }
                StartJoin(JoinCode.Encode(current.Address, current.Port));
            }));
        if (worlds.Length == 0) options.Add((LanDiscovery.Failed ? "LAN search unavailable — try again"
            : LanDiscovery.Searching ? "Searching for LAN games..." : "No games found — same Wi-Fi and version?", null));
        if (worlds.Length > 3) options.Add(("Next games", () => { lanOffset = (lanOffset + 3) % worlds.Length; RenderLanGames(); }));
        options.Add(("Refresh LAN games", ShowLanGames));
        options.Add(("Back", ShowJoin));
        Page(options.ToArray());
        lanVisible = true;
        lanSignature = LanSignature();
    }

    internal static void UpdateLanBrowser()
    {
        if (!lanVisible || root == null || !root.gameObject.activeInHierarchy)
        {
            lanVisible = false;
            if (LanDiscovery.Browsing) LanDiscovery.StopBrowsing();
            return;
        }
        if (lanRefreshPending || navigationPending || lanSignature == LanSignature()) return;
        lanRefreshPending = true;
        var revision = pageRevision;
        Navigate(() =>
        {
            lanRefreshPending = false;
            if (!lanVisible || navigationPending || revision != pageRevision) return;
            // New or expired hosts update the list, not every heartbeat packet.
            var focus = root._listView.Interface.FocusedIndex;
            RenderLanGames();
            root._listView.Interface.FocusedIndex = Math.Min(focus, root._models.Count - 1);
        }, false);
    }

    private static void ShowImportWorlds()
    {
        CoopSaveManager.SelectRole("singleplayer");
        var options = new List<(string, Action?)>();
        foreach (var group in GameContext.Instance.AutoSaveDirector.AvailableGamesByGameName())
        {
            Il2CppMonomiPark.SlimeRancher.Persist.Summary? latest = null;
            foreach (var candidate in group.Value)
                if (!candidate.IsInvalid && (latest == null || candidate.SaveNumber > latest.SaveNumber)) latest = candidate;
            if (latest == null) continue;
            var selected = latest;
            options.Add((selected.DisplayName, () => Page(
                ("Copy: " + selected.DisplayName, () =>
                {
                    var copied = CoopSaveManager.ImportSingleplayer(selected);
                    Page((copied ? "Copied! Open My worlds"
                        : "This world already has a multiplayer copy", ShowWorlds),
                        ("Back", ShowHome));
                }),
                ("Original stays unchanged — go back", ShowImportWorlds))));
        }
        if (options.Count == 0)
            options.Add(("No singleplayer saves found", null));
        options.Add(("Back", ShowHome));
        Page(options.ToArray());
    }

    private static void ShowJoinHelp() => Page(
        ("Online: host pauses and opens an online lobby", null),
        ("Copy the received code (Ctrl+C)", null),
        ("Paste code and join", JoinCopiedCode),
        ("Back", ShowJoin));

    private static void JoinCopiedCode()
    {
        var code = GUIUtility.systemCopyBuffer.Trim();
        if (!OnlineLobbyClient.TryToken(code, out _) && !JoinCode.TryDecode(code, out _, out _, out _))
        {
            Page(("No valid code — copy it first (Ctrl+C)", null),
                ("Paste again and join", JoinCopiedCode),
                ("Back", ShowJoin));
            return;
        }
        StartJoin(code);
    }

    private static void StartJoin(string code)
        => AskPlayerName(() => StartJoinWithName(code), ShowJoin);

    private static void StartJoinWithName(string code)
    {
        if (joinLoading) return;
        lanVisible = false;
        LanDiscovery.StopBrowsing();
        // Keep the active local profile settings while routing guest save files separately.
        CoopSaveManager.SelectRole("guest", loadProfile: false);
        pendingJoin = code;
        joinLoading = true;
        Page(("Joining...", null));
        // Do not open NewGameOptionsUIRoot: guests do not configure the host's
        // world. Build the native default settings directly in guest-only storage.
        try
        {
            var director = GameContext.Instance.AutoSaveDirector;
            Summary? staging = null;
            // Continue relies on the loaded profile, which intentionally still
            // belongs to the local player. Enumerate the redirected saves instead.
            foreach (var group in director.AvailableGamesByGameName())
                foreach (var save in group.Value)
                    if (!save.IsInvalid && (staging == null || save.SaveTimestamp.CompareTo(staging.SaveTimestamp) > 0))
                        staging = save;

            if (staging != null)
            {
                SrLogger.LogMessage("Playground: reusing guest staging save without world settings.");
                GameContext.Instance.AutoSaveDirector.BeginLoad(staging.SaveIdentifier, null);
            }
            else
            {
                SrLogger.LogMessage("Playground: preparing guest staging save automatically.");
                var definitions = GameContext.Instance.OptionsDirector._optionsItemDefinitionsProvider
                    .GetAssetForCurrentPlatform().GetRuntime().GameBasedDefinitions;
                var settings = new Il2CppMonomiPark.SlimeRancher.DataModel.GameSettingsModel(
                    definitions.Cast<Il2CppSystem.Collections.Generic.IEnumerable<Il2CppMonomiPark.SlimeRancher.Options.OptionsItemDefinition>>());
                var icons = GameContext.Instance.GameSettingsDirector.gameIconCollection;
                if (icons.Count == 0) throw new InvalidOperationException("No native save icon is available.");
                settings.SetGameIconForNewGame(icons[0]);
                GameContext.Instance.AutoSaveDirector.StartNewGame(0, settings);
            }
        }
        catch
        {
            pendingJoin = null;
            joinLoading = false;
            CoopSaveManager.SelectRole("singleplayer");
            throw;
        }
    }

    internal static IEnumerator EnterWorld()
    {
        if(pendingHost && CoopSaveManager.Role != "host") pendingHost=false;
        if(pendingJoin != null && CoopSaveManager.Role != "guest") pendingJoin=null;
        if (enteringWorld || (!pendingHost && pendingJoin == null)) yield break;
        enteringWorld = true;
        try
        {
        yield return new WaitForSceneGroupLoad();
        yield return new WaitFrames(5);
        var intro = Resources.FindObjectsOfTypeAll<Il2CppMonomiPark.SlimeRancher.UI.IntroSequence.IntroSequenceUIRoot>()
            .FirstOrDefault(p => p.gameObject.activeInHierarchy);
        while (intro != null && intro.gameObject.activeInHierarchy)
            yield return null;
        yield return new WaitForSceneGroupLoad();
        while (!GameHelpers.inGame) yield return null;
        if (pendingJoin != null) SrLogger.LogMessage("Playground: guest staging is ready; connecting to the selected host.");
        CoopSaveManager.MarkSessionStarted();
        if (pendingHost)
        {
            pendingHost = false;
            if (!GameContext.Instance.AutoSaveDirector._currentGameMetadata.HasValue)
                GameContext.Instance.AutoSaveDirector.SaveGameAndFlush();
            Main.Server.Start(1919, false);
        }
        else if (pendingJoin != null)
        {
            // Keep the staging save reusable before switching to the host's slot.
            GameContext.Instance.AutoSaveDirector.SaveGameAndFlush();
            var code = pendingJoin;
            pendingJoin = null;
            if (OnlineLobbyClient.TryToken(code, out _))
            {
                var generation = OnlineSession.Generation;
                var connection = OnlineLobbyClient.JoinAsync(code, OnlineSession.Protocol);
                while (!connection.IsCompleted) yield return null;
                if (generation != OnlineSession.Generation || !GameHelpers.inGame || CoopSaveManager.Role != "guest")
                {
                    if (connection.IsCompletedSuccessfully) connection.Result.Dispose();
                    else _ = connection.Exception;
                    yield break;
                }
                if (connection.IsFaulted || connection.IsCanceled)
                {
                    _ = connection.Exception;
                    SessionGuard.BeginConnect();
                    SessionGuard.Failure("Online connection failed. Check the code and host, then try again.");
                }
                else if (GameHelpers.inGame && CoopSaveManager.Role == "guest")
                    Main.Client.Connect(RelayDatagramTransport.Peer.Address.ToString(), RelayDatagramTransport.Peer.Port, connection.Result);
                else connection.Result.Dispose();
            }
            else if (JoinCode.TryDecode(code, out var ip, out var port, out _)) Main.Client.Connect(ip.ToString(), port);
        }
        }
        finally
        {
            enteringWorld = false;
            joinLoading = false;
        }
    }

    internal static void UseDefaultGuestTransition(SceneLoadingParameters parameters)
    {
        if (pendingJoin != null && CoopSaveManager.Role == "guest"
            && parameters?.TransitionType == SceneTransitionType.NEWGAME)
            parameters.TransitionType = SceneTransitionType.DEFAULT;
    }

    private static void Back()
    {
        pendingHost = false;
        pendingJoin = null;
        homeVisible = false;
        lanVisible = false;
        CoopSaveManager.SelectRole("singleplayer");
        customPage = false;
        root!.CreateModels();
        root.Init();
    }

    internal static bool HandleCancel()
    {
        if (PlayerNameEntry.IsOpen) { Navigate(PlayerNameEntry.Cancel); return false; }
        if (joinLoading) return false;
        if (!customPage) return true;
        Navigate(Back);
        return false;
    }

    internal static void TestAction(string command)
    {
        if (!MenuSmokeTest.Enabled) return;
        switch (command)
        {
            case "engage":
                var prompt = Resources.FindObjectsOfTypeAll<StandaloneEngagementPrompt>().First(p => p.gameObject.activeInHierarchy);
                prompt.OnInteract(new UnityEngine.InputSystem.InputAction.CallbackContext());
                break;
            case "open":
                root!._models[1].InvokeBehavior();
                break;
            case "worlds": ShowWorlds(); break;
            case "join": ShowJoin(); break;
            case "lan": ShowLanGames(); break;
            case "join-smoke": StartJoin(JoinCode.Encode(IPAddress.Parse("127.0.0.2"), 1919)); break;
            case "name":
                smokeOriginalName ??= Main.RawUsername;
                if (smokeOriginalName == Main.RawUsername) smokeOriginalConfirmed = Main.HasPlayerName;
                AskPlayerName(ShowHome, ShowHome);
                break;
            case "name-type": PlayerNameEntry.TestText("Ola Łąka"); break;
            case "name-confirm": PlayerNameEntry.TestConfirm(); break;
            case "name-cancel": PlayerNameEntry.Cancel(); break;
            case "name-status": SrLogger.LogMessage($"SMOKE NAME: {Main.RawUsername}; confirmed={Main.HasPlayerName}"); break;
            case "name-restore":
                if (smokeOriginalName != null) Main.SetPlayerName(smokeOriginalName, smokeOriginalConfirmed);
                break;
            case "import": ShowImportWorlds(); break;
            case "manage": ShowWorldManager(); break;
            case "tab-host": WorldSlotMenu.Switch("host"); break;
            case "tab-single": WorldSlotMenu.Switch("singleplayer"); break;
            case "tab-host-click": WorldSlotMenu.TestTab("host"); break;
            case "slot-first": WorldSlotMenu.TestSelect(0); break;
            case "slot-last": WorldSlotMenu.TestSelect(5); break;
            case "world-copy": root!._models[2].InvokeBehavior(); break;
            case "world-rename": root!._models[1].InvokeBehavior(); break;
            case "slots-smoke": WorldSlots.SmokeTest(); break;
            case "join-paste": JoinCopiedCode(); break;
            case "join-help": ShowJoinHelp(); break;
            case "layout-small": Screen.SetResolution(1280, 720, false); break;
            case "layout-original": Screen.SetResolution(2560, 1440, true); break;
            case "locale-de":
            case "locale-en":
                foreach (var locale in LocalizationSettings.AvailableLocales.Locales)
                    if (locale.Identifier.Code.StartsWith(command.Substring(7), StringComparison.OrdinalIgnoreCase))
                    { LocalizationSettings.SelectedLocale = locale; break; }
                break;
            case "update-refresh": RefreshUpdateStatus(); break;
            case "load":
                ShowWorlds();
                root!._models[0].InvokeBehavior();
                break;
            case "create": CreateHost(); break;
            case "start":
                var options = Resources.FindObjectsOfTypeAll<NewGameOptionsUIRoot>().First(p => p.gameObject.activeInHierarchy);
                options.OnSubmit(new Il2CppMonomiPark.SlimeRancher.Input.InputEventData { Value = 1 });
                break;
            case "pause":
                Resources.FindObjectsOfTypeAll<Il2CppMonomiPark.SlimeRancher.Script.UI.Pause.PauseMenuDirector>()
                    .First(p => p.gameObject.activeInHierarchy).menuToggle.Perform();
                break;
            case "skip":
                Resources.FindObjectsOfTypeAll<Il2CppMonomiPark.SlimeRancher.UI.IntroSequence.IntroSequenceUIRoot>()
                    .First(p => p.gameObject.activeInHierarchy).NextOnPerformed(
                        new Il2CppMonomiPark.SlimeRancher.Input.InputEventData { Value = 1 });
                break;
            case "leave":
                Resources.FindObjectsOfTypeAll<Il2CppMonomiPark.SlimeRancher.Script.UI.Pause.PauseMenuDirector>()
                    .First(p => p.gameObject.activeInHierarchy).Quit();
                break;
            case "save": GameContext.Instance.AutoSaveDirector.SaveGameAndFlush(); break;
            case "status":
                SrLogger.LogMessage($"SMOKE: host={Main.Server.IsRunning}; guest={Main.Client.IsJoined}; role={CoopSaveManager.Role}; actors={ActorManager.ActorTypes.Count}; save={GameContext.Instance.AutoSaveDirector._storageProvider.Cast<FileStorageProvider>().savePath}");
                break;
            case "rules-smoke": HostWorldRules.SmokeTest(); break;
            case "storage-smoke": StorageSynchronization.SmokeTest(); break;
            case "held-actor-smoke": HeldActorSmoke.Run(); break;
            case "guest-respawn-smoke": MelonLoader.MelonCoroutines.Start(GuestRespawnSmoke.Run()); break;
            case "gadget-smoke": HostGadgetPlacement.SmokeTest(); break;
            case "cosmetics-smoke": PlayerCosmetics.SmokeTest(); break;
            case "hair-smoke": PlayerHair.SmokeTest(); break;
            case "guest-profile-smoke": GuestPlayerProfile.SmokeTest(); break;
            case "remote-player-smoke": MelonLoader.MelonCoroutines.Start(SR2MP.Handlers.Internal.ConnectionApproveHandler.SpawnSmoke()); break;
            case "disconnect-smoke": SessionGuard.TestLostConnection(); break;
            case "online":
                var pauseRoot = Resources.FindObjectsOfTypeAll<PauseMenuRoot>().First(p => p.gameObject.activeInHierarchy);
                pauseRoot._pausedItems[pauseRoot._pausedItems.Count - 1].InvokeBehavior();
                break;
            case "online-status": SrLogger.LogMessage($"ONLINE SMOKE: active={OnlineSession.IsOnline}; host={Main.Server.IsRunning}; peers={Main.Server.GetClientCount}"); break;
            case "online-cycle-smoke":
                var cyclePause = Resources.FindObjectsOfTypeAll<PauseMenuRoot>().First(p => p.gameObject.activeInHierarchy);
                MelonLoader.MelonCoroutines.Start(OnlineSession.TestCycle(cyclePause._pausedItems[cyclePause._pausedItems.Count - 1].Cast<PlaygroundPauseItem>()));
                break;
            case "host-existing-smoke":
                CoopSaveManager.SelectRole("host");
                var hostTestSlot = WorldSlots.Read("host").First(s => s.Save != null);
                pendingHost = true;
                CoopSaveManager.PrepareHostWorld(hostTestSlot.Save!.SaveIdentifier.GameName, hostTestSlot.Label);
                GameContext.Instance.AutoSaveDirector.BeginLoad(hostTestSlot.Save!.SaveIdentifier, null);
                break;
            case "host-metadata-smoke":
                var worldBefore = CoopSaveManager.HostWorld();
                var delayedWorld = CoopSaveManager.ResolveHostWorld(null);
                if (worldBefore.id != delayedWorld.id) throw new InvalidOperationException("Delayed metadata changed the world identity.");
                SrLogger.LogMessage("HOST METADATA PASS: selected save retains the same guest identity without native metadata.");
                break;
            case "play-selected": root!._models[0].InvokeBehavior(); break;
            case "back": Back(); break;
            case "home": ShowHome(); break;
            case "quit": Application.Quit(); break;
            default: throw new ArgumentException("Unknown menu integration test action.");
        }
    }

    internal static void AddPause(PauseMenuRoot pause)
    {
        if (!CoopSaveManager.Enabled || pause._pausedItems.Count == 0) return;
        var hasOptions = false;
        var hasResume = false;
        foreach (var model in pause._pausedItems)
        {
            hasOptions |= model.TryCast<OptionsPauseItemModel>() != null;
            hasResume |= model.TryCast<ResumePauseItemModel>() != null;
        }

        if (CoopSaveManager.Role == "guest")
        {
            var template = pause._pausedItems[0].Label;
            if (!hasResume)
            {
                var resume = new ResumePauseItemModel { label = Text(template, "Resume") };
                pause._pausedItems.Insert(0, resume);
            }
            if (!hasOptions)
            {
                var options = new OptionsPauseItemModel { label = Text(template, "Options") };
                pause._pausedItems.Add(new PlaygroundPauseItem(template, "Options", () =>
                    MelonLoader.MelonCoroutines.Start(OpenGuestPauseOptions(pause, options))));
            }
        }

        var caption = Main.Server.IsRunning ? "Copy invitation code"
            : "Save and disconnect";
        var item = new PlaygroundPauseItem(pause._pausedItems[0].Label, caption, () =>
        {
            if (Main.Server.IsRunning)
            {
                if (OnlineSession.CopyCode()) return;
                var address = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                    .Select(a => a.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
                if (address == null) throw new InvalidOperationException("No local network address.");
                GUIUtility.systemCopyBuffer = JoinCode.Encode(address, (ushort)Main.Server.Port);
            }
            else
            {
                CoopSaveManager.SavePlayer();
                Main.Client.Disconnect();
            }
        });
        if (CoopSaveManager.Role == "guest" || (Main.Server.IsRunning && !OnlineSession.IsOnline)) pause._pausedItems.Add(item);
        if (CoopSaveManager.Role == "host")
        {
            PlaygroundPauseItem online = null!;
            online = new PlaygroundPauseItem(pause._pausedItems[0].Label,
                OnlineSession.IsOnline ? "Copy online code" : "Open online lobby", () => OnlineSession.Open(online));
            pause._pausedItems.Add(online);
        }
        // The current pause button binds IMenuLabelItem, while the main-menu
        // button binds ButtonBehaviorModel. Using the legacy model as the binder
        // type creates unbound "label" placeholders for the whole pause menu.
        var items = new Il2CppSystem.Collections.Generic.List<Il2CppMonomiPark.SlimeRancher.UI.Pause.Model.IMenuLabelItem>();
        foreach (var model in pause._pausedItems)
            items.Add(model.Cast<Il2CppMonomiPark.SlimeRancher.UI.Pause.Model.IMenuLabelItem>());
        var provider = new GenericListViewDataProvider<Il2CppMonomiPark.SlimeRancher.UI.Pause.Model.IMenuLabelItem>(
            items.Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppMonomiPark.SlimeRancher.UI.Pause.Model.IMenuLabelItem>>());
        pause._pauseItemList.Interface.DataProvider = provider.Cast<IListViewDataProviderBase>();
    }

    private static IEnumerator OpenGuestPauseOptions(PauseMenuRoot pause, OptionsPauseItemModel options)
    {
        var existingGroup = pause.GetComponent<CanvasGroup>();
        var group = existingGroup ? existingGroup : pause.gameObject.AddComponent<CanvasGroup>();
        var alpha = group.alpha;
        var interactable = group.interactable;
        var blocksRaycasts = group.blocksRaycasts;
        group.alpha = 0;
        group.interactable = false;
        group.blocksRaycasts = false;
        try
        {
            options.InvokeBehavior();
            var deadline = Time.realtimeSinceStartup + 5f;
            while (pause && !UnityEngine.SceneManagement.SceneManager.GetSceneByName("MenuLayer_Options").isLoaded
                && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return null;
            var optionsRoot = Resources.FindObjectsOfTypeAll<Il2CppMonomiPark.SlimeRancher.UI.Options.OptionsUIRoot>()
                .FirstOrDefault(candidate => candidate.isActiveAndEnabled);
            if (optionsRoot != null)
            {
                optionsRoot.FocusUI();
                optionsRoot.optionsAdapterView.RefreshEnabled();
            }
            while (pause && UnityEngine.SceneManagement.SceneManager.GetSceneByName("MenuLayer_Options").isLoaded)
                yield return null;
        }
        finally
        {
            if (group)
            {
                group.alpha = alpha;
                group.interactable = interactable;
                group.blocksRaycasts = blocksRaycasts;
                if (!existingGroup) Object.Destroy(group);
            }
        }
    }
}

[HarmonyPatch(typeof(Il2CppMonomiPark.SlimeRancher.SceneManagement.SceneLoader), nameof(Il2CppMonomiPark.SlimeRancher.SceneManagement.SceneLoader.LoadSceneGroup))]
internal static class GuestStagingTransitionPatch
{
    internal static void Prefix(SceneLoadingParameters parameters) => NativeMenu.UseDefaultGuestTransition(parameters);
}

[HarmonyPatch(typeof(MainMenuLandingRootUI), nameof(MainMenuLandingRootUI.CreateModels))]
internal static class MainMenuEntryPatch
{
    internal static void Postfix(MainMenuLandingRootUI __instance) => NativeMenu.AddEntry(__instance);
}

[HarmonyPatch(typeof(MainMenuLandingRootUI), nameof(MainMenuLandingRootUI.UnityEngine_EventSystems_ICancelHandler_OnCancel))]
internal static class MainMenuCancelPatch
{
    internal static bool Prefix() => NativeMenu.HandleCancel();
}

[HarmonyPatch(typeof(PauseMenuRoot), nameof(PauseMenuRoot.Awake))]
internal static class PauseMenuEntryPatch
{
    internal static void Postfix(PauseMenuRoot __instance) => NativeMenu.AddPause(__instance);
}

[HarmonyPatch(typeof(SceneContext), nameof(SceneContext.Start))]
internal static class PendingSessionPatch
{
    internal static void Postfix()
    {
        GameHelpers.StartCoroutine(NativeMenu.EnterWorld());
    }
}
