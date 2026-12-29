using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;

namespace Proggies;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/proggies";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IObjectTable Objects { get; private set; } = null!;
    [PluginService] internal static IPartyList PartyList { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IDataManager Data { get; private set; } = null!;
    [PluginService] internal static ITextureProvider Textures { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IChatGui Chat { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider Interop { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    internal static Configuration Config { get; private set; } = null!;
    internal static bool Recording { get; private set; }
    internal static ActorEffects Effects { get; private set; } = null!;

    private readonly PullRecorder? recorder;
    private readonly ICallGateProvider<string, string, string> remote;
    private readonly WindowSystem windows = new("Proggies");
    private readonly MainWindow window;
    private readonly Stage stage;

    public Plugin()
    {
        Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Commands.AddHandler(CommandName, new CommandInfo((_, args) => { if (args.Trim() == "check") PullRecorder.StartCheck(); else Toggle(); }) { HelpMessage = "Who messed up what, party spots and recent pulls" });
        Effects = new ActorEffects();
        stage = new Stage();
        window = new MainWindow(stage);
        windows.AddWindow(window);
        PluginInterface.UiBuilder.Draw += windows.Draw;
        PluginInterface.UiBuilder.OpenConfigUi += Toggle;
        PluginInterface.UiBuilder.OpenMainUi += Toggle;
        try { recorder = new PullRecorder(); }
        catch (Exception e) { Log.Error(e, "recording is off"); } // the window still works after a game patch
        Recording = recorder != null;
        remote = PluginInterface.GetIpcProvider<string, string, string>("Proggies.Call");
        remote.RegisterFunc(Remote.Call);
    }

    public void Dispose()
    {
        remote.UnregisterFunc();
        stage.Dispose();
        recorder?.Dispose();
        Effects.Dispose();
        PluginInterface.UiBuilder.Draw -= windows.Draw;
        windows.RemoveAllWindows();
        window.Dispose();
        PluginInterface.UiBuilder.OpenConfigUi -= Toggle;
        PluginInterface.UiBuilder.OpenMainUi -= Toggle;
        Commands.RemoveHandler(CommandName);
    }

    /// <summary>The current party, or just this player when alone.</summary>
    internal static List<RaidPlayer> Party()
    {
        var party = PartyList.Select(p => new RaidPlayer(p.EntityId, p.Name.TextValue, p.ClassJob.Value.Abbreviation.ExtractText())).ToList();
        if (party.Count == 0 && Objects.LocalPlayer is { } me) party.Add(new(me.EntityId, me.Name.TextValue, me.ClassJob.Value.Abbreviation.ExtractText()));
        return party;
    }

    private void Toggle() => window.Toggle();
}
