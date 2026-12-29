using Dalamud.Game.ClientState.Conditions;
using ECommons.GameHelpers;
using ChilledLeves.Resources;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ChilledLeves.Utilities.GatheringHelper;

/// <summary>
/// Feeds the fan rules in <see cref="FanFinder"/> from MappingTheRealm's mesh.
/// </summary>
public static class FanSource
{
    private static readonly TimeSpan PathTimeout = TimeSpan.FromSeconds(3);
    private const float PathEndSlack = 1f;
    private const float MaxLandingWalk = 12f;

    /// <summary>Why MappingTheRealm can't be used right now, or empty if it can</summary>
    private static string MtrProblem()
    {
        if (!P.mappingTheRealm.Installed || !P.mappingTheRealm.IsAvailable)
            return "MappingTheRealm isn't enabled";

        var mesh = P.mappingTheRealm.GetMeshStatus();
        return mesh.GroundReady && mesh.TerritoryId == Svc.ClientState.TerritoryType ? string.Empty : "MTR's ground mesh isn't ready";
    }

    // The "false": leave out ground you can't get to
    private static Vector3? MtrFloor(Vector3 point, float range) => P.mappingTheRealm.GetFloor(point, false, range);

    // The mesh lookups run in the background, but collision can't, so hop over for just that part
    public static bool[] ClearOnGameThread(IReadOnlyList<(Vector3 From, Vector3 To)> lines) =>
        Svc.Framework.RunOnFrameworkThread(() => FanFinder.CheckClear(lines)).GetAwaiter().GetResult();

    public static FanOptions OptionsFor(Vector3 nodePos) =>
        new(C.FanGen_Side, FanFinder.AngleTo(nodePos, Player.Position), C.FanGen_ClosestMaxArc, C.FanGen_StayLevel, C.FanGen_WallBuffer);

    /// <summary>
    /// Gathering fan for this node: open water while diving, otherwise MappingTheRealm's ground.
    /// </summary>
    public static Task<FanResult?> GenerateGatheringAsync(NodeLocation node)
    {
        var position = node.Position;
        var options = OptionsFor(position);

        if (Svc.Condition[ConditionFlag.Diving])
            return Svc.Framework.RunOnFrameworkThread(() => FanFinder.FindSwimmingFan(position, options));

        RequireMesh();
        RequireCollision(position);
        var reach = FromPlayer();
        return Task.Run(() => FanFinder.FindGatheringFan(position, options, MtrFloor, ClearOnGameThread, reach));
    }

    /// <summary>
    /// Landing fan, kept inside the node's current gathering fan. While diving it's the same as the gathering fan.
    /// </summary>
    public static Task<FanResult?> GenerateLandingAsync(NodeLocation node)
    {
        var position = node.Position;
        var options = OptionsFor(position);
        var current = node.Gathering_FanInfo;
        int arc = (((int)current.Fan_EndAngle - (int)current.Fan_StartAngle) % 360 + 360) % 360 + 1;
        var gathering = new FanResult(Copy(current), arc, arc);

        if (Svc.Condition[ConditionFlag.Diving])
            return Task.FromResult<FanResult?>(gathering);

        RequireMesh();
        RequireCollision(position);
        return Task.Run(() => FanFinder.FindLandingFan(position, gathering, options, MtrFloor, ClearOnGameThread, ToGathering(position, gathering)));
    }

    /// <summary>
    /// Both fans in one go without touching the node, the landing fan is based on the new gathering fan instead of the node's.
    /// </summary>
    public static async Task<(FanResult? Gathering, FanResult? Landing)> GenerateBothAsync(NodeLocation node)
    {
        var position = node.Position;
        var options = OptionsFor(position);

        if (Svc.Condition[ConditionFlag.Diving])
        {
            var fan = await Svc.Framework.RunOnFrameworkThread(() => FanFinder.FindSwimmingFan(position, options));
            return (fan, fan);
        }

        RequireMesh();
        RequireCollision(position);
        var reach = FromPlayer();
        return await Task.Run(() =>
        {
            var gathering = FanFinder.FindGatheringFan(position, options, MtrFloor, ClearOnGameThread, reach);
            var landing = gathering == null ? null : FanFinder.FindLandingFan(position, gathering, options, MtrFloor, ClearOnGameThread, ToGathering(position, gathering));
            return (gathering, landing);
        });
    }

    // Can we get to the gathering fan from where we are? Walking first, it's quicker to find out, then flying where that's allowed.
    private static FanFinder.ReachCheck? FromPlayer()
    {
        if (!C.FanGen_CheckReach)
            return null;

        var player = Player.Position;
        // Paths over ground have to start on it, and we may well be hovering over the node
        var ground = MtrFloor(player + new Vector3(0, 0.5f, 0), 1f) ?? player;
        bool canFly = P.mappingTheRealm.CanFly();
        return Remember(async spot =>
            await HasPathAsync(ground, spot, false, float.MaxValue) || (canFly && await HasPathAsync(player, spot, true, float.MaxValue)));
    }

    // After landing the rest is on foot, so that has to be a short walk and not a trip around the rock
    private static FanFinder.ReachCheck? ToGathering(Vector3 nodePos, FanResult gathering)
    {
        if (!C.FanGen_CheckReach)
            return null;

        var fan = gathering.Fan;
        var middle = FanFinder.PointOnFan(nodePos, fan.Fan_StartAngle + (gathering.Arc - 1) / 2f, (fan.Fan_DistanceMin + fan.Fan_DistanceMax) / 2f);
        if (MtrFloor(middle + new Vector3(0, fan.Fan_Height + 0.2f, 0), 0.5f) is not { } goal)
            return null;

        return Remember(spot => HasPathAsync(spot, goal, false, MaxLandingWalk));
    }

    // Picking a fan can take a few tries that mostly ask about the same spots
    private static FanFinder.ReachCheck Remember(Func<Vector3, Task<bool>> check)
    {
        var known = new Dictionary<(int, int, int), Task<bool>>();
        return spots => Task.WhenAll(spots.Select(spot =>
        {
            var key = ((int)MathF.Round(spot.X * 4), (int)MathF.Round(spot.Y * 4), (int)MathF.Round(spot.Z * 4));
            return known.TryGetValue(key, out var answer) ? answer : known[key] = check(spot);
        })).GetAwaiter().GetResult();
    }

    private static async Task<bool> HasPathAsync(Vector3 from, Vector3 to, bool fly, float maxLength)
    {
        using var timeout = new CancellationTokenSource(PathTimeout);
        try
        {
            var path = await Svc.Framework.RunOnTick(() => P.mappingTheRealm.CalculatePathAsync(from, to, fly, timeout.Token))
                .WaitAsync(timeout.Token).ConfigureAwait(false);
            // A path that stops short didn't make it
            if (path.Length == 0 || Vector3.Distance(path[^1], to) > PathEndSlack)
                return false;

            float length = Vector3.Distance(from, path[0]);
            for (int i = 1; i < path.Length; i++)
                length += Vector3.Distance(path[i - 1], path[i]);
            return length <= maxLength;
        }
        catch (Exception ex)
        {
            IceLogging.Debug($"[FanGen] No {(fly ? "flying" : "walking")} path from {from:N2} to {to:N2}: {ex.Message}");
            return false;
        }
    }

    private static void RequireMesh()
    {
        var problem = MtrProblem();
        if (problem.Length > 0)
            throw new InvalidOperationException(problem);
    }

    // MTR has the ground of the whole zone, but the game only has the collision of what's around the player.
    // Without it every rock and wall check comes back clear.
    private static void RequireCollision(Vector3 nodePos)
    {
        var lines = new List<(Vector3 From, Vector3 To)>();
        for (int angle = 0; angle < 360; angle += 30)
        {
            if (MtrFloor(FanFinder.PointOnFan(nodePos, angle, 1.5f) + new Vector3(0, 0.5f, 0), 0.5f) is { } ground)
                lines.Add((ground + new Vector3(0, 1f, 0), ground - new Vector3(0, 1f, 0)));
        }

        if (lines.Count > 0 && FanFinder.CheckClear(lines).All(clear => clear))
            throw new InvalidOperationException("Too far from the node to see rocks and walls, move closer");
    }

    private static FanInfo Copy(FanInfo fan) => new()
    {
        Fan_StartAngle = fan.Fan_StartAngle,
        Fan_EndAngle = fan.Fan_EndAngle,
        Fan_DistanceMin = fan.Fan_DistanceMin,
        Fan_DistanceMax = fan.Fan_DistanceMax,
        Fan_Height = fan.Fan_Height,
    };
}
