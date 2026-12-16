using Microsoft.Extensions.Logging;
using Voxta.Abstractions.Services;
using Voxta.Abstractions.Services.ChatAugmentations;
using Voxta.Model.Shared.Forms;
using Voxta.Model.WebsocketMessages.ServerMessages;
using Voxta.Modules.StrokeSync.Configuration;
using Voxta.Modules.StrokeSync.Devices;
using Voxta.Modules.StrokeSync.Motion;

namespace Voxta.Modules.StrokeSync.ChatAugmentations;

public class StrokeSyncService(
    ILogger<StrokeSyncService> logger,
    ILoggerFactory loggerFactory,
    DeviceOwner owner
) : ServiceBase(logger), IChatAugmentationsService
{
    public Task<AugmentationPlanItem[]> PlanAsync(IChatAugmentationPlanContext context, CancellationToken cancellationToken)
    {
        var settings = ModuleConfiguration;
        var options = new EngineOptions
        {
            MaxSpeed = settings.GetRequired(ModuleConfigurationProvider.MaxSpeed),
            Speed = settings.GetRequired(ModuleConfigurationProvider.Speed) / 100.0,
            Organic = settings.GetRequired(ModuleConfigurationProvider.Organic) / 100.0,
            IdleSeconds = settings.GetRequired(ModuleConfigurationProvider.IdleSeconds),
        };
        var useIntiface = settings.GetRequired(ModuleConfigurationProvider.Output) == ModuleConfigurationProvider.OutputIntiface;
        var scenario = new ScenarioSettings(
            ModuleConfigurationProvider.ResolveLanguage(
                settings.GetRequired(ModuleConfigurationProvider.Language), SystemLanguage.Current),
            Number(ModuleConfigurationProvider.RecoverySeconds),
            Number(ModuleConfigurationProvider.ButtonStep),
            Number(ModuleConfigurationProvider.VoiceStrength));
        var url = settings.GetRequired(ModuleConfigurationProvider.IntifaceUrl);

        int Number(FormIntSliderField field) => ModuleConfigurationProvider.Snap(field, settings.GetRequired(field));

        return Task.FromResult<AugmentationPlanItem[]>(
        [
            VoxtaModule.Augmentation.Plan(AugmentationActivation.OptIn, session =>
            {
                var log = loggerFactory.CreateLogger<StrokeSyncInstance>();
                return new StrokeSyncInstance(session, owner, CreatePlayer, scenario, log);

                StrokePlayer CreatePlayer()
                {
                    IStrokeOutput output = useIntiface
                        ? new IntifaceOutput(new Uri(url), log, message => session.Notify(ServerNotificationLevel.Warning, message))
                        : new DryOutput(log);
                    return new StrokePlayer(Pattern.LoadEmbedded(), options, output, log);
                }
            }),
        ]);
    }
}
