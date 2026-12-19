using Microsoft.Extensions.DependencyInjection;
using Ocelot.Ipc.MappingTheRealm;
using Ocelot.Services.Pathfinding;

namespace Ocelot.Pathfinding.Services.MappingTheRealm;

public class MappingTheRealmPathfindingProvider(IMappingTheRealmIpc mtr, IServiceProvider services) : IPathfindingProvider
{
    public const string Key = "MappingTheRealm";

    public string InternalName => Key;

    public string DisplayName => Key;

    public bool IsAvailable() => mtr.IsAvailable;

    public IPathfinder Create() => services.GetRequiredService<MappingTheRealmPathfinder>();
}
