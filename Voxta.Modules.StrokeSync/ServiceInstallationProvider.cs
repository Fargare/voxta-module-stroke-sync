using Voxta.Abstractions.Exporting.Import;
using Voxta.Abstractions.Model;
using Voxta.Abstractions.Registration;
using Voxta.Abstractions.Security;
using Voxta.Common.Reporting;

namespace Voxta.Modules.StrokeSync;

/// <summary>
/// Puts the scenarios in the account's library, when it installs the module and when the module updates. Voxta writes
/// what is missing or has another version, and keeps a scenario that the user edited.
/// </summary>
public class ServiceInstallationProvider(IAppResourceDeployer deployer) : IServiceInstallationProvider
{
    // A package, not DeployScenarioAsync: that one refuses scenarios made for Voxta's own chat page.
    public static readonly string[] Packages = ["StrokerPlay.voxpak", "StrokerPlayHandMouth.voxpak"];

    public async Task ConfigureModuleAsync(
        IAuthenticationContext auth,
        Module module,
        IDeferredReporter reporter,
        CancellationToken cancellationToken)
    {
        foreach (var name in Packages)
        {
            await using var package = typeof(ServiceInstallationProvider).Assembly.GetManifestResourceStream(name)
                                      ?? throw new InvalidOperationException($"{name} is missing from the module");
            var result = await deployer.DeployPackageAsync(auth.UserId, package, cancellationToken);
            reporter.Info($"{name}: {result}");
        }
    }

    public Task InstallSharedResourcesAsync(
        IAuthenticationContext auth,
        ISettingsSource settings,
        IDeferredReporter reporter,
        CancellationToken cancellationToken) => Task.CompletedTask;
}
