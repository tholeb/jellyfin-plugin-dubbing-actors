using System;
using System.Collections.Generic;
using Jellyfin.Plugin.DubbingActors.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.DubbingActors;

/// <summary>
/// The plugin's identity, settings and settings page.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Plugin"/> class.
    /// </summary>
    /// <param name="applicationPaths">The server's folders.</param>
    /// <param name="xmlSerializer">Reads and writes the settings.</param>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    /// <summary>
    /// Gets the running plugin, which Jellyfin creates outside dependency injection.
    /// </summary>
    public static Plugin? Instance { get; private set; }

    /// <inheritdoc />
    public override string Name => "Dubbing Actors";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse("370603f2-1a41-4560-a299-17d4726cd55b");

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages()
        => [new PluginPageInfo { Name = Name, EmbeddedResourcePath = $"{GetType().Namespace}.Web.configPage.html" }];
}
