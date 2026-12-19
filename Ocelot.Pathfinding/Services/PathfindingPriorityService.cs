using Ocelot.Pathfinding.Services.MappingTheRealm;

namespace Ocelot.Pathfinding.Services;

public interface IPathfindingPriorityService
{
    IEnumerable<string> GetPriority();
}

public class PathfindingPriorityService : IPathfindingPriorityService
{
    public IEnumerable<string> GetPriority()
    {
        return
        [
            MappingTheRealmPathfindingProvider.Key,
        ];
    }
}
