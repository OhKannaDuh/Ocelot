namespace Ocelot.Services.Pathfinding;

public interface IPathfinder
{
    PathfindingState GetState();

    void Stop();
}

public enum PathfindingState
{
    Idle,

    Pathfinding,

    Moving,
}
