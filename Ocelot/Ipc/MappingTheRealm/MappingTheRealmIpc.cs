using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using System.Numerics;

namespace Ocelot.Ipc.MappingTheRealm;

public class MappingTheRealmIpc(IDalamudPluginInterface plugin) : IMappingTheRealmIpc
{
    private readonly ICallGateSubscriber<(uint TerritoryId, bool GroundReady, bool FlightReady, bool JumpsReady, bool IsBuilding, float Progress)> meshStatus =
        plugin.GetIpcSubscriber<(uint, bool, bool, bool, bool, float)>("MappingTheRealm.GetMeshStatus");

    private readonly ICallGateSubscriber<bool> isPathing = plugin.GetIpcSubscriber<bool>("MappingTheRealm.IsPathing");

    private readonly ICallGateSubscriber<bool> isPathingForCaller = plugin.GetIpcSubscriber<bool>("MappingTheRealm.IsPathingForCaller");

    private readonly ICallGateSubscriber<bool> isMoving = plugin.GetIpcSubscriber<bool>("MappingTheRealm.IsMoving");

    private readonly ICallGateSubscriber<bool> isPathfinding = plugin.GetIpcSubscriber<bool>("MappingTheRealm.IsPathfinding");

    private readonly ICallGateSubscriber<Vector3, float, float, Vector3?> nearestPointOnMesh =
        plugin.GetIpcSubscriber<Vector3, float, float, Vector3?>("MappingTheRealm.GetNearestPointOnMesh");

    private readonly ICallGateSubscriber<Vector3, bool, float, Vector3?> floor =
        plugin.GetIpcSubscriber<Vector3, bool, float, Vector3?>("MappingTheRealm.GetFloor");

    private readonly ICallGateSubscriber<Vector3, Vector3, bool, CancellationToken, Task<Vector3[]>> calculatePath =
        plugin.GetIpcSubscriber<Vector3, Vector3, bool, CancellationToken, Task<Vector3[]>>("MappingTheRealm.CalculatePath");

    private readonly ICallGateSubscriber<uint, Vector3, MovementOptions?, Task> pathTo =
        plugin.GetIpcSubscriber<uint, Vector3, MovementOptions?, Task>("MappingTheRealm.PathTo");

    private readonly ICallGateSubscriber<uint, Vector3, MovementOptions?, Task<(bool ReachedDestination, uint TerritoryId, Vector3 Position)>> pathToAllowPartial =
        plugin.GetIpcSubscriber<uint, Vector3, MovementOptions?, Task<(bool, uint, Vector3)>>("MappingTheRealm.PathToAllowPartial");

    private readonly ICallGateSubscriber<uint, Vector3, float, bool, MovementOptions?, Task> pathToArea =
        plugin.GetIpcSubscriber<uint, Vector3, float, bool, MovementOptions?, Task>("MappingTheRealm.PathToArea");

    private readonly ICallGateSubscriber<uint, Vector3, uint, float, MovementOptions?, Task> pathToInteractable =
        plugin.GetIpcSubscriber<uint, Vector3, uint, float, MovementOptions?, Task>("MappingTheRealm.PathToInteractable");

    private readonly ICallGateSubscriber<(bool UseMount, bool UseMountRoulette, uint MountId, bool UseFlight, bool UseSprint, uint MinMountDistance, uint MinRunDistance)> movementPolicy =
        plugin.GetIpcSubscriber<(bool, bool, uint, bool, bool, uint, uint)>("MappingTheRealm.GetMovementPolicy");

    private readonly ICallGateSubscriber<object> stop = plugin.GetIpcSubscriber<object>("MappingTheRealm.Stop");

    private readonly ICallGateSubscriber<Task> stopAsync = plugin.GetIpcSubscriber<Task>("MappingTheRealm.StopAsync");

    // Not ApiVersion: versions before 2.0 report 1 or higher too. StopAsync is new in 2.0.
    public bool IsAvailable => stopAsync.HasFunction;

    public bool IsMeshReady() => Ask(() => meshStatus.InvokeFunc().GroundReady);

    public bool IsPathing() => Ask(isPathing.InvokeFunc);

    public bool IsPathingForCaller() => Ask(isPathingForCaller.InvokeFunc);

    public bool IsMoving() => Ask(isMoving.InvokeFunc);

    public bool IsPathfinding() => Ask(isPathfinding.InvokeFunc);

    public Vector3? GetNearestPointOnMesh(Vector3 point, float horizontalRange, float verticalRange) =>
        Ask(() => nearestPointOnMesh.InvokeFunc(point, horizontalRange, verticalRange));

    public Vector3? GetFloor(Vector3 point, float radius) => Ask(() => floor.InvokeFunc(point, false, radius));

    public Task<Vector3[]> CalculatePath(Vector3 from, Vector3 to, CancellationToken token) =>
        calculatePath.InvokeFunc(from, to, false, token);

    public MappingTheRealmMovement GetMovement()
    {
        try
        {
            var policy = movementPolicy.InvokeFunc();
            return new(policy.UseMount, policy.UseMountRoulette ? 0 : policy.MountId);
        }
        catch
        {
            return MappingTheRealmMovement.Default;
        }
    }

    public Task PathTo(uint territory, Vector3 position, CancellationToken token, MovementOptions? options = null) =>
        Run(() => pathTo.InvokeFunc(territory, position, options), token);

    public Task PathToAllowPartial(uint territory, Vector3 position, CancellationToken token, MovementOptions? options = null) =>
        Run(() => pathToAllowPartial.InvokeFunc(territory, position, options), token);

    public Task PathToArea(uint territory, Vector3 center, float radius, bool includeHeight, CancellationToken token, MovementOptions? options = null) =>
        Run(() => pathToArea.InvokeFunc(territory, center, radius, includeHeight, options), token);

    public Task PathToInteractable(uint territory, Vector3 position, uint baseId, float range, CancellationToken token, MovementOptions? options = null) =>
        Run(() => pathToInteractable.InvokeFunc(territory, position, baseId, range, options), token);

    public void Stop()
    {
        // Some callers stop every tick, and MTR logs each stop it ignores.
        if (!IsPathingForCaller())
        {
            return;
        }

        try
        {
            stop.InvokeAction();
        }
        catch
        {
            // Emergency Stop calls this, so it must not throw when MTR is gone.
        }
    }

    private T? Ask<T>(Func<T> call)
    {
        if (!IsAvailable)
        {
            return default;
        }

        try
        {
            return call();
        }
        catch
        {
            return default;
        }
    }

    private async Task Run(Func<Task> start, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Task route = start();
        try
        {
            await route.WaitAsync(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Call Stop() here: one registered on the token never ran.
            Stop();
            throw;
        }
    }
}
