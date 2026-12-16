namespace Voxta.Modules.StrokeSync.ChatAugmentations;

/// <summary>
/// The settings that the scenario works with. A module cannot write chat variables, so each travels as a flag: a name
/// and its value.
/// </summary>
public sealed record ScenarioSettings(string Language, int RecoverySeconds, int ButtonStep, int VoiceStrength)
{
    public (string Prefix, string Value)[] Flags { get; } =
    [
        ("toy_ui_", Language),
        ("toy_rest_", RecoverySeconds.ToString()),
        ("toy_step_", ButtonStep.ToString()),
        ("toy_voice_", VoiceStrength.ToString()),
    ];
}
