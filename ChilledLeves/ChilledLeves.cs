using ChillCore;
using ChillCore.Gui;
using ChilledLeves.Config_Files;
using ChilledLeves.Enums;
using ChilledLeves.IPC;
using ChilledLeves.Resources;
using ChilledLeves.Scheduler;
using ChilledLeves.Scheduler.Handlers;
using ChilledLeves.Scheduler.Tasks;
using ChilledLeves.Ui.DebugTabs;
using ChilledLeves.Ui.MainWindow_Tabs.Route_Info;
using ChilledLeves.Ui.Windows;
using ChilledLeves.Ui.Windows.MainWindow;
using ChilledLeves.Utilities;
using ChilledLeves.Utilities.GatheringHelper;
using ChilledLeves.Utilities.LeveSheets;
using ChilledLeves.Utilities.LogInfo;
using ECommons.Automation.NeoTaskManager;
using ECommons.Configuration;
using ECommons.GameHelpers;
using ECommons.Throttlers;
using Pictomancy;
using ECommons.Logging;
using System.Diagnostics;
using System.Threading.Tasks;

namespace ChilledLeves;

public sealed class ChilledLeves : IDalamudPlugin
{
    public string Name => "ChilledLeves";
    internal static ChilledLeves P = null!;
    public static Config C => P.config;
    private Config config;

    // Window's that I use, base window to the settings... need these to actually show shit 
    internal WindowSystem windowSystem;
    internal Window_Debug debugWindow;
    internal Window_Alert alertUi; 
    internal Window_Main window_Main;
    internal Window_Overlay window_Overlay;
    internal Window_CraftDetails window_CraftDetails;

    // Taskmanager from Ecommons
    internal TaskManager taskManager;
    internal TaskManager navTask;

    // Internal IPC's that I use for... well plugins. 
    internal LifestreamIPC lifestream;
    internal NavmeshIPC navmesh;
    internal MappingTheRealmIPC mappingTheRealm;
    internal PandoraIPC pandora;
    internal ArtisanIPC artisan;
    internal GatherChill gatherChill;
    internal AutoRetainerIPC autoRetainer;
    internal StylistIPC stylist;

    // Pictoservice dependency
    public static PctContext PictoService;

    public ChilledLeves(IDalamudPluginInterface pi)
    {
        P = this;
        ECommonsMain.Init(pi, P, ECommons.Module.DalamudReflector, ECommons.Module.ObjectFunctions);
        ChillCoreMain.Init(pi);
        new ECommons.Schedulers.TickScheduler(Load);
        PictoService = PctService.Initialize(pi);
    }

    public static TaskManagerConfiguration taskConfig = new()
    {
        TimeLimitMS = 1200000,
        AbortOnTimeout = true,
        AbortOnError = true,
        TimeoutSilently = false,
        ShowDebug = true,
    };

    public void Load()
    {
        EzConfig.Migrate<Config>();
        config = EzConfig.Init<Config>();
        IceUi.Init(C, C.SaveDebounced);

        //IPC's that are used
        taskManager = new();
        navTask = new();

        lifestream = new();
        navmesh = new();
        mappingTheRealm = new();
        pandora = new();
        artisan = new();
        gatherChill = new();
        autoRetainer = new();
        stylist = new();

        // all the windows
        windowSystem = new();
        debugWindow = new();
        alertUi = new();

        window_Main = new();
        window_Overlay = new();
        window_CraftDetails = new();

        taskManager = new(taskConfig);
        navTask = new(taskConfig);

        Svc.PluginInterface.UiBuilder.OpenMainUi += () =>
        {
            window_Main.IsOpen = true;
        };
        Svc.PluginInterface.UiBuilder.OpenConfigUi += () =>
        {

        };

        // There's a lot of loading shit that doesn't need to be done immediately (Mainly sheets + route stuff)
        // So going to grab the config for these, load it all up post thread (and async) so you don't get a 3 second hitch with updating
        Config_Migrate.FindNodeFolder();
        var routeSaveLocation = C.RouteSaveLocation;
        var nodeSaveLocation = C.NodeSaveLocation;
        var loadSavedNodes = C.LoadSavedNodes;
        var timer = Stopwatch.StartNew();

        _ = Task.Run(() =>
        {
            ExcelHelper.Init();
            SheetInfo.GenerateSheetData();
            RouteLoader.LoadEverything(routeSaveLocation, nodeSaveLocation, loadSavedNodes);

            IceLogging.Info($"Background data load took {timer.ElapsedMilliseconds}ms", "Startup");
        }).ContinueWith(t =>
        {
            if (t.IsFaulted)
            {
                PluginLog.Error($"ChilledLeves failed to load its data:\n{t.Exception}");
                return;
            }

            // Back on the game thread for config writes, draw/tick hooks and commands
            Svc.Framework.RunOnFrameworkThread(() =>
            {
                if (disposed)
                    return;

                // Exceptions in here would otherwise vanish inside the framework task, and the UI would never hook up
                try
                {
                    SheetInfo.ApplySheetDataToConfig();
                    Config_Migrate.UpdateConfig();
                    Gather_Util.Update_GatheringDetails();
                }
                catch (Exception ex)
                {
                    PluginLog.Error($"ChilledLeves failed to sync its config with the sheet data:\n{ex}");
                }

                Svc.PluginInterface.UiBuilder.Draw += windowSystem.Draw;
                Svc.PluginInterface.UiBuilder.Draw += OnDraw;
                EzCmd.Add("/chilledleves", OnCommand, """
                    Open plugin interface
                    /chilledleves start | stop - starts/stops the turnin process
                    /chilledleves s|settings - Opens the worklist menu
                    /leveitalone - alias
                    """);
                EzCmd.Add("/leveitalone", OnCommand);
                Svc.Framework.Update += Tick;

                DataReady = true;
                IceLogging.Info($"Plugin ready after {timer.ElapsedMilliseconds}ms", "Startup");
            });
        });
    }

    /// <summary>
    /// True once the sheet/route data has finished loading and the draw + tick hooks are attached.
    /// </summary>
    public static bool DataReady { get; private set; } = false;
    private bool disposed = false;

    private void Tick(object _)
    {
        if (Svc.Objects.LocalPlayer != null)
        {
            if (EzThrottler.Throttle("Updating Character Info", 2000))
                Utils.OnLeveDataReady(Player.CID);

            SchedulerMain.Tick();

            if (Player.Available)
                NodeRecorder.Tick();
        }
        Pandora_Handler.Tick();
        TextAdvancedManager.Tick();
        YesAlreadyManager.Tick();
        SoundAlert.Tick();
    }

    public void OnDraw()
    {
        if (Player.Available)
            PictoManager.DrawPicto();
    }

    public void Dispose()
    {
        disposed = true;
        Safe(() => Svc.Framework.Update -= Tick);
        Safe(Task_MappingTheRealm.StopRoute);
        if (DataReady)
            Safe(Route_Details.SaveOnUnload);
        Safe(() => Svc.PluginInterface.UiBuilder.Draw -= windowSystem.Draw);
        Safe(() => Svc.PluginInterface.UiBuilder.Draw -= OnDraw);
        Safe(EzConfigExtensions.FlushPendingSave);
        AddonDebugTab.DisposeInstance();
        Safe(ChillCoreMain.Dispose);
        ECommonsMain.Dispose();
        Safe(TextAdvancedManager.UnlockTA);
        Safe(YesAlreadyManager.Unlock);
        PictoService.Dispose();
    }

    private void OnCommand(string command, string args)
    {
        string tag = "ChilledLeves: Command";

        var subcommands = args.Split(' ');

        if (subcommands.Length == 0 || args == "")
        {
            window_Main.IsOpen = !window_Main.IsOpen;
            return;
        }

        var firstArg = subcommands[0];

        if (firstArg.ToLower() == "d" || firstArg.ToLower() == "debug")
        {
            debugWindow.IsOpen = true;
            return;
        }
        else if (firstArg.ToLower() == "s" || firstArg.ToLower() == "settings")
        {
            window_Main.OpenTab(Enums.WindowSelection.Settings);
            return;
        }
        else if (firstArg.ToLower() == "overlay")
        {
            window_Overlay.Toggle();
        }
        else if (firstArg.ToLower() == "start")
        {
            Leve_Helper.SelectedMode = ModeSelection.Standard;
            Leve_Helper.State = LeveState.CheckLeves;
            return;
        }
        else if (firstArg.ToLower() == "stop")
        {
            SchedulerMain.DisablePlugin();
            return;
        }
        else if (firstArg.ToLower() == "test")
        {
            window_Main.IsOpen = true;
        }
        else
        {
            IceLogging.Verbose($"Length of array is: {subcommands.Length} & no matching description. Can't do command", tag);
            IceLogging.Verbose($"Command: -{command}- args?:-{args}-", tag);
            return;
        }
    }
}
