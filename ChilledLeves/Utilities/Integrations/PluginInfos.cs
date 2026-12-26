using ChillCore.Gui.Panels;
using System;
using System.Collections.Generic;
using System.Text;

namespace ChilledLeves.Utilities.Integrations;

internal static class PluginRequirements
{
    private const string PunishRepo = "https://love.puni.sh/ment.json";
    private const string VeynRepo = "https://puni.sh/api/repository/veyn";
    private const string NightmareRepo = "https://raw.githubusercontent.com/NightmareXIV/MyDalamudPlugins/main/pluginmaster.json";

    public static readonly PluginDependency[] All =
    [
        new("Artisan", "Artisan", PunishRepo, "Can recieve items that you need to gather for your crafting list.", Optional: true),

        new("MappingTheRealm", "MappingTheRealm", PunishRepo, "Travels between zones, picks the aetherytes, and moves you around while doing leves."),
        new("vnavmesh", "vnavmesh", VeynRepo, "Backup for when MappingTheRealm isn't available, and the move buttons in the route editor.", Optional: true),
        new("Stylist", "Stylist", NightmareRepo, "Auto-equips gear from armory/inventory while leveling.", Optional: true),
    ];
}
