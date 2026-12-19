using Ocelot.Ipc.MappingTheRealm;
using Ocelot.Services.Pathfinding;

namespace Ocelot.Pathfinding.Services.MappingTheRealm;

public class MappingTheRealmPathfinder(IMappingTheRealmIpc mtr) : IPathfinder
{
    public PathfindingState GetState()
    {
        if (!mtr.IsPathingForCaller())
        {
            return PathfindingState.Idle;
        }

        return mtr.IsPathfinding() ? PathfindingState.Pathfinding : PathfindingState.Moving;
    }

    public void Stop() => mtr.Stop();
}
