using Microsoft.Extensions.DependencyInjection;
using Voxta.Abstractions.Modules;
using Voxta.Abstractions.Registration;
using Voxta.Modules.StrokeSync.ChatAugmentations;
using Voxta.Modules.StrokeSync.Configuration;

namespace Voxta.Modules.StrokeSync;

public class VoxtaModule : IVoxtaModule
{
    /// <summary>Unique across every module Voxta loads.</summary>
    public const string ServiceName = "StrokeSync";

    public const string AugmentationKey = "stroke_sync";

    public static readonly AugmentationKeyDescriptor Augmentation = new(
        AugmentationKey,
        "Stroke Sync",
        "Moves a stroker in step with the chat. Use it with one of the Stroker Play with Intiface scenarios, which come with it."
    );

    public void Configure(IVoxtaModuleBuilder builder)
    {
        builder.Register(new()
        {
            ServiceName = ServiceName,
            Label = "Stroke Sync",
            Version = ModuleInfo.Version,
            // The defaults work as they are, so it can be added without the settings page.
            Flags = [ModuleFlag.Experimental, ModuleFlag.SupportsExplicitContent, ModuleFlag.InstallsWithoutSettings],
            Supports = new()
            {
                ChatAugmentations = new(ServiceDefinitionCategoryScore.Medium),
            },
            Pricing = ServiceDefinitionPricing.Free,
            Hosting = ServiceDefinitionHosting.Builtin,
            Notes = "Moves a stroker (The Handy and other Intiface stroke devices) in step with the chat. "
                    + "Needs Intiface Central. Comes with two Stroker Play with Intiface scenarios, in 8 languages.",
            Augmentations = [Augmentation],
            Logo = ModuleLogo.EmbeddedResource(typeof(VoxtaModule), "Assets.logo.svg"),
            ModuleInstallationProviderType = typeof(ServiceInstallationProvider),
            ModuleConfigurationProviderType = typeof(ModuleConfigurationProvider),
            ModuleConfigurationFieldsRequiringReload = ModuleConfigurationProvider.FieldsRequiringReload,
        });

        builder.Services.AddSingleton<DeviceOwner>();
        builder.AddChatAugmentationsService<StrokeSyncService>(ServiceName);
    }
}
