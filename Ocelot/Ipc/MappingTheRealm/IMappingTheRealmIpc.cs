using System.Numerics;

namespace Ocelot.Ipc.MappingTheRealm;

public interface IMappingTheRealmIpc
{
    bool IsAvailable { get; }

    bool IsMeshReady();

    bool IsPathing();

    bool IsPathingForCaller();

    bool IsMoving();

    bool IsPathfinding();

    Vector3? GetNearestPointOnMesh(Vector3 point, float horizontalRange, float verticalRange);

    Vector3? GetFloor(Vector3 point, float radius);

    Task<Vector3[]> CalculatePath(Vector3 from, Vector3 to, CancellationToken token);

    MappingTheRealmMovement GetMovement();

    Task PathTo(uint territory, Vector3 position, CancellationToken token, MovementOptions? options = null);

    Task PathToAllowPartial(uint territory, Vector3 position, CancellationToken token, MovementOptions? options = null);

    Task PathToArea(uint territory, Vector3 center, float radius, bool includeHeight, CancellationToken token, MovementOptions? options = null);

    Task PathToInteractable(uint territory, Vector3 position, uint baseId, float range, CancellationToken token, MovementOptions? options = null);

    void Stop();
}

public readonly record struct MappingTheRealmMovement(bool UseMount, uint MountId)
{
    public static readonly MappingTheRealmMovement Default = new(true, 0);
}

// Field names must match MappingTheRealm's MovementOptions; they are copied over by name.
public sealed record MovementOptions
{
    public static readonly MovementOptions OnFoot = new() { UseMount = false, UseAetherytes = false };

    public bool? StayInZone { get; init; }

    public bool? QueueIfBusy { get; init; }

    // MappingTheRealm's own defaults, or a player who changed one there gets no route.
    public bool? PreferCheapest { get; init; } = false;

    public bool? PreferFastest { get; init; } = false;

    public int? MinimumPaidTravelSavingsSeconds { get; init; } = 0;

    public bool? UseMount { get; init; } = true;

    public bool? UseMountRoulette { get; init; } = true;

    public uint? MountId { get; init; } = 1;

    public bool? UseFlight { get; init; } = true;

    public bool? UseJumps { get; init; } = true;

    public bool? UseSprint { get; init; } = true;

    public uint? MinMountDistance { get; init; } = 0;

    public uint? MinRunDistance { get; init; } = 30;

    // Also decides whether MappingTheRealm may use Return.
    public bool? UseAetherytes { get; init; } = true;

    public bool? UseAethernet { get; init; } = true;

    public bool? UseWarps { get; init; } = true;

    public bool? UseChocoboPorter { get; init; } = true;

    public bool? UseConnectionCheck { get; init; } = true;

    public int? MinimumGilReserve { get; init; } = 0;

    public uint[]? ExcludedAetheryteIds { get; init; } = [];
}
