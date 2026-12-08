using ECommons.Configuration;
namespace ChilledLeves.Config_Files;

public partial class Config
{
    public int ConfigVersion { get; set; } = 1;
    public string RouteSaveLocation { get; set; } = Svc.PluginInterface.GetPluginConfigDirectory();

    /// <summary>
    /// Serializes on the game thread, writes the file in the background (see EzConfigExtensions).
    /// </summary>
    public void Save()
    {
        EzConfigExtensions.SaveNow();
    }

    public void SaveDebounced()
    {
        EzConfigExtensions.SaveDebounced();
    }
}