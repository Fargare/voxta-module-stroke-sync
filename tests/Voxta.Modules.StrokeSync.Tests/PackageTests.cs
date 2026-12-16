using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Voxta.Abstractions.Exporting.Import;
using Voxta.Abstractions.Model;
using Voxta.Abstractions.Security;
using Voxta.Common.Reporting;
using Voxta.Model.Serialization;
using Voxta.Model.Shared;
using Voxta.Modules.StrokeSync.Configuration;
using Voxta.Modules.StrokeSync.Motion;
using Xunit;

namespace Voxta.Modules.StrokeSync.Tests;

public class PackageTests
{
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "Voxta.Modules.StrokeSync.slnx")))
            dir = Path.GetDirectoryName(dir)!;
        return dir;
    }

    public class Proxy : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> Handler = null!;

        protected override object? Invoke(MethodInfo? method, object?[]? args) => Handler(method!, args!);

        public static T Create<T>(Func<MethodInfo, object?[], object?> handler) where T : class
        {
            var proxy = DispatchProxy.Create<T, Proxy>();
            ((Proxy)(object)proxy).Handler = handler;
            return proxy;
        }
    }

    [Fact]
    public async Task InstallingDeploysThePackagesForThatAccount()
    {
        var user = Guid.NewGuid();
        var deployed = 0;
        var deployer = Proxy.Create<IAppResourceDeployer>((method, args) =>
        {
            Assert.Equal("DeployPackageAsync", method.Name);
            Assert.Equal(user, args[0]);
            var head = new byte[6];
            ((Stream)args[1]!).ReadExactly(head);
            Assert.Equal("VOXPAK"u8.ToArray(), head);
            deployed++;
            return Task.FromResult(AppResourceDeployment.Created);
        });
        var auth = Proxy.Create<IAuthenticationContext>((_, _) => user);
        var reporter = Proxy.Create<IDeferredReporter>((_, _) => null);

        await new ServiceInstallationProvider(deployer).ConfigureModuleAsync(auth, null!, reporter, default);

        Assert.Equal(2, deployed);
    }

    [Theory]
    [InlineData("auto", "ja", "ja")]
    [InlineData("auto", "en", "en")]
    [InlineData("auto", "fr", "fr")]
    [InlineData("auto", "pt", "en")]
    [InlineData("en", "ja", "en")]
    [InlineData("ja", "en", "ja")]
    [InlineData("xx", "ja", "en")]
    public void TheScreenLanguageComesFromTheSettingThenWindows(string setting, string system, string expected)
    {
        Assert.Equal(expected, ModuleConfigurationProvider.ResolveLanguage(setting, system));
        Assert.Equal(2, SystemLanguage.Current.Length);
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(60, 50)]
    [InlineData(80, 100)]
    [InlineData(999, 300)]
    public void ASettingLandsOnAStepTheScenarioKnows(int typed, int expected) =>
        Assert.Equal(expected, ModuleConfigurationProvider.Snap(ModuleConfigurationProvider.VoiceStrength, typed));

    [Fact]
    public void ANewInstallUsesIntiface() =>
        Assert.Equal(ModuleConfigurationProvider.OutputIntiface, ModuleConfigurationProvider.Output.DefaultValue);

    [Fact]
    public void TheScenarioHasTheSameStepsAsTheSliders()
    {
        var script = File.ReadAllText(Path.Combine(Root, "scenario", "scripts", "meter.js"));
        foreach (var (name, f) in new[]
                 {
                     ("toy_rest_", ModuleConfigurationProvider.RecoverySeconds),
                     ("toy_step_", ModuleConfigurationProvider.ButtonStep),
                     ("toy_voice_", ModuleConfigurationProvider.VoiceStrength),
                 })
            Assert.Contains($"{name}: {{ from: {f.Min}, to: {f.Max}, by: {f.Step}, or: {f.DefaultValue} }}", script);
    }

    [Theory]
    [InlineData("StrokerPlay")]
    [InlineData("StrokerPlayHandMouth")]
    public void TheScenarioHasEveryLanguageOfTheSettings(string name)
    {
        var json = File.ReadAllText(Path.Combine(Root, "scenario", "out", name + ".json"));
        var buttons = JsonNode.Parse(json)!["Events"]!.AsArray().Select(e => e!["Description"]!.ToString()).ToArray();
        Assert.Equal(Directory.GetFiles(Path.Combine(Root, "scenario", "lang")).Length, ModuleConfigurationProvider.Language.Choices!.Length - 1);
        foreach (var choice in ModuleConfigurationProvider.Language.Choices!.Where(c => c.Value != ModuleConfigurationProvider.LanguageAuto))
            Assert.All(buttons, b => Assert.Contains($"has_flag \"toy_ui_{choice.Value}\"", b));
    }

    [Theory]
    [InlineData("StrokerPlay", "index,meter", 17, 26, 23)]
    [InlineData("StrokerPlayHandMouth", "index,meter,voice", 22, 29, 43)]
    public void TheScenarioFitsTheModuleAndIsPacked(string name, string scripts, int events, int actions, int contexts)
    {
        var json = File.ReadAllText(Path.Combine(Root, "scenario", "out", name + ".json"));
        var packed = JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "scenario", "out", "packed.json")))![name]!;
        Assert.Equal(packed["scenario"]!.ToString(), Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json))));

        var options = new JsonSerializerOptions(VoxtaJsonSerializer.CreateSerializeOptions()) { PropertyNameCaseInsensitive = true };
        var node = JsonNode.Parse(json)!.AsObject();
        node.Remove("Id");
        Scenario[] scenarios = [node.Deserialize<Scenario>(options)!];
        var version = JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "Voxta.Modules.StrokeSync", "module.json")))!["version"]!.ToString();
        var motions = Pattern.LoadEmbedded();
        foreach (var scenario in scenarios)
        {
            Assert.Equal(version, scenario.Version);
            Assert.Equal(new Guid("53958f45-47be-40d1-d2eb-dd5b476769fa"), scenario.ParentId);
            Assert.Equal(ExplicitContentLevels.Allowed, scenario.ExplicitContent);
            Assert.Equal(scripts.Split(','), scenario.SharedScripts!.Select(s => s.Name));
            Assert.All(scenario.SharedScripts!, s => Assert.Contains("@voxta", s.Content));
            Assert.Equal(events, scenario.Events!.Length);
            Assert.Equal(actions, scenario.Actions!.Length);
            Assert.Equal(contexts, scenario.Contexts!.Length);
            Assert.All(scenario.Events, e => Assert.Equal(FunctionTiming.Button, e.Timing));
            Assert.Equal(FunctionTiming.AfterAssistantMessage, scenario.Actions.Single(a => a.Name == "toy_fast").Timing);
            Assert.Equal("toy_inserted && !toy_spent", scenario.Actions.Single(a => a.Name == "toy_fast").FlagsFilter);
            // Every motion a button or the AI can ask for is one the module knows.
            var asked = scenario.Events.Select(e => e.Effect).Concat(scenario.Actions.Select(a => a.Effect))
                .SelectMany(e => e?.SetFlags ?? [])
                .Select(f => f.TrimStart('!'))
                .Where(f => f.StartsWith("toypace_"))
                .Select(f => f["toypace_".Length..]).Distinct().ToArray();
            Assert.Equal(18, asked.Length);
            Assert.All(asked, m => Assert.Contains(m, motions.Keys));
        }
    }
}
