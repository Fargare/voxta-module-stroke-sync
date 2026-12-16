using Voxta.Abstractions.Registration;
using Voxta.Abstractions.Security;
using Voxta.Model.Shared.Forms;

namespace Voxta.Modules.StrokeSync.Configuration;

public class ModuleConfigurationProvider : ModuleConfigurationProviderBase, IModuleConfigurationProvider
{
    public const string OutputTest = "test";
    public const string OutputIntiface = "intiface";

    public const string LanguageAuto = "auto";

    public static string[] FieldsRequiringReload => [];

    public static readonly FormChoicesField Output = new()
    {
        Name = "Output",
        Label = "Device",
        Text = "Test mode moves nothing and writes each change to the Voxta log.",
        Choices =
        [
            new FormChoice("Intiface Central (The Handy and other strokers)", OutputIntiface),
            new FormChoice("Test mode (nothing moves)", OutputTest),
        ],
        DefaultValue = OutputIntiface,
        Required = true,
    };

    public static readonly FormChoicesField Language = new()
    {
        Name = "Language",
        Label = "Language",
        Text = "For the buttons and the meter. The conversation follows the character's language.",
        Choices =
        [
            new FormChoice("Automatic (the language of Windows)", LanguageAuto),
            new FormChoice("English", "en"),
            new FormChoice("Deutsch", "de"),
            new FormChoice("Español", "es"),
            new FormChoice("Français", "fr"),
            new FormChoice("日本語", "ja"),
            new FormChoice("한국어", "ko"),
            new FormChoice("Русский", "ru"),
            new FormChoice("简体中文", "zh"),
        ],
        DefaultValue = LanguageAuto,
        Required = true,
    };

    /// <summary>The language of the screen. The scenario knows the same ones.</summary>
    public static string ResolveLanguage(string setting, string systemLanguage)
    {
        var wanted = setting == LanguageAuto ? systemLanguage : setting;
        return Language.Choices!.Any(c => c.Value == wanted && wanted != LanguageAuto) ? wanted : "en";
    }

    public static readonly FormTextField IntifaceUrl = new()
    {
        Name = "IntifaceUrl",
        Label = "Intiface address",
        DefaultValue = "ws://127.0.0.1:12345",
        Required = true,
        Advanced = true,
    };

    public static readonly FormIntSliderField MaxSpeed = new()
    {
        Name = "MaxSpeed",
        Label = "Top speed",
        Text = "The fastest the device may move, in % of its length per second.",
        Min = 50,
        Max = 600,
        Step = 10,
        DefaultValue = 400,
    };

    public static readonly FormIntSliderField Speed = new()
    {
        Name = "Speed",
        Label = "Pace (%)",
        Text = "Makes every motion slower or faster. The top speed still applies.",
        Min = 30,
        Max = 150,
        Step = 5,
        DefaultValue = 100,
    };

    public static readonly FormIntSliderField Organic = new()
    {
        Name = "Organic",
        Label = "Natural variation (%)",
        Text = "0 repeats each stroke exactly.",
        Min = 0,
        Max = 100,
        Step = 5,
        DefaultValue = 60,
    };

    public static readonly FormIntSliderField IdleSeconds = new()
    {
        Name = "IdleSeconds",
        Label = "Stop after silence (seconds)",
        Text = "Stops the device when nothing happens in the chat for this long. 0 turns this off.",
        Min = 0,
        Max = 900,
        Step = 30,
        DefaultValue = 180,
    };

    // The scenario knows every step of the next three (SETTINGS in meter.js): change both together.

    public static readonly FormIntSliderField RecoverySeconds = new()
    {
        Name = "RecoverySeconds",
        Label = "Rest after a climax (seconds)",
        Text = "How long the device stays still when the meter reaches 100. ➖ ends the rest early.",
        Min = 10,
        Max = 600,
        Step = 10,
        DefaultValue = 60,
    };

    public static readonly FormIntSliderField ButtonStep = new()
    {
        Name = "ButtonStep",
        Label = "Meter buttons (points)",
        Text = "How much ➕ and ➖ change the meter. They climax at 100.",
        Min = 5,
        Max = 50,
        Step = 5,
        DefaultValue = 10,
    };

    public static readonly FormIntSliderField VoiceStrength = new()
    {
        Name = "VoiceStrength",
        Label = "Meter by what you say (%)",
        Text = "At 100, \"feels good\" adds 5, \"I'm close\" adds 15 and \"wait\" takes 10. 0 turns these off. Saying that you come always counts.",
        Min = 0,
        Max = 300,
        Step = 50,
        DefaultValue = 100,
    };

    /// <summary>To a step of the slider, whatever was typed.</summary>
    public static int Snap(FormIntSliderField field, int value)
    {
        var (min, max, step) = ((int)field.Min!, (int)field.Max!, (int)field.Step!);
        return Math.Clamp(min + (int)Math.Round((value - min) / (double)step) * step, min, max);
    }

    public Task<FormField[]> GetModuleConfigurationFieldsAsync(
        IAuthenticationContext auth,
        ISettingsSource settings,
        CancellationToken cancellationToken
    )
    {
        return Task.FromResult(FormBuilder.Build(
            FormTitleField.Create("Stroke Sync"),
            Output,
            Language,
            IntifaceUrl,
            MaxSpeed,
            Speed,
            Organic,
            IdleSeconds,
            ButtonStep,
            VoiceStrength,
            RecoverySeconds
        ));
    }
}
