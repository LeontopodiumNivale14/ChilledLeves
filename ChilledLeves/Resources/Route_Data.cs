using ChilledLeves.Enums;
using ECommons.ExcelServices;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ChilledLeves.Resources
{
    // Same layout as Gather & Chill: a route only lists which nodes it visits,
    // and the nodes themselves live in one file per territory that every leve in the zone shares.

    public class GatheringRoute
    {
        public uint LeveId { get; set; }
        public uint TerritoryId { get; set; }
        public uint AetheryteId { get; set; }
        public string ZoneName { get; set; }
        public ExpansionIds ExpansionId { get; set; }
        public Job GatheringJob { get; set; }
        /// <summary>
        /// Ordered list of the nodeIds this leve visits.<br></br>
        /// The actual node data lives in the territory file (see TerritoryNodes)
        /// </summary>
        public List<uint> NodeIds { get; set; } = new();
        public int GroupCount { get; set; } = 1;
        /// <summary>
        /// Which group each node is in, for this route only (nodeId -> group). Lower groups get visited first.<br></br>
        /// Use RouteLoader.GetGroup / SetGroup rather than reading this directly.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<uint, int>? NodeGroups { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Author { get; set; }
        public bool FlyingNeeded { get; set; } = false;

        /// <summary>
        /// Legacy: route files used to carry their own copy of every node. Only filled while loading one of those,
        /// RouteLoader moves it into the territory right after, and it's never written again.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<LegacyNode>? NodeInfo { get; set; }
    }

    /// <summary>
    /// One file per territory. Shared by every route in that zone.
    /// </summary>
    public class TerritoryNodes
    {
        public uint TerritoryId { get; set; }
        /// <summary>
        /// Just so the file is readable by humans
        /// </summary>
        public string ZoneName { get; set; } = string.Empty;
        /// <summary>
        /// Only used to pick the folder when saving
        /// </summary>
        public ExpansionIds ExpansionId { get; set; } = ExpansionIds.Unk;
        public List<GatheringNode> Nodes { get; set; } = new();

        private Dictionary<uint, GatheringNode>? _index;

        [JsonIgnore]
        public Dictionary<uint, GatheringNode> Index => _index ??= BuildIndex();

        private Dictionary<uint, GatheringNode> BuildIndex()
        {
            var index = new Dictionary<uint, GatheringNode>();
            foreach (var node in Nodes)
                index.TryAdd(node.NodeId, node); // first one wins if a file has duplicates
            return index;
        }

        public GatheringNode GetOrAdd(uint nodeId)
        {
            if (Index.TryGetValue(nodeId, out var existing))
                return existing;

            var node = new GatheringNode { NodeId = nodeId };
            Nodes.Add(node);
            Index[nodeId] = node;
            return node;
        }
    }

    public class GatheringNode
    {
        public uint NodeId { get; set; }
        public List<NodeLocation> Locations { get; set; } = new();
        // There are some nodes that just... exist in the object scanner but don't ACTUALLY exist.
        // So using this to add as a blacklist -> Ignore re-adding
        public List<NodeLocation> BlacklistNode { get; set; } = new();
    }

    public class NodeLocation
    {
        public Vector3 Position { get; set; }
        public bool RequiresFlying { get; set; } = false;
        public FanInfo Flight_FanInfo { get; set; } = new();
        public FanInfo Gathering_FanInfo { get; set; } = new();
        // Bool to choose whether we're doing fan position finder
        public bool UseSpecificWalkingSpots { get; set; } = false;
        public List<Vector3> WalkablePositions { get; set; } = new();
    }

    public class FanInfo
    {
        public float Fan_StartAngle { get; set; } = 0.0f;
        public float Fan_EndAngle { get; set; } = 0.0f;
        public float Fan_DistanceMin { get; set; } = 1.0f;
        public float Fan_DistanceMax { get; set; } = 3.0f;
        public float Fan_Height { get; set; } = 0.0f;
    }

    /// <summary>
    /// One spot a route can gather at: the node id, and one of the places it's been recorded.
    /// </summary>
    public sealed record RouteNode(uint BaseId, NodeLocation Location)
    {
        public Vector3 Position => Location.Position;
        public bool RequiresFlying => Location.RequiresFlying;
        public FanInfo Gathering_FanInfo => Location.Gathering_FanInfo;
        public FanInfo Flight_FanInfo => Location.Flight_FanInfo;
    }

    /// <summary>
    /// A node the way old route files stored it.
    /// </summary>
    public class LegacyNode
    {
        public uint BaseId { get; set; }
        public Vector3 Position { get; set; }
        public FanInfo Gathering_FanInfo { get; set; } = new();
        public FanInfo Flight_FanInfo { get; set; } = new();
        public bool RequiresFlying { get; set; } = false;
    }
}
