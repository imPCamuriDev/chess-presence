using System.Reflection;

namespace ChessPresence;

internal static class BuildConfig
{
    internal static string ApplicationId => typeof(BuildConfig).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "DiscordApplicationId").Value!;
}
