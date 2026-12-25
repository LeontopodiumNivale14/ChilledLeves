/*
 * This file is used to import all the necessary namespaces and classes that are used in the plugin.
 * This file is then imported in ALL the files in the plugin.
 *
 * you never have to worry about importing the same namespaces in every file. Especially usefull für utility classes.
 */

global using Dalamud.Interface.Windowing;
global using Dalamud.Interface;
global using Dalamud.Plugin;
global using ECommons.DalamudServices;
global using ECommons.ImGuiMethods;
global using ECommons;
global using Dalamud.Bindings.ImGui;
global using System.Linq;
global using System.Numerics;
global using System;
global using static ECommons.GenericHelpers;

global using static ChilledLeves.ChilledLeves;

// Everything that comes from ChillCore. Doing these one at a time instead of the whole namespace,
// that way it doesn't fight with Ecommons over things like Svc and GenericHelpers while both are still in here
global using GameIcons = ChillCore.Gui.GameIcons;
global using IceLogging = ChillCore.Logging.IceLogging;
global using ImGui_Ice = ChillCore.Gui.IceGui;
global using Theme_Colors = ChillCore.Gui.Theme_Colors;

// tables being used acrossed the plugin
global using Dalamud.Plugin.Services;

