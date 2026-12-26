using ChilledLeves.Utilities;
using Dalamud.Plugin.Ipc.Exceptions;
using ECommons.EzIpcManager;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using MeshStatus = (uint TerritoryId, bool GroundReady, bool FlightReady, bool JumpsReady, bool IsBuilding, float Progress);
using Address = (int Id, string Name, uint TerritoryId, System.Numerics.Vector3 Position, int? Ward);
using MovementPolicy = (bool UseMount, bool UseMountRoulette, uint MountId, bool UseFlight, bool UseSprint, uint MinMountDistance, uint MinRunDistance);
using Mender = (uint BaseId, string Name, uint TerritoryId, System.Numerics.Vector3 Position);
using PartialPathResult = (bool ReachedDestination, uint TerritoryId, System.Numerics.Vector3 Position);

namespace ChilledLeves.IPC;

/// <summary>
/// Per-request travel settings. Anything left null isn't specified by us.
/// </summary>
/// <remarks>
/// Dalamud copies this across to MappingTheRealm by property name, so the names and types have to match theirs.
/// </remarks>
public sealed record MovementOptions
{
    public string? Profile { get; init; }
    public bool? PreferCheapest { get; init; }
    public bool? PreferFastest { get; init; }
    public int? MinimumPaidTravelSavingsSeconds { get; init; }
    public bool? UseMount { get; init; }
    public bool? UseMountRoulette { get; init; }
    public uint? MountId { get; init; }
    public bool? UseFlight { get; init; }
    public bool? UseSprint { get; init; }
    public uint? MinMountDistance { get; init; }
    public uint? MinRunDistance { get; init; }
    public bool? UseAetherytes { get; init; }
    public bool? UseAethernet { get; init; }
    public bool? UseWarps { get; init; }
    public bool? UseChocoboPorter { get; init; }
    public bool? UseConnectionCheck { get; init; }
    public int? MinimumGilReserve { get; init; }
    public uint[]? ExcludedAetheryteIds { get; init; }
}

public sealed class MappingTheRealmIPC
{
    public const string Name = "MappingTheRealm";
    public bool Installed => Utils.HasPlugin(Name);

    public MappingTheRealmIPC() => EzIPC.Init(this, Name);

    // No SafeWrapper on purpose: it would turn a failed call into a null Task, and awaiting that hides the real error.

    // Status
    [EzIPC] public readonly Func<int> ApiVersion;
    [EzIPC] public readonly Func<bool> IsReady;
    [EzIPC] public readonly Func<bool> IsPathing;
    [EzIPC] public readonly Func<bool> IsPathingForCaller;
    [EzIPC] public readonly Func<bool> IsMoving;
    [EzIPC] public readonly Func<bool> IsPathfinding;
    [EzIPC] public readonly Func<MeshStatus> GetMeshStatus;
    [EzIPC] public readonly Func<string> GetNavigationStatus;
    [EzIPC] public readonly Func<bool> CanFly;

    // Lookups
    [EzIPC] public readonly Func<Vector3, bool?> IsLandable;
    [EzIPC] public readonly Func<Vector3?> GetMapFlagPosition;
    [EzIPC] public readonly Func<Address[]> GetAddresses;
    [EzIPC] public readonly Func<uint, uint[]> GetFishingWaterBodies;

    // Everything below is called through the methods further down, which add cancelling, the version check and default values
#pragma warning disable CS0649 // EzIPC assigns these
    [EzIPC("GetMovementPolicy")] private readonly Func<MovementPolicy> MovementPolicyIpc;
    [EzIPC("GetProfiles")] private readonly Func<string[]> ProfilesIpc;
    [EzIPC("GetNearestPointOnMesh")] private readonly Func<Vector3, float, float, Vector3?> NearestPointOnMeshIpc;
    [EzIPC("GetFloor")] private readonly Func<Vector3, bool, float, Vector3?> FloorIpc;
    [EzIPC("Stop")] private readonly Action StopIpc;

    [EzIPC] private readonly Func<Vector3, Vector3, bool, CancellationToken, Task<Vector3[]>> CalculatePath;
    [EzIPC] private readonly Func<Vector3, Vector3, bool, CancellationToken, Task<float?>> GetPathDistance;
    [EzIPC] private readonly Func<Vector3, bool, Task> MoveTo;
    [EzIPC] private readonly Func<Vector3[], bool, Task> MoveAlongPath;

    [EzIPC] private readonly Func<uint, MovementOptions?, Task> PathToTerritory;
    [EzIPC] private readonly Func<uint, Vector3, MovementOptions?, Task> PathTo;
    [EzIPC] private readonly Func<uint, Vector3, MovementOptions?, Task<PartialPathResult>> PathToAllowPartial;
    [EzIPC] private readonly Func<uint, Vector3, float, bool, MovementOptions?, Task> PathToArea;
    [EzIPC] private readonly Func<Task> PathToMapFlag;
    [EzIPC] private readonly Func<uint, Task> VisitWorld;
    [EzIPC] private readonly Func<uint, Vector3, CancellationToken, MovementOptions?, Task<bool>> CanReach;
    [EzIPC] private readonly Func<(uint TerritoryId, Vector3 Position)[], CancellationToken, Task<int>> FindClosestDestination;
    [EzIPC] private readonly Func<uint, Vector3, CancellationToken, Task<string>> SimulateRoute;

    [EzIPC] private readonly Func<uint, Vector3, uint, float, MovementOptions?, Task> PathToInteractable;
    [EzIPC] private readonly Func<uint, uint, float, MovementOptions?, Task> PathToInteractableById;
    [EzIPC] private readonly Func<uint, Vector3, uint[], MovementOptions?, Task> PathToAnyInteractable;
    [EzIPC] private readonly Func<uint[], MovementOptions?, Task> PathToNearestInteractable;
    [EzIPC] private readonly Func<uint, MovementOptions?, Task> PathToEnpc;
    [EzIPC] private readonly Func<uint[], MovementOptions?, Task> PathToNearestEnpc;
    [EzIPC] private readonly Func<uint[], MovementOptions?, Task> PathToNearestEobj;
    [EzIPC] private readonly Func<CancellationToken, Task<Mender[]>> GetMenders;
    [EzIPC] private readonly Func<MovementOptions?, Task> PathToNearestMender;

    [EzIPC] private readonly Func<int, Task> PathToAddress;
    [EzIPC] private readonly Func<uint, Vector3, int, MovementOptions?, Task> PathToHousing;
    [EzIPC] private readonly Func<uint, int, int, MovementOptions?, Task> PathToHousingPlot;
    [EzIPC] private readonly Func<uint, Vector3, uint, int, MovementOptions?, Task> PathToHousingInteractable;

    [EzIPC] private readonly Func<Task<int>> BuildFishingSpots;
    [EzIPC] private readonly Func<uint, uint, Task> TravelToFishingWaterBody;

    [EzIPC] private readonly Func<uint, Task<Dictionary<uint, string>>> GetLandmarks;
    [EzIPC] private readonly Func<uint, uint, Task<(Vector3 Center, Vector3 Size, float Yaw, bool Cylinder)[]>> GetLandmarkAreas;
    [EzIPC] private readonly Func<uint, Vector3, Task<uint[]>> LandmarksAt;
    [EzIPC] private readonly Func<uint, uint, Task> TravelToLandmark;
    [EzIPC] private readonly Func<uint, Task<byte[]>> GetUndiscoveredRegions;
    [EzIPC] private readonly Func<uint, byte, Task> ExploreRegion;

    [EzIPC] private readonly Func<uint, Vector2[], float, byte, float, Task<string>> AddAvoidanceArea;
    [EzIPC] private readonly Func<string, Task<bool>> RemoveAvoidanceArea;
#pragma warning restore CS0649

    /// <summary>True when MappingTheRealm is loaded and answering.</summary>
    public bool IsAvailable
    {
        get
        {
            try { return ApiVersion() >= 1; }
            catch (IpcNotReadyError) { return false; }
        }
    }

    public MovementPolicy GetMovementPolicy()
    {
        RequireVersion();
        return MovementPolicyIpc();
    }

    public string[] GetProfiles()
    {
        RequireVersion();
        return ProfilesIpc();
    }

    // Mesh queries
    public Vector3? GetNearestPointOnMesh(Vector3 point, float horizontalRange = 5, float verticalRange = 5) =>
        NearestPointOnMeshIpc(point, horizontalRange, verticalRange);

    public Vector3? GetFloor(Vector3 point, bool allowUnreachable = false, float radius = 5) =>
        FloorIpc(point, allowUnreachable, radius);

    public Task<Vector3[]> CalculatePathAsync(Vector3 from, Vector3 to, bool fly, CancellationToken token = default) =>
        CalculatePath(from, to, fly, token);

    public Task<float?> GetPathDistanceAsync(Vector3 from, Vector3 to, bool fly, CancellationToken token = default) =>
        GetPathDistance(from, to, fly, token);

    // Movement inside the current zone
    public Task MoveToAsync(Vector3 point, bool fly, CancellationToken token = default) =>
        RunRouteAsync(() => MoveTo(point, fly), token);

    public Task MoveAlongPathAsync(Vector3[] points, bool fly, CancellationToken token = default) =>
        RunRouteAsync(() => MoveAlongPath(points, fly), token);

    // Travel to anywhere
    public Task PathToTerritoryAsync(uint territory, CancellationToken token, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathToTerritory(territory, movementOptions), token);

    public Task PathToAsync(uint territory, Vector3 position, CancellationToken token, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathTo(territory, position, movementOptions), token);

    public async Task<PartialPathResult> PathToAllowPartialAsync(uint territory, Vector3 position, CancellationToken token, MovementOptions? movementOptions = null)
    {
        token.ThrowIfCancellationRequested();
        RequireVersion();
        var route = PathToAllowPartial(territory, position, movementOptions);
        var wait = route.WaitAsync(token);
        using var cancellation = token.Register(Stop);
        return await wait;
    }

    public Task PathToAreaAsync(uint territory, Vector3 center, float radius, bool includeHeight, CancellationToken token, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathToArea(territory, center, radius, includeHeight, movementOptions), token);

    public Task PathToMapFlagAsync(CancellationToken token = default) =>
        RunRouteAsync(() => PathToMapFlag(), token);

    public Task VisitWorldAsync(uint worldId, CancellationToken token) =>
        RunRouteAsync(() => VisitWorld(worldId), token);

    public Task<bool> CanReachAsync(uint territory, Vector3 position, CancellationToken token, MovementOptions? movementOptions = null)
    {
        token.ThrowIfCancellationRequested();
        RequireVersion();
        return CanReach(territory, position, token, movementOptions).WaitAsync(token);
    }

    public Task<int> FindClosestDestinationAsync((uint TerritoryId, Vector3 Position)[] destinations, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        RequireVersion();
        return FindClosestDestination(destinations, token).WaitAsync(token);
    }

    public Task<string> SimulateRouteAsync(uint territory, Vector3 point, CancellationToken token = default)
    {
        RequireVersion();
        return SimulateRoute(territory, point, token);
    }

    // Travel to NPCs / objects
    public Task PathToInteractableAsync(uint territory, Vector3 position, uint baseId, CancellationToken token, float range = 0, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathToInteractable(territory, position, baseId, range, movementOptions), token);

    public Task PathToInteractableAsync(uint territory, uint baseId, CancellationToken token, float range = 0, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathToInteractableById(territory, baseId, range, movementOptions), token);

    public Task PathToAnyInteractableAsync(uint territory, Vector3 position, uint[] baseIds, CancellationToken token, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathToAnyInteractable(territory, position, baseIds, movementOptions), token);

    public Task PathToNearestInteractableAsync(uint[] ids, CancellationToken token = default, MovementOptions? options = null) =>
        RunRouteAsync(() => PathToNearestInteractable(ids, options), token);

    public Task PathToEnpcAsync(uint enpcId, CancellationToken token, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathToEnpc(enpcId, movementOptions), token);

    public Task PathToNearestEnpcAsync(uint[] ids, CancellationToken token = default, MovementOptions? options = null) =>
        RunRouteAsync(() => PathToNearestEnpc(ids, options), token);

    public Task PathToNearestEobjAsync(uint[] eobjIds, CancellationToken token, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathToNearestEobj(eobjIds, movementOptions), token);

    public Task<Mender[]> GetMendersAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        RequireVersion();
        return GetMenders(token).WaitAsync(token);
    }

    public Task PathToNearestMenderAsync(CancellationToken token, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathToNearestMender(movementOptions), token);

    // Housing / saved addresses
    public Task PathToAddressAsync(int id, CancellationToken token = default) =>
        RunRouteAsync(() => PathToAddress(id), token);

    public Task PathToHousingAsync(uint territory, Vector3 position, int ward, CancellationToken token, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathToHousing(territory, position, ward, movementOptions), token);

    public Task PathToHousingPlotAsync(uint territory, int ward, int plot, CancellationToken token, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathToHousingPlot(territory, ward, plot, movementOptions), token);

    public Task PathToHousingInteractableAsync(uint territory, Vector3 position, uint baseId, int ward, CancellationToken token, MovementOptions? movementOptions = null) =>
        RunRouteAsync(() => PathToHousingInteractable(territory, position, baseId, ward, movementOptions), token);

    // Fishing
    public Task<int> BuildFishingSpotsAsync() => BuildFishingSpots();

    public Task TravelToFishingWaterBodyAsync(uint territory, uint waterBody, CancellationToken token = default) =>
        RunRouteAsync(() => TravelToFishingWaterBody(territory, waterBody), token);

    // Landmarks / map exploration
    public Task<Dictionary<uint, string>> GetLandmarksAsync(uint territory)
    {
        RequireVersion();
        return GetLandmarks(territory);
    }

    public Task<(Vector3 Center, Vector3 Size, float Yaw, bool Cylinder)[]> GetLandmarkAreasAsync(uint territory, uint place)
    {
        RequireVersion();
        return GetLandmarkAreas(territory, place);
    }

    public Task<uint[]> LandmarksAtAsync(uint territory, Vector3 point)
    {
        RequireVersion();
        return LandmarksAt(territory, point);
    }

    public Task TravelToLandmarkAsync(uint territory, uint place, CancellationToken token = default) =>
        RunRouteAsync(() => TravelToLandmark(territory, place), token);

    public Task<byte[]> GetUndiscoveredRegionsAsync(uint territoryId, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        RequireVersion();
        return GetUndiscoveredRegions(territoryId).WaitAsync(token);
    }

    public Task ExploreRegionAsync(uint territoryId, byte region, CancellationToken token) =>
        RunRouteAsync(() => ExploreRegion(territoryId, region), token);

    // Avoidance areas
    public Task<string> AddAvoidanceAreaAsync(uint territory, Vector2[] points, float radius, byte modes = 3, float penalty = 0)
    {
        RequireVersion();
        return AddAvoidanceArea(territory, points, radius, modes, penalty);
    }

    public Task<bool> RemoveAvoidanceAreaAsync(string id)
    {
        RequireVersion();
        return RemoveAvoidanceArea(id);
    }

    public void Stop()
    {
        try { StopIpc(); }
        catch (IpcNotReadyError) { }
    }

    // Finishes when the route does. Cancelling the token also stops the character.
    private async Task RunRouteAsync(Func<Task> start, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        RequireVersion();
        var wait = start().WaitAsync(token);
        // Has to come after WaitAsync. The other way around, cancelling ends the await first and Stop never runs.
        using var cancellation = token.Register(Stop);
        await wait;
    }

    private void RequireVersion()
    {
        if (ApiVersion() < 1)
            throw new InvalidOperationException("This call requires MappingTheRealm IPC version 1 or later.");
    }
}
