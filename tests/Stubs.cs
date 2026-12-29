// Just enough of Dalamud to test the settings without the game.
namespace Dalamud.Configuration
{
    public interface IPluginConfiguration { int Version { get; set; } }
}

namespace Proggies
{
    public static class Plugin
    {
        public static readonly Saver PluginInterface = new();
        public sealed class Saver { public void SavePluginConfig(object config) { } }
    }
}
