using Microsoft.Extensions.DependencyInjection;
using Ocelot.Pathfinding.Services.MappingTheRealm;
using Ocelot.Services.Pathfinding;

namespace Ocelot.Pathfinding.Services;

public static class IServiceCollectionExtensions
{
    public static void LoadPathfinding(this IServiceCollection services)
    {
        services.AddTransient<MappingTheRealmPathfinder>();
        services.AddSingleton<IPathfindingProvider, MappingTheRealmPathfindingProvider>();

        services.AddSingleton<IPathfinder, DynamicPathfinder>();
        services.AddSingleton<IPathfindingPriorityService, PathfindingPriorityService>();
    }
}
