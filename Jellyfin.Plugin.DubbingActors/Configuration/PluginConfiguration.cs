using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.DubbingActors.Configuration;

/// <summary>
/// The plugin's settings.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Gets or sets a value indicating whether the web client titles the voices "Voix françaises".
    /// </summary>
    public bool ShowSection { get; set; } = true;
}
