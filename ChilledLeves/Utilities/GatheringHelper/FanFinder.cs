using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using ChilledLeves.Resources;
using System.Collections.Generic;

namespace ChilledLeves.Utilities.GatheringHelper;

public enum FanSide
{
    /// <summary>The longest stretch of usable ground</summary>
    Widest,
    /// <summary>The stretch nearest to where the player is standing, cut down to a set width</summary>
    ClosestToPlayer,
}

/// <param name="PlayerAngle">Which way the player is from the node, see <see cref="FanFinder.AngleTo"/></param>
/// <param name="MaxArc">Widest the fan can be, in degrees. Only used by <see cref="FanSide.ClosestToPlayer"/></param>
/// <param name="StayLevel">Never use ground above the node, even if that means finding nothing</param>
/// <param name="WallBuffer">How far to stay from walls, given up on when that leaves nothing decent. 0 = off</param>
public sealed record FanOptions(FanSide Side, float PlayerAngle, int MaxArc, bool StayLevel, float WallBuffer);

/// <param name="Arc">Degrees the fan covers</param>
/// <param name="UsableAngles">Every degree that had ground, including the ones that didn't make it into the fan</param>
/// <param name="Reachable">False when it was checked and there's no confirmed way to get there</param>
/// <param name="Report">What was found in each direction, to see why a side was or wasn't picked</param>
public sealed record FanResult(FanInfo Fan, int Arc, int UsableAngles, bool Reachable = true, string Report = "");

/// <summary>
/// Turns "is there floor here?" lookups into a fan. Doesn't care which mesh is answering.<br></br>
/// Ground level with the node (or below it) beats raised ground, a sudden step or something in the way ends the fan,
/// and the fan can be picked by which side the player is on instead of by size.
/// </summary>
public static class FanFinder
{
    /// <summary>
    /// Highest floor at or under this point, or null. What counts as floor is up to whoever is answering.
    /// </summary>
    public delegate Vector3? FloorLookup(Vector3 point, float rangeXZ);

    /// <summary>
    /// For each line, true when nothing solid is in the way.
    /// </summary>
    public delegate bool[] ClearCheck(IReadOnlyList<(Vector3 From, Vector3 To)> lines);

    /// <summary>
    /// For each spot on the ground, true when there's a way to get to it.
    /// </summary>
    public delegate bool[] ReachCheck(IReadOnlyList<Vector3> spots);

    private enum Cover
    {
        /// <summary>Open sky</summary>
        None,
        /// <summary>Something overhead, like a cave or an overhang</summary>
        Roof,
        /// <summary>Inside something solid. Rocks are hollow and the mesh carries on underneath them</summary>
        Inside,
    }

    private readonly record struct Ground(Vector3 Near, Vector3 Far, float Highest, List<float> Heights);

    // Task_MoveCloser wants us within 3.4 of the node. Standing 2 away, that leaves about 2.7 of height to play with.
    private const float MaxHeightGap = 2.7f;
    /// <summary>Same limit in a straight line, for standing further out. Slightly less because we don't stop on the exact spot</summary>
    private const float MaxGatherDistance = 3.3f;
    private const float LevelAllowance = 0.5f;
    /// <summary>Meshes aren't exact, so "not above the node" still needs a little slack</summary>
    private const float MeshSlack = 0.2f;
    private const float StepHeight = 0.5f;
    /// <summary>Per half yalm, so ground that slopes off more than about 35 degrees isn't landed on</summary>
    private const float LandingStepHeight = 0.35f;
    /// <summary>How far to stay from a ledge when landing, given up on when that leaves nothing decent</summary>
    private const float EdgeMargin = 0.4f;
    private const float GroundTolerance = 0.5f;
    private const float FloorRange = 0.2f;
    /// <summary>Slimmer than this isn't worth using if raised ground has something better</summary>
    private const int DecentArc = 30;
    /// <summary>Slimmer than this is more likely a gap in the collision than a real spot</summary>
    private const int SliverArc = 10;
    private const float SwimHeight = 1f;
    private static readonly float[] SkySteps = [1.5f, 3f, 5f, 8f, 13f, 30f];

    private static readonly float[] GatheringDistances = [1f, 1.5f, 2f];
    // Deepest first. The slimmer ones are for ledges, where there isn't 1.5 yalms of ground to land on
    private static readonly float[][] LandingBands =
    [
        [2.5f, 3f, 3.5f, 4f],
        [2.5f, 3f, 3.5f],
        [2.5f, 3f],
        [2.25f, 2.5f, 2.75f],
        [2f, 2.25f, 2.5f],
    ];
    // Normal first. The ones further out are for nodes inside a rock or behind one, where there's nowhere to stand up close
    private static readonly float[][] GatheringBands =
    [
        GatheringDistances,
        [1.5f, 2f, 2.5f],
        [2f, 2.25f, 2.5f],
        [2.25f, 2.5f, 2.75f],
    ];
    /// <summary>An earlier band is kept as long as it has this much of the width a later one would get</summary>
    private const float KeepBandAt = 2f / 3f;

    // How good a fan's spots are, lower is better. Below these it's the number of the candidate it came from
    private const int BuriedTier = 40;
    private const int CoveredTier = 50;
    private const int NarrowTier = 100;
    private const int BlockedTier = 200;
    private const int UnreachableTier = 300;

    private const int ReachStep = 10;
    private const int MaxReachAttempts = 8;

    /// <summary>
    /// Fan to gather from. Close to the node when that's any good, further out when the node is buried in something.
    /// </summary>
    public static FanResult? FindGatheringFan(Vector3 nodePos, FanOptions options, FloorLookup floor, ClearCheck clear, ReachCheck? reach = null) =>
        BestBand(GatheringBands, 360, distances => FindOnGround(nodePos, 0, 360, distances, false, options, floor, clear, reach));

    /// <summary>
    /// Landing fan, kept inside the arc of the gathering fan.<br></br>
    /// As deep as it can be without losing much width, so on a ledge this ends up as a slim strip along it.
    /// </summary>
    public static FanResult? FindLandingFan(Vector3 nodePos, FanResult gathering, FanOptions options, FloorLookup floor, ClearCheck clear, ReachCheck? reach = null)
    {
        // No point in landing closer to the node than where we'll gather from
        var bands = LandingBands.Where(distances => distances[0] >= gathering.Fan.Fan_DistanceMin);
        return BestBand(bands, gathering.Arc, distances =>
            FindOnGround(nodePos, (int)gathering.Fan.Fan_StartAngle, gathering.Arc, distances, true, options, floor, clear, reach));
    }

    // Best kind of ground first, then the earliest band that isn't much narrower than the others
    private static FanResult? BestBand(IEnumerable<float[]> bands, int fullArc, Func<float[], (FanResult Result, int Tier)?> find)
    {
        var found = new List<(FanResult Result, int Tier)>();
        foreach (var distances in bands)
        {
            if (find(distances) is not { } fan)
                continue;

            found.Add(fan);
            // Can't get any better than the whole arc on the best ground
            if (fan.Tier == 0 && fan.Result.Arc >= fullArc)
                break;
        }
        if (found.Count == 0)
            return null;

        int bestTier = found.Min(f => f.Tier);
        var good = found.Where(f => f.Tier == bestTier).Select(f => f.Result).ToList();
        int widest = good.Max(r => r.Arc);
        return good.First(r => r.Arc >= widest * KeepBandAt);
    }

    /// <summary>
    /// Fan for a node you swim to. There's no floor to look for, so this wants open water between the node and the fan.<br></br>
    /// Has to run on the framework thread, it uses the game's collision.
    /// </summary>
    public static FanResult? FindSwimmingFan(Vector3 nodePos, FanOptions options)
    {
        // Level with the node the lower check sits closer to the fan, or small bumps on the seabed would block it
        var (height, low, high) = options.StayLevel ? (0f, 0.3f, 1.3f) : (SwimHeight, SwimHeight - 0.5f, SwimHeight + 0.5f);

        var open = new bool[360];
        for (int angle = 0; angle < 360; angle++)
            open[angle] = IsOpenWater(nodePos, angle, low, high);

        FanResult? Pick(Func<int, bool> usable)
        {
            var heights = Enumerable.Range(0, 360).Select(angle => usable(angle) ? nodePos.Y : (float?)null).ToArray();
            return PickFan(nodePos, 0, heights, GatheringDistances, options);
        }

        var result = Pick(angle => open[angle] && HasRoomInWater(nodePos, angle, high, options.WallBuffer));
        if (options.WallBuffer > 0 && (result == null || result.Arc < DecentArc))
            result = Pick(angle => open[angle]);

        return result == null ? null : result with { Fan = WithHeight(result.Fan, height) };
    }

    private static bool HasRoomInWater(Vector3 nodePos, int angle, float height, float buffer)
    {
        var lift = new Vector3(0, height, 0);
        var near = PointOnFan(nodePos, angle, GatheringDistances[0]) + lift;
        var far = PointOnFan(nodePos, angle, GatheringDistances[^1]) + lift;
        return BufferLines(near, far, buffer).All(line => !IsBlocked(line.From, line.To));
    }

    // Feels out to both sides along the fan, and past its far edge. Not back towards the node, that's allowed to be close.
    private static IEnumerable<(Vector3 From, Vector3 To)> BufferLines(Vector3 near, Vector3 far, float buffer)
    {
        if (buffer <= 0)
            yield break;

        var outward = Vector3.Normalize(new Vector3(far.X - near.X, 0, far.Z - near.Z)) * buffer;
        var sideways = new Vector3(-outward.Z, 0, outward.X);
        foreach (var point in new[] { near, (near + far) / 2f, far })
        {
            yield return (point, point + sideways);
            yield return (point, point - sideways);
        }
        yield return (far, far + outward);
    }

    // Being on the same side of a wall as the node matters most. After that level beats raised, and at each height
    // room around it beats just being open. Blocked ground is only there so a cramped node still gets something.
    private static (FanResult Result, int Tier)? FindOnGround(Vector3 nodePos, int arcStart, int arcLength, float[] distances, bool landing, FanOptions options, FloorLookup floor, ClearCheck clear, ReachCheck? reach)
    {
        var grounds = new List<Ground?[]>();
        var candidates = new List<float?[]>();
        foreach (var allowedAbove in options.StayLevel ? new[] { MeshSlack } : new[] { LevelAllowance, MaxHeightGap })
        {
            var ground = new Ground?[arcLength];
            for (int i = 0; i < arcLength; i++)
                ground[i] = FindGround(nodePos, (arcStart + i) % 360, distances, allowedAbove, landing, floor);

            // Walking can drop off a ledge, landing can't. So that needs real ground right under it, and preferably around it
            if (landing)
            {
                var solid = HasSolidGround(nodePos, arcStart, ground, distances, 0, clear);
                for (int i = 0; i < arcLength; i++)
                {
                    if (!solid[i])
                        ground[i] = null;
                }

                var roomy = HasSolidGround(nodePos, arcStart, ground, distances, EdgeMargin, clear);
                var awayFromEdge = ground.Select((g, i) => roomy[i] ? g : null).ToArray();
                if (options.WallBuffer > 0)
                    candidates.Add(OnlyOpen(awayFromEdge, landing, options.WallBuffer, clear));
                candidates.Add(OnlyOpen(awayFromEdge, landing, 0, clear));
            }

            grounds.Add(ground);
            if (options.WallBuffer > 0)
                candidates.Add(OnlyOpen(ground, landing, options.WallBuffer, clear));
            candidates.Add(OnlyOpen(ground, landing, 0, clear));
        }

        int decent = Math.Min(DecentArc, arcLength);
        int sliver = Math.Min(SliverArc, arcLength);

        // First fan that's wide enough, or the widest one if none are. Index is which source it came from
        (FanResult Result, int Index)? Best(IEnumerable<float?[]> sources)
        {
            (FanResult Result, int Index)? best = null;
            int index = -1;
            foreach (var heights in sources)
            {
                index++;
                if (PickFan(nodePos, arcStart, heights, distances, options) is not { } result)
                    continue;
                if (result.Arc >= decent)
                    return (result, index);
                if (best == null || result.Arc > best.Value.Result.Arc)
                    best = (result, index);
            }
            return best;
        }

        // Nodes are often sunk into their tree or rock a bit, which blocks the view from everywhere.
        // Ignoring the last stretch before the node gets around that, and a wall is normally thicker.
        // Under open sky it can't be the inside of the rock, so there it's safe to ignore a bit more.
        var hasGround = Enumerable.Range(0, arcLength).Select(i => grounds.Any(g => g[i] != null)).ToArray();
        var isOpen = Enumerable.Range(0, arcLength).Select(i => candidates.Any(c => c[i] != null)).ToArray();
        var isRoomy = candidates[0].Select(h => h.HasValue).ToArray();
        var noPath = new bool[arcLength];

        // When collision only stops lines from one side, the inside of a rock can be told apart from a real roof,
        // and there's nothing wrong with standing under a tree. Otherwise a roof might just as well be a rock.
        bool roofIsFine = CollisionIsOneSided(grounds, clear);
        var cover = FindCover(grounds, clear);
        var views = new Dictionary<float, bool[]>();
        bool[] View(float ignored) =>
            views.TryGetValue(ignored, out var view) ? view : views[ignored] = CanSeeNode(nodePos, grounds, ignored, clear);

        if (reach == null)
            return WithReport(Select());

        // Leave out what can't be reached and pick again, until everything in the fan can be
        (FanResult Result, int Tier)? first = null;
        for (int attempt = 0; attempt < MaxReachAttempts; attempt++)
        {
            if (Select() is not { } picked)
                break;
            first ??= picked;
            if (DropUnreachable(picked.Result, arcStart, grounds, candidates, noPath, landing, reach))
                return WithReport(picked);
        }
        return first is { } unconfirmed ? WithReport((unconfirmed.Result with { Reachable = false }, UnreachableTier)) : null;

        (FanResult Result, int Tier)? WithReport((FanResult Result, int Tier)? fan) =>
            fan is { } f ? (f.Result with { Report = Describe() }, f.Tier) : null;

        string Describe()
        {
            var visible = View(1f);
            var parts = new List<string>();
            int from = 0;
            for (int i = 0; i < arcLength; i++)
            {
                if (i < arcLength - 1 && Reason(i) == Reason(i + 1))
                    continue;
                parts.Add($"{(arcStart + from) % 360}-{(arcStart + i) % 360} {Reason(i)}");
                from = i + 1;
            }
            return string.Join("\n", parts);

            string Reason(int i) =>
                !hasGround[i] ? "no usable ground"
                : !isOpen[i] ? "something in the way"
                : cover[i] == Cover.Inside ? "inside something"
                : !visible[i] ? "node blocked from view"
                : noPath[i] ? "no path"
                : cover[i] == Cover.Roof && !roofIsFine ? "covered"
                : !isRoomy[i] ? "fine but cramped"
                : cover[i] == Cover.Roof ? "good, under something"
                : "good";
        }

        (FanResult Result, int Tier)? Select()
        {
            FanResult? narrow = null;
            var openWorst = roofIsFine ? Cover.Roof : Cover.None;
            foreach (var (worst, ignoring, tier) in new[] { (openWorst, new[] { 0.1f, 0.5f, 1f }, 0), (openWorst, new[] { 2f }, BuriedTier), (Cover.Roof, new[] { 0.1f, 0.5f }, CoveredTier) })
            {
                // Deep inside a rock nothing nearby can see the node, so then the rock itself gets ignored.
                // That could also be a wall, so not when there's a narrow fan that does see it.
                if (tier == BuriedTier && narrow?.Arc >= sliver)
                    continue;

                foreach (var ignored in ignoring)
                {
                    var visible = View(ignored);
                    if (Best(candidates.Select(heights => heights.Select((h, i) => visible[i] && cover[i] <= worst ? h : null).ToArray())) is not { } found)
                        continue;
                    if (found.Result.Arc >= decent)
                        return (found.Result, found.Index + tier);
                    if (tier != BuriedTier && (narrow == null || found.Result.Arc > narrow.Arc))
                        narrow = found.Result;
                }
            }

            // A narrow fan on the right side still beats a wide one behind the wall
            if (narrow?.Arc >= sliver)
                return (narrow, NarrowTier);

            return Best(candidates.Concat(grounds.Select(ground => ground.Select(g => g?.Highest).ToArray()))) is { } any
                ? (any.Result, BlockedTier)
                : null;
        }
    }

    // Tries a spot every so many degrees. True if all of them can be reached, otherwise the angles around the ones that can't are taken out.
    private static bool DropUnreachable(FanResult fan, int arcStart, List<Ground?[]> grounds, List<float?[]> candidates, bool[] noPath, bool landing, ReachCheck reach)
    {
        int count = grounds[0].Length;
        int start = ((int)fan.Fan.Fan_StartAngle - arcStart + 360) % 360;
        int steps = Math.Max(1, (int)MathF.Ceiling((fan.Arc - 1f) / ReachStep));
        var offsets = Enumerable.Range(0, steps + 1).Select(i => (fan.Arc - 1) * i / steps).Distinct().ToList();

        var spots = new List<Vector3>();
        var angles = new List<int>();
        foreach (var offset in offsets)
        {
            int index = (start + offset) % count;
            if (grounds.Select(g => g[index]).FirstOrDefault(g => g != null) is not { } ground)
                continue;
            spots.Add(landing ? ground.Near : ground.Far);
            angles.Add(offset);
        }

        var results = reach(spots);
        if (results.All(reached => reached))
            return true;

        int around = (int)MathF.Ceiling((fan.Arc - 1f) / steps / 2f);
        for (int i = 0; i < results.Length; i++)
        {
            if (results[i])
                continue;

            for (int offset = Math.Max(0, angles[i] - around); offset <= Math.Min(fan.Arc - 1, angles[i] + around); offset++)
            {
                int index = (start + offset) % count;
                noPath[index] = true;
                foreach (var heights in candidates)
                    heights[index] = null;
                foreach (var ground in grounds)
                    ground[index] = null;
            }
        }
        return false;
    }

    // Looks at the ground from below: if a line can go up through it but not down, collision only works from the front
    private static bool CollisionIsOneSided(List<Ground?[]> grounds, ClearCheck clear)
    {
        var lines = new List<(Vector3 From, Vector3 To)>();
        for (int i = 0; i < grounds[0].Length; i += 5)
        {
            if (grounds.Select(g => g[i]).FirstOrDefault(g => g != null) is not { } ground)
                continue;
            var above = ground.Near + new Vector3(0, GroundTolerance, 0);
            var below = ground.Near - new Vector3(0, GroundTolerance, 0);
            lines.Add((above, below));
            lines.Add((below, above));
        }
        if (lines.Count == 0)
            return false;

        var results = clear(lines);
        int oneSided = 0, solid = 0;
        for (int i = 0; i < results.Length; i += 2)
        {
            if (results[i])
                continue;
            solid++;
            if (results[i + 1])
                oneSided++;
        }
        return solid > 0 && oneSided >= solid * 0.8f;
    }

    // Per angle, what's above the fan. A rock's top stops a line coming down, but not one going up from inside it,
    // while a real roof stops both. Goes up in steps because only the first thing overhead matters, a cave has rocks too.
    private static Cover[] FindCover(List<Ground?[]> grounds, ClearCheck clear)
    {
        var cover = new Cover[grounds[0].Length];
        var lines = new List<(Vector3 From, Vector3 To)>();
        var owners = new List<int>();
        for (int i = 0; i < cover.Length; i++)
        {
            if (grounds.Select(g => g[i]).FirstOrDefault(g => g != null) is not { } ground)
                continue;

            foreach (var spot in new[] { ground.Near, ground.Far })
            {
                for (int step = 1; step < SkySteps.Length; step++)
                {
                    var low = spot + new Vector3(0, SkySteps[step - 1], 0);
                    var high = spot + new Vector3(0, SkySteps[step], 0);
                    lines.Add((high, low));
                    lines.Add((low, high));
                }
                owners.Add(i);
            }
        }

        if (lines.Count == 0)
            return cover;

        var results = clear(lines);
        for (int i = 0; i < owners.Count; i++)
        {
            for (int step = 0; step < SkySteps.Length - 1; step++)
            {
                int line = (i * (SkySteps.Length - 1) + step) * 2;
                bool downClear = results[line], upClear = results[line + 1];
                if (downClear && upClear)
                    continue;

                var found = upClear ? Cover.Inside : Cover.Roof;
                if (found > cover[owners[i]])
                    cover[owners[i]] = found;
                break;
            }
        }
        return cover;
    }

    // Per angle, whether nothing solid sits between the node and the fan. Checked both ways, since walls can be solid from one side only.
    private static bool[] CanSeeNode(Vector3 nodePos, List<Ground?[]> grounds, float ignored, ClearCheck clear)
    {
        var visible = new bool[grounds[0].Length];
        var lines = new List<(Vector3 From, Vector3 To)>();
        var owners = new List<int>();
        for (int i = 0; i < visible.Length; i++)
        {
            // Raised lookups can land on something else than level ones, the lowest one is the fairest to look from
            if (grounds.Select(g => g[i]).FirstOrDefault(g => g != null) is not { } ground)
                continue;

            visible[i] = true;
            var eye = ground.Far + new Vector3(0, 1.5f, 0);
            var node = nodePos + new Vector3(0, 1f, 0);
            var target = node + Vector3.Normalize(eye - node) * ignored;
            lines.Add((eye, target));
            lines.Add((target, eye));
            owners.Add(i);
            owners.Add(i);
        }

        if (lines.Count == 0)
            return visible;

        var results = clear(lines);
        for (int i = 0; i < results.Length; i++)
            visible[owners[i]] &= results[i];
        return visible;
    }

    // Same idea as swimming: a body has to fit between the near and far edge, and landing also needs room overhead.
    // Starts at the near edge, what's between that and the node is up to CanSeeNode.
    private static float?[] OnlyOpen(Ground?[] ground, bool landing, float buffer, ClearCheck clear)
    {
        var lines = new List<(Vector3 From, Vector3 To)>();
        var owners = new List<int>();
        for (int i = 0; i < ground.Length; i++)
        {
            if (ground[i] is not { } g)
                continue;

            var knee = new Vector3(0, 0.5f, 0);
            var head = new Vector3(0, 1.5f, 0);
            lines.Add((g.Near + knee, g.Far + knee));
            lines.Add((g.Near + head, g.Far + head));
            owners.Add(i);
            owners.Add(i);
            foreach (var line in BufferLines(g.Near + knee, g.Far + knee, buffer).Concat(BufferLines(g.Near + head, g.Far + head, buffer)))
            {
                lines.Add(line);
                owners.Add(i);
            }
            if (landing)
            {
                var middle = (g.Near + g.Far) / 2f;
                lines.Add((middle + head, middle + new Vector3(0, 4f, 0)));
                owners.Add(i);
            }
        }

        var heights = ground.Select(g => g?.Highest).ToArray();
        if (lines.Count == 0)
            return heights;

        var results = clear(lines);
        for (int i = 0; i < results.Length; i++)
        {
            if (!results[i])
                heights[owners[i]] = null;
        }
        return heights;
    }

    // Per angle, whether the game itself has ground under every distance. The mesh isn't enough for this: it's simplified,
    // and looking for a floor can also find one slightly to the side, so both can stick out past a ledge.
    private static bool[] HasSolidGround(Vector3 nodePos, int arcStart, Ground?[] ground, float[] distances, float margin, ClearCheck clear)
    {
        var solid = new bool[ground.Length];
        var lines = new List<(Vector3 From, Vector3 To)>();
        var owners = new List<int>();
        for (int i = 0; i < ground.Length; i++)
        {
            if (ground[i] is not { } g)
                continue;

            solid[i] = true;
            int angle = (arcStart + i) % 360;
            for (int d = 0; d < distances.Length; d++)
            {
                var spot = PointOnFan(nodePos, angle, distances[d]);
                spot.Y = g.Heights[d];
                Add(i, spot);
                if (margin <= 0)
                    continue;

                var outward = PointOnFan(Vector3.Zero, angle, margin);
                var sideways = new Vector3(-outward.Z, 0, outward.X);
                Add(i, spot + outward);
                Add(i, spot + sideways);
                Add(i, spot - sideways);
            }
        }

        if (lines.Count == 0)
            return solid;

        // Clear means there was nothing to stand on
        var results = clear(lines);
        for (int i = 0; i < results.Length; i++)
        {
            if (results[i])
                solid[owners[i]] = false;
        }
        return solid;

        void Add(int owner, Vector3 spot)
        {
            lines.Add((spot + new Vector3(0, GroundTolerance, 0), spot - new Vector3(0, GroundTolerance, 0)));
            owners.Add(owner);
        }
    }

    // Floor along this angle, or null if any of the distances has nothing usable
    private static Ground? FindGround(Vector3 nodePos, int angle, float[] distances, float allowedAbove, bool landing, FloorLookup floor)
    {
        float highest = float.MinValue;
        Vector3? near = null, previous = null;
        var heights = new List<float>();
        float maxStep = landing ? LandingStepHeight * (distances[1] - distances[0]) / 0.5f : StepHeight;
        foreach (var distance in distances)
        {
            var point = PointOnFan(nodePos, angle, distance) + new Vector3(0, allowedAbove, 0);
            if (floor(point, FloorRange) is not { } found)
                return null;

            // Asking for a floor can still hand back one above us when there's nothing underneath
            float gap = landing ? MaxHeightGap : MathF.Min(MaxHeightGap, MathF.Sqrt(MaxGatherDistance * MaxGatherDistance - distance * distance));
            if (found.Y > point.Y + 0.05f || found.Y < nodePos.Y - gap)
                return null;
            if (previous.HasValue && MathF.Abs(found.Y - previous.Value.Y) > maxStep)
                return null;

            near ??= found;
            previous = found;
            heights.Add(found.Y);
            highest = MathF.Max(highest, found.Y);
        }
        return new(near!.Value, previous!.Value, highest, heights);
    }

    /// <summary>
    /// Checks lines against the game's collision. Has to run on the framework thread.
    /// </summary>
    public static bool[] CheckClear(IReadOnlyList<(Vector3 From, Vector3 To)> lines) =>
        lines.Select(line => !IsBlocked(line.From, line.To)).ToArray();

    private static FanResult? PickFan(Vector3 nodePos, int arcStart, float?[] heights, float[] distances, FanOptions options)
    {
        var runs = FindRuns(heights);
        if (runs.Count == 0)
            return null;

        var (start, length) = runs.MaxBy(r => r.Length);
        if (options.Side == FanSide.ClosestToPlayer)
        {
            float player = Wrap(options.PlayerAngle - arcStart);
            var decent = runs.Where(r => r.Length >= DecentArc).ToList();
            (start, length) = (decent.Count > 0 ? decent : runs).MinBy(r => GapToRun(player, r.Start, r.Length));

            int width = Math.Clamp(options.MaxArc, 1, length);
            if (width < length)
            {
                bool fullCircle = length == 360;
                float ahead = Wrap(player - start);
                // Player is outside the run: line up with whichever end is nearer
                if (!fullCircle && ahead > length - 1)
                    ahead = ahead - (length - 1) < 360 - ahead ? length - 1 : 0;

                int offset = (int)MathF.Round(ahead - width / 2f);
                start = (start + (fullCircle ? offset + 360 : Math.Clamp(offset, 0, length - width))) % 360;
                length = width;
            }
        }

        float highest = float.MinValue;
        for (int i = 0; i < length; i++)
            highest = MathF.Max(highest, heights[(start + i) % heights.Length]!.Value);

        var fan = new FanInfo
        {
            Fan_StartAngle = (arcStart + start) % 360,
            Fan_EndAngle = (arcStart + start + length - 1) % 360,
            Fan_DistanceMin = distances[0],
            Fan_DistanceMax = distances[^1],
            Fan_Height = highest > nodePos.Y && !options.StayLevel ? MathF.Round(highest - nodePos.Y + 0.2f, 2) : 0f,
        };
        return new(fan, length, heights.Count(h => h.HasValue));
    }

    // Unbroken stretches of usable angles. A missing angle or a sudden step in height ends one.
    private static List<(int Start, int Length)> FindRuns(float?[] heights)
    {
        int count = heights.Length;
        bool wraps = count == 360;

        bool Joined(int a, int b) =>
            heights[a] is { } first && heights[b] is { } second && MathF.Abs(first - second) <= StepHeight;

        // On a full circle, start right after a break so that no stretch gets cut in half at north
        int origin = 0;
        if (wraps)
        {
            origin = Enumerable.Range(0, count).FirstOrDefault(i => !Joined((i + count - 1) % count, i), -1);
            if (origin < 0)
                return [(0, count)];
        }

        var runs = new List<(int Start, int Length)>();
        int length = 0;
        for (int i = 0; i < count; i++)
        {
            int index = (origin + i) % count;
            if (!heights[index].HasValue)
                continue;

            length++;
            if (i == count - 1 || !Joined(index, (index + 1) % count))
            {
                runs.Add(((index - length + 1 + count) % count, length));
                length = 0;
            }
        }
        return runs;
    }

    private static float GapToRun(float angle, int start, int length)
    {
        float ahead = Wrap(angle - start);
        return ahead <= length - 1 ? 0 : MathF.Min(ahead - (length - 1), 360 - ahead);
    }

    // Looks from just above the node towards the near and far edge of the fan, at two heights so there's room for a body
    private static bool IsOpenWater(Vector3 nodePos, int angle, float low, float high)
    {
        var eye = nodePos + new Vector3(0, 2f, 0);
        foreach (var height in new[] { low, high })
        {
            var near = PointOnFan(nodePos, angle, GatheringDistances[0]) + new Vector3(0, height, 0);
            var far = PointOnFan(nodePos, angle, GatheringDistances[^1] + 0.5f) + new Vector3(0, height, 0);
            if (IsBlocked(eye, near) || IsBlocked(eye, far) || IsBlocked(near, far))
                return false;
        }
        return true;
    }

    private static bool IsBlocked(Vector3 from, Vector3 to)
    {
        var line = to - from;
        return BGCollisionModule.RaycastMaterialFilter(from, Vector3.Normalize(line), out _, line.Length());
    }

    private static FanInfo WithHeight(FanInfo fan, float height)
    {
        fan.Fan_Height = height;
        return fan;
    }

    public static Vector3 PointOnFan(Vector3 center, float fanAngle, float distance)
    {
        float rad = (180f - fanAngle) * (MathF.PI / 180f);
        return new(center.X + distance * MathF.Sin(rad), center.Y, center.Z + distance * MathF.Cos(rad));
    }

    /// <summary>Direction from the node to a position, in fan degrees</summary>
    public static float AngleTo(Vector3 nodePos, Vector3 position) =>
        Wrap(180f - MathF.Atan2(position.X - nodePos.X, position.Z - nodePos.Z) * (180f / MathF.PI));

    private static float Wrap(float angle) => (angle % 360f + 360f) % 360f;
}
