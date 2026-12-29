using ChilledLeves.Utilities.GatheringHelper;

namespace ChilledLeves.Config_Files;

public partial class Config
{
    public string RouteSaveLocation { get; set; } = Svc.PluginInterface.GetPluginConfigDirectory();
    public string NodeSaveLocation { get; set; } = Svc.PluginInterface.GetPluginConfigDirectory();
    public bool SaveOnRouteChange { get; set; } = true;

    // Node Editor
    /// <summary>Record leve node positions anywhere you go, not just with the Node Editor open</summary>
    public bool RecordNodesInBackground { get; set; } = false;
    /// <summary>Record while the Node Editor tab is open (even if background recording is off)</summary>
    public bool RecordNodesWhileEditorOpen { get; set; } = true;
    /// <summary>Write changed zones to NodeSaveLocation on zone change and about once a minute</summary>
    public bool AutoSaveRecordedNodes { get; set; } = true;
    /// <summary>Load node files from NodeSaveLocation on startup (over the built in ones)</summary>
    public bool LoadSavedNodes { get; set; } = true;

    /// <summary>Which stretch of ground the fan generator goes for when there are several</summary>
    public FanSide FanGen_Side { get; set; } = FanSide.Widest;
    /// <summary>Widest a fan can be (degrees) when going for the side closest to the player</summary>
    public int FanGen_ClosestMaxArc { get; set; } = 120;
    /// <summary>Generated fans never go above the node's height</summary>
    public bool FanGen_StayLevel { get; set; } = true;
    /// <summary>How far generated fans stay from walls, 0 = off</summary>
    public float FanGen_WallBuffer { get; set; } = 1f;
    /// <summary>Only use spots MappingTheRealm finds a path to</summary>
    public bool FanGen_CheckReach { get; set; } = true;
}
