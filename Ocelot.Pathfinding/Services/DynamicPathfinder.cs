using Ocelot.Lifecycle;
using Ocelot.Services.Logger;
using Ocelot.Services.Pathfinding;

namespace Ocelot.Pathfinding.Services;

public class DynamicPathfinder(
    IEnumerable<IPathfindingProvider> providers,
    IPathfindingPriorityService priority,
    ILogger<DynamicPathfinder> logger
) : IPathfinder, IOnPreUpdate, IOnStart
{
    private string currentInternalName = "";

    private IPathfinder? current;


    public void OnStart()
    {
        PreUpdate();
    }

    public UpdateLimit UpdateLimit => new() { Mode = UpdateLimitMode.Milliseconds, Limit = 1000 };

    public void PreUpdate()
    {
        var order = priority.GetPriority().ToList();
        var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < order.Count; i++)
        {
            rank[order[i]] = i;
        }

        var bestMatch = providers
            .Where(p => p.IsAvailable())
            .OrderBy(p => rank.GetValueOrDefault(p.InternalName, int.MaxValue))
            .ThenBy(p => p.InternalName, StringComparer.Ordinal)
            .FirstOrDefault();

        if ((bestMatch?.InternalName ?? "") == currentInternalName)
        {
            return;
        }

        currentInternalName = bestMatch?.InternalName ?? "";
        current = bestMatch?.Create();

        logger.Info("Dynamic pathfinding service has been updated to {name}", currentInternalName);
    }

    public PathfindingState GetState()
    {
        return current?.GetState() ?? PathfindingState.Idle;
    }

    public void Stop()
    {
        current?.Stop();
    }
}
