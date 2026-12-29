using Dalamud.Interface.Utility.Raii;
using ChilledLeves.Resources;
using ChilledLeves.Scheduler.Handlers;
using ChilledLeves.Utilities.GatheringHelper;
using System.Threading.Tasks;

namespace ChilledLeves.Ui.MainWindow_Tabs.Route_Info;

/// <summary>
/// Generates new fans for a node and shows them next to the ones it had.<br></br>
/// Nothing on the node changes until "Use" is pressed.
/// </summary>
internal static class Fan_Compare
{
    private static readonly Vector4 OutlineColor = new(0.2f, 0.9f, 1f, 1f);

    private static NodeLocation? comparedNode;
    private static FanInfo savedGathering = new();
    private static FanInfo savedLanding = new();
    private static FanResult? newGathering;
    private static FanResult? newLanding;
    private static string problem = string.Empty;
    private static bool showOutline = true;
    private static bool isRunning;

    public static void Draw(NodeLocation node, uint territoryId)
    {
        ImGui.Separator();
        if (!ImGui.CollapsingHeader("Compare Fans"))
            return;

        // The mesh is only loaded for the zone we're standing in
        bool inZone = Svc.ClientState.TerritoryType == territoryId;
        using (ImRaii.Disabled(isRunning || !inZone))
        {
            if (ImGui.Button(isRunning ? "Comparing..." : "Compare"))
                _ = CompareAsync(node);
        }
        ImGui.SameLine();
        ImGui.TextDisabled(inZone ? "Doesn't change the node's fans" : "You need to be in this node's zone");

        if (isRunning || !ReferenceEquals(node, comparedNode))
            return;

        using (var table = ImRaii.Table("Fan Compare", 5, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingFixedFit))
        {
            if (!table)
                return;

            ImGui.TableSetupColumn("Fans");
            ImGui.TableSetupColumn("Gathering");
            ImGui.TableSetupColumn("Usable angles");
            ImGui.TableSetupColumn("Landing");
            ImGui.TableSetupColumn("##Use");
            ImGui.TableHeadersRow();

            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.Text("Before comparing");
            ImGui.TableNextColumn();
            ImGui.Text(Describe(savedGathering));
            ImGui.TableNextColumn();
            ImGui.TextDisabled("-");
            ImGui.TableNextColumn();
            ImGui.Text(Describe(savedLanding));
            ImGui.TableNextColumn();
            if (ImGui.SmallButton("Put back"))
            {
                CopyTo(savedGathering, node.Gathering_FanInfo);
                CopyTo(savedLanding, node.Flight_FanInfo);
            }

            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            using (ImRaii.PushColor(ImGuiCol.Text, OutlineColor))
                ImGui.Checkbox("New", ref showOutline);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("What the Generate Fan buttons would make with the settings at the top.\n\nTick to outline it in game.");
            ImGui.TableNextColumn();
            ImGui.Text(newGathering != null ? Describe(newGathering.Fan) : problem);
            if (newGathering is { Report.Length: > 0 } && ImGui.IsItemHovered())
                ImGui.SetTooltip(newGathering.Report);
            ImGui.TableNextColumn();
            ImGui.Text(newGathering != null ? $"{newGathering.UsableAngles} / 360" : "-");
            ImGui.TableNextColumn();
            ImGui.Text(newLanding != null ? Describe(newLanding.Fan) : newGathering != null ? "Nothing found" : "-");
            if (newLanding is { Report.Length: > 0 } && ImGui.IsItemHovered())
                ImGui.SetTooltip(newLanding.Report);
            ImGui.TableNextColumn();
            using (ImRaii.Disabled(newGathering == null || !ImGui.IsKeyDown(ImGuiKey.LeftShift)))
            {
                if (ImGui.SmallButton("Use"))
                {
                    CopyTo(newGathering!.Fan, node.Gathering_FanInfo);
                    if (newLanding != null)
                        CopyTo(newLanding.Fan, node.Flight_FanInfo);
                }
            }
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip("Hold Shift to put these fans on the node.\nA landing fan that wasn't found is left as it is.");
        }

        if (newGathering is { Reachable: false } || newLanding is { Reachable: false })
            ImGui.TextColored(new Vector4(1f, 0.75f, 0.2f, 1f), $"No path found for the new {(newGathering is { Reachable: false } ? "gathering" : "landing")} fan, check it before using it");

        if (!inZone || !showOutline)
            return;

        if (newGathering != null)
            PictoManager.DrawFanOutline(node.Position, newGathering.Fan, OutlineColor);
        if (newLanding != null)
            PictoManager.DrawFanOutline(node.Position, newLanding.Fan, OutlineColor);
    }

    /// <summary>Height, wall and side settings for the fan generator. Applies to the Generate Fan buttons as well as the comparison.</summary>
    public static void DrawOptions()
    {
        bool stayLevel = C.FanGen_StayLevel;
        if (ImGui.Checkbox("Keep fans at node height or below", ref stayLevel))
        {
            C.FanGen_StayLevel = stayLevel;
            C.SaveDebounced();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Only uses ground level with the node or lower.\nUntick it for nodes where the only place to stand is higher up.\nUnderwater, unticking it puts the fan 1 yalm above the node.");

        bool checkReach = C.FanGen_CheckReach;
        if (ImGui.Checkbox("Only use spots I can get to", ref checkReach))
        {
            C.FanGen_CheckReach = checkReach;
            C.SaveDebounced();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Asks MappingTheRealm for a path from where you are to the gathering fan, on foot or flying,\nand for a short walk from the landing fan to the gathering fan.\nNot used while diving.");

        var wallBuffer = C.FanGen_WallBuffer;
        ImGui.SetNextItemWidth(150);
        if (ImGui.SliderFloat("Wall buffer", ref wallBuffer, 0f, 2f, wallBuffer <= 0 ? "Off" : "%.2f yalms"))
            C.FanGen_WallBuffer = Math.Clamp(wallBuffer, 0f, 2f);
        if (ImGui.IsItemDeactivatedAfterEdit())
            C.SaveDebounced();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Leaves out spots this close to a wall, rock or anything else solid.\nIf that leaves nothing decent, the fan is made without it.");

        bool closest = C.FanGen_Side == FanSide.ClosestToPlayer;
        ImGui.AlignTextToFramePadding();
        ImGui.Text("Generate on the");
        ImGui.SameLine();
        if (ImGui.RadioButton("widest side", !closest))
        {
            C.FanGen_Side = FanSide.Widest;
            C.SaveDebounced();
        }
        ImGui.SameLine();
        if (ImGui.RadioButton("side closest to me", closest))
        {
            C.FanGen_Side = FanSide.ClosestToPlayer;
            C.SaveDebounced();
        }

        if (!closest)
            return;

        var maxArc = C.FanGen_ClosestMaxArc;
        ImGui.SetNextItemWidth(150);
        if (ImGui.SliderInt("Max width (degrees)", ref maxArc, 30, 360))
            C.FanGen_ClosestMaxArc = Math.Clamp(maxArc, 30, 360);
        if (ImGui.IsItemDeactivatedAfterEdit())
            C.SaveDebounced();
    }

    private static async Task CompareAsync(NodeLocation node)
    {
        isRunning = true;
        try
        {
            comparedNode = node;
            CopyTo(node.Gathering_FanInfo, savedGathering);
            CopyTo(node.Flight_FanInfo, savedLanding);
            newGathering = null;
            newLanding = null;
            problem = "Nothing found";

            (newGathering, newLanding) = await FanSource.GenerateBothAsync(node);

            var gathering = newGathering != null ? $"{Describe(newGathering.Fan)}, usable {newGathering.UsableAngles}/360{(newGathering.Reachable ? "" : ", NO PATH")}" : problem;
            var landing = newLanding != null ? Describe(newLanding.Fan) + (newLanding.Reachable ? "" : ", NO PATH") : "none";
            if (newGathering != null)
                IceLogging.Info($"[FanCompare] Gathering directions: {newGathering.Report.Replace("\n", "; ")}");
            if (newLanding != null)
                IceLogging.Info($"[FanCompare] Landing directions: {newLanding.Report.Replace("\n", "; ")}");
            IceLogging.Info($"[FanCompare] {node.Position:N2} | before {Describe(savedGathering)} | gathering {gathering} | landing {landing}");
        }
        catch (InvalidOperationException ex)
        {
            // No mesh to use, the message says which plugin is missing or still loading
            problem = ex.Message;
            IceLogging.Error($"[FanCompare] Failed: {ex}");
        }
        catch (Exception ex)
        {
            problem = "Failed, see /xllog";
            IceLogging.Error($"[FanCompare] Failed: {ex}");
        }
        finally
        {
            isRunning = false;
        }
    }

    private static string Describe(FanInfo fan)
    {
        int arc = (((int)fan.Fan_EndAngle - (int)fan.Fan_StartAngle) % 360 + 360) % 360 + 1;
        return $"{fan.Fan_StartAngle:0} to {fan.Fan_EndAngle:0} ({arc}°), {fan.Fan_DistanceMin:0.0}-{fan.Fan_DistanceMax:0.0}y, height {fan.Fan_Height:0.00}";
    }

    private static void CopyTo(FanInfo from, FanInfo to)
    {
        to.Fan_StartAngle = from.Fan_StartAngle;
        to.Fan_EndAngle = from.Fan_EndAngle;
        to.Fan_DistanceMin = from.Fan_DistanceMin;
        to.Fan_DistanceMax = from.Fan_DistanceMax;
        to.Fan_Height = from.Fan_Height;
    }
}
