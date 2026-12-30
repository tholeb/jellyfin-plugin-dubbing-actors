using System;
using System.IO;
using Jellyfin.Plugin.DubbingActors.Sync;
using Jellyfin.Plugin.DubbingActors.Voices;
using Jellyfin.Plugin.DubbingActors.Web;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Jellyfin.Plugin.DubbingActors;

/// <summary>
/// Adds the plugin's services to the server.
/// </summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.TryAddSingleton(TimeProvider.System);
        serviceCollection.AddSingleton(services => new VoiceCache(
            Path.Combine(services.GetRequiredService<IApplicationPaths>().CachePath, "dubbing-actors.json"),
            services.GetRequiredService<TimeProvider>()));
        serviceCollection.AddSingleton<VoiceSource>();
        serviceCollection.AddSingleton<WaitingItems>();
        serviceCollection.AddSingleton<MediaReport>();
        serviceCollection.AddSingleton<VoiceSync>();
        serviceCollection.AddSingleton<VoiceSyncWorker>();
        serviceCollection.AddHostedService(services => services.GetRequiredService<VoiceSyncWorker>());
        serviceCollection.AddSingleton<IStartupFilter>(new SectionInjector(() => Plugin.Instance?.Configuration.ShowSection ?? true));
    }
}
