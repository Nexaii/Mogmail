using Dalamud.Game.Command;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Mogmail.Diagnostics;
using Mogmail.IPC;
using Mogmail.Localization;
using Mogmail.Managers;
using Mogmail.Models;
using Mogmail.Services;
using Mogmail.UI;

namespace Mogmail;

public sealed class Plugin : IDalamudPlugin
{
    public string Name => "Mogmail";

    [PluginService] public static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] public static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] public static IPluginLog PluginLog { get; private set; } = null!;
    [PluginService] public static IClientState ClientState { get; private set; } = null!;
    [PluginService] public static IFramework Framework { get; private set; } = null!;
    [PluginService] public static IGameGui GameGui { get; private set; } = null!;
    [PluginService] public static IGameInteropProvider GameInteropProvider { get; private set; } = null!;
    [PluginService] public static IDataManager Data { get; private set; } = null!;
    [PluginService] public static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] public static IChatGui Chat { get; private set; } = null!;
    [PluginService] public static ISigScanner SigScanner { get; private set; } = null!;
    [PluginService] public static IAddonLifecycle AddonLifecycle { get; private set; } = null!;
    [PluginService] public static ICondition Condition { get; private set; } = null!;
    [PluginService] public static IUnlockState UnlockState { get; private set; } = null!;

    public static Configuration Config { get; private set; } = null!;
    public static Plugin Instance { get; private set; } = null!;
    public static FileDialogManager FileDialogManager { get; } = new();

    public MailboxService Mailbox { get; }
    public MailRejectionWatcher MailRejectionWatcher { get; }
    public GiftEchoService GiftEcho { get; }
    public MailArchiveService Archive { get; }
    public ClaimQueueManager ClaimQueue { get; }
    public AttachmentPopManager PopQueue { get; }
    public ReadAllManager ReadAll { get; }
    public PopConfirmAutoclicker PopConfirmAutoclicker { get; }
    public MailFullPopupAutocloser MailFullPopupAutocloser { get; }
    public UseActionDiagnosticHook UseActionDiagnosticHook { get; }
    public PopAddonTraceLogger PopAddonTraceLogger { get; }
    public IPCProvider IPC { get; }

    private const string CommandName = "/mogmail";

    private readonly WindowSystem _windowSystem = new("Mogmail");
    private readonly InfoWindow _infoWindow;
    private readonly SettingsWindow _settingsWindow;
    private readonly ConfirmDialog _confirmDialog;
    private readonly TakeDeleteConfirmDialog _takeDeleteConfirmDialog;
    private readonly ToolbarWindow _toolbarWindow;
    private readonly ProcessingOverlay _processingOverlay;
    private readonly PopProgressOverlay _popProgressOverlay;
    private readonly SensitivePopConfirm _sensitivePopConfirm;
    private readonly ArchiveWindow _archiveWindow;
    private readonly CommandInfo _command;
    private int _commandVersion;
    private bool _disposed;

    public Plugin()
    {
        Instance = this;
        Config = PluginInterface.GetPluginConfig() as Configuration
            ?? new Configuration { LastSeenWhatsNewRevision = Common.Changelog.Revision };

        Log.Init("Mogmail", PluginLog, () => false, () => string.Empty, string.Empty);
        Loc.Apply();
        Common.Chat.Init("Mogmail", Chat);

        Mailbox = new MailboxService();
        MailRejectionWatcher = new MailRejectionWatcher(Chat);
        GiftEcho = new GiftEchoService();
        Archive = new MailArchiveService();
        ClaimQueue = new ClaimQueueManager();
        PopQueue = new AttachmentPopManager();
        ReadAll = new ReadAllManager();
        PopConfirmAutoclicker = new PopConfirmAutoclicker();
        MailFullPopupAutocloser = new MailFullPopupAutocloser();
        UseActionDiagnosticHook = new UseActionDiagnosticHook();
        PopAddonTraceLogger = new PopAddonTraceLogger();
        IPC = new IPCProvider();

        _infoWindow = new InfoWindow();
        _settingsWindow = new SettingsWindow(_infoWindow);
        _confirmDialog = new ConfirmDialog();
        _takeDeleteConfirmDialog = new TakeDeleteConfirmDialog();
        _toolbarWindow = new ToolbarWindow(_confirmDialog, _takeDeleteConfirmDialog);
        _processingOverlay = new ProcessingOverlay();
        _popProgressOverlay = new PopProgressOverlay();
        _sensitivePopConfirm = new SensitivePopConfirm();
        _archiveWindow = new ArchiveWindow();

        _windowSystem.AddWindow(_infoWindow);
        _windowSystem.AddWindow(_settingsWindow);
        _windowSystem.AddWindow(_confirmDialog);
        _windowSystem.AddWindow(_takeDeleteConfirmDialog);
        _windowSystem.AddWindow(_toolbarWindow);
        _windowSystem.AddWindow(_processingOverlay);
        _windowSystem.AddWindow(_popProgressOverlay);
        _windowSystem.AddWindow(_sensitivePopConfirm);
        _windowSystem.AddWindow(_archiveWindow);

        PluginInterface.UiBuilder.Draw += OnDraw;
        PluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
        PluginInterface.UiBuilder.OpenMainUi += OpenSettings;
        PluginInterface.LanguageChanged += OnLanguageChanged;

        _command = new CommandInfo(OnCommand) { HelpMessage = Loc.GameText(nameof(Strings.Command_Help)) };
        _commandVersion = Loc.Version;
        CommandManager.AddHandler(CommandName, _command);

        Log.Info("[Mogmail] loaded");

        if (Common.Changelog.Revision > Config.LastSeenWhatsNewRevision)
        {
            Config.LastSeenWhatsNewRevision = Common.Changelog.Revision;
            Config.Save();
            _infoWindow.OpenTo(InfoTab.Changelog);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        IPC.Dispose();
        Mailbox.Dispose();
        MailRejectionWatcher.Dispose();
        PopAddonTraceLogger.Dispose();
        UseActionDiagnosticHook.Dispose();
        MailFullPopupAutocloser.Dispose();
        PopConfirmAutoclicker.Dispose();
        ReadAll.Dispose();
        PopQueue.Dispose();
        ClaimQueue.Dispose();
        Archive.Dispose();

        PluginInterface.UiBuilder.Draw -= OnDraw;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        PluginInterface.UiBuilder.OpenMainUi -= OpenSettings;
        PluginInterface.LanguageChanged -= OnLanguageChanged;
        _settingsWindow.Dispose();
        _windowSystem.RemoveAllWindows();

        CommandManager.RemoveHandler(CommandName);

        Config.Save();

        Log.Info("[Mogmail] unloaded");
        Log.Shutdown();
    }

    private static void OnLanguageChanged(string langCode) => Loc.Apply();

    private void OnDraw()
    {
        if (_commandVersion != Loc.Version)
        {
            _command.HelpMessage = Loc.GameText(nameof(Strings.Command_Help));
            _commandVersion = Loc.Version;
        }
        _windowSystem.Draw();
        FileDialogManager.Draw();
    }

    private void OnCommand(string command, string args)
    {
        var trimmed = args.Trim();
        if (trimmed.Length == 0)
        {
            OpenSettings();
            return;
        }

        var firstSpace = trimmed.IndexOf(' ');
        var sub = firstSpace < 0 ? trimmed : trimmed[..firstSpace];

        switch (sub.ToLowerInvariant())
        {
            case "pop":
                StartPopInteractive();
                return;
            case "stop":
                PopQueue.Disarm("user command");
                PopQueue.Abort(new RunLabel(nameof(Strings.Reason_UserCommand)));
                ClaimQueue.Abort(new RunLabel(nameof(Strings.Reason_UserCommand)));
                return;
            case "archive":
                if (!Config.EnableArchive)
                {
                    Common.Chat.Result(Loc.GameText(nameof(Strings.Chat_ArchiveDisabled)));
                    return;
                }
                OpenArchiveWindow();
                return;
            default:
                Common.Chat.Warn(Loc.GameFormat(nameof(Strings.Chat_UnknownSubcommand), sub));
                return;
        }
    }

    public void OpenSettings() => _settingsWindow.IsOpen = true;

    public void OpenArchiveWindow()
    {
        _archiveWindow.IsOpen = true;
        _archiveWindow.BringToFront();
    }

    public void CloseArchiveWindow() => _archiveWindow.IsOpen = false;

    private void StartPopInteractive()
    {
        var eligible = Services.AttachmentPopManager.CollectAllowedSensitiveInInventory();
        if (eligible.Count > 0)
        {
            _sensitivePopConfirm.Show(
                eligible,
                onYes: () => PopQueue.Start(allowSensitive: true),
                onNo: () => PopQueue.Start(allowSensitive: false));
            return;
        }
        PopQueue.Start(allowSensitive: false);
    }

    public void ArmPopInteractive(string reason)
    {
        var eligible = Services.AttachmentPopManager.CollectAllowedSensitiveInInventory();
        if (eligible.Count > 0)
        {
            _sensitivePopConfirm.Show(
                eligible,
                onYes: () => PopQueue.Arm(reason, allowSensitive: true),
                onNo: () => PopQueue.Arm(reason, allowSensitive: false));
            return;
        }
        PopQueue.Arm(reason, allowSensitive: false);
    }
}
