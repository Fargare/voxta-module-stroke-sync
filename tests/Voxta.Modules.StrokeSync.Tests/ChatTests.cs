using Microsoft.Extensions.Logging.Abstractions;
using Voxta.Abstractions.Chats.Sessions;
using Voxta.Abstractions.Scripting.ActionScripts;
using Voxta.Modules.StrokeSync.ChatAugmentations;
using Voxta.Modules.StrokeSync.Devices;
using Voxta.Modules.StrokeSync.Motion;
using Xunit;

namespace Voxta.Modules.StrokeSync.Tests;

/// <summary>The whole module in real time: a fake chat on one side, a fake Intiface on the other.</summary>
public class ChatTests
{
    private static StrokeSyncInstance Open(IChatSessionChatAugmentationApi api, FakeIntiface intiface, DeviceOwner? owner = null) =>
        new(api, owner ?? new DeviceOwner(), () => new StrokePlayer(
            Pattern.LoadEmbedded(), new EngineOptions(), new IntifaceOutput(intiface.Url, NullLogger.Instance), NullLogger.Instance), new ScenarioSettings("ja", 90, 25, 50),
            NullLogger.Instance);

    private static async Task Until(Func<bool> condition, string what, double seconds = 5)
    {
        for (var i = 0; i < seconds * 50; i++)
        {
            if (condition())
                return;
            await Task.Delay(20);
        }
        Assert.Fail("Never happened: " + what);
    }

    /// <summary>Opens a chat, waits for the device to settle at the base, and starts a motion.</summary>
    private static async Task<(StrokeSyncInstance, FakeSession)> Moving(FakeIntiface intiface, DeviceOwner? owner = null)
    {
        var (api, chat) = FakeSession.Create("toy_scenario", "toy_inserted", "toypace_toy_stop");
        var instance = Open(api, intiface, owner);
        await Until(() => intiface.DeviceMessages.Contains("StopAllDevices"), "settled at the start");
        chat.Press("toy_fast");
        var before = intiface.DeviceMessages.Length;
        await Until(() => intiface.DeviceMessages.Length > before + 6, "moving");
        return (instance, chat);
    }

    private static void AssertParkedThenStopped(FakeIntiface intiface)
    {
        var last = intiface.Received.Last(r => r.Kind == "LinearCmd").Body;
        Assert.Equal(7, last["DeviceIndex"]!.GetValue<int>());
        Assert.Equal(0, last["Vectors"]![0]!["Position"]!.GetValue<double>());
        Assert.Equal("StopAllDevices", intiface.DeviceMessages[^1]);
    }

    private static async Task AssertQuiet(FakeIntiface intiface)
    {
        var count = intiface.DeviceMessages.Length;
        await Task.Delay(1000);
        Assert.Equal(count, intiface.DeviceMessages.Length);
    }

    [Fact]
    public async Task AChatWithoutTheScenarioNeverConnects()
    {
        await using var intiface = new FakeIntiface();
        var (api, chat) = FakeSession.Create("toypace_toy_fast");
        await using var instance = Open(api, intiface);
        chat.Press("toy_slow");
        await Task.Delay(800);
        Assert.Empty(intiface.Received);
    }

    [Fact]
    public async Task ALeftoverMotionDoesNotStart()
    {
        await using var intiface = new FakeIntiface();
        var (api, chat) = FakeSession.Create("toy_scenario", "toypace_toy_fast", "toylimit_b_up", "toy_reply", "toy_ui_en");
        await using var instance = Open(api, intiface);
        await Until(() => intiface.DeviceMessages.Contains("StopAllDevices"), "settled");
        await AssertQuiet(intiface);
        Assert.Equal(["toy_link_ready", "toy_rest_90", "toy_scenario", "toy_step_25", "toy_ui_ja", "toy_voice_50", "toypace_toy_stop"], chat.Flags.Keys.Order());
        Assert.Equal(0, chat.Replies);
    }

    [Fact]
    public async Task StopButtonParksThenStops()
    {
        await using var intiface = new FakeIntiface();
        var (instance, chat) = await Moving(intiface);
        await using var _ = instance;
        chat.Press("toy_stop", "toy_reply");
        await Until(() => intiface.DeviceMessages[^1] == "StopAllDevices", "stopped", 2);
        AssertParkedThenStopped(intiface);
        await AssertQuiet(intiface);
        Assert.Equal(1, chat.Replies);
        Assert.DoesNotContain("toy_reply", chat.Flags.Keys);
        Assert.Contains(intiface.Received, r => r.Kind == "Ping");
    }

    [Theory]
    [InlineData("dispose")]
    [InlineData("chat end")]
    [InlineData("abort")]
    [InlineData("both at once")]
    public async Task EveryWayOutParksStopsAndDisconnects(string how)
    {
        await using var intiface = new FakeIntiface();
        var (instance, chat) = await Moving(intiface);
        switch (how)
        {
            case "dispose":
                await instance.DisposeAsync();
                break;
            case "chat end":
                await instance.OnChatEndAsync(default);
                break;
            case "abort":
                await chat.Aborted.CancelAsync();
                break;
            case "both at once":
                await Task.WhenAll(instance.OnChatEndAsync(default).AsTask(), instance.DisposeAsync().AsTask(), chat.Aborted.CancelAsync());
                break;
        }
        await Until(() => !intiface.Open, "disconnected", 3);
        AssertParkedThenStopped(intiface);
        await instance.DisposeAsync(); // a second time must be harmless
    }

    [Fact]
    public async Task AnUnreadableChatStops()
    {
        await using var intiface = new FakeIntiface();
        var (instance, chat) = await Moving(intiface);
        await using var _ = instance;
        chat.Broken = true;
        await Until(() => intiface.DeviceMessages[^1] == "StopAllDevices", "stopped", 2);
        AssertParkedThenStopped(intiface);
    }

    [Fact]
    public async Task ADroppedConnectionComesBackStopped()
    {
        await using var intiface = new FakeIntiface();
        var (instance, chat) = await Moving(intiface);
        await using var _ = instance;
        intiface.Drop();
        intiface.Received.Clear();
        await Until(() => intiface.DeviceMessages.Contains("StopAllDevices"), "reconnected", 10);
        Assert.Equal(["LinearCmd", "StopAllDevices"], intiface.DeviceMessages);
        await AssertQuiet(intiface);
        Assert.Contains("toypace_toy_stop", chat.Flags.Keys);
        chat.Press("toy_fast"); // the same button works again
        await Until(() => intiface.DeviceMessages.Length > 6, "moving again");
    }

    [Fact]
    public async Task TheNewestChatTakesTheDevice()
    {
        await using var intiface = new FakeIntiface();
        var owner = new DeviceOwner();
        var (first, firstChat) = await Moving(intiface, owner);
        intiface.Received.Clear();
        var (second, _) = await Moving(intiface, owner);
        firstChat.Press("toy_slow");
        await second.DisposeAsync();
        await Task.Delay(300);
        AssertParkedThenStopped(intiface);
        Assert.False(intiface.Open);
        await first.DisposeAsync();
    }

    [Fact]
    public async Task ClimaxStopsAndIgnoresTheNextMotion()
    {
        await using var intiface = new FakeIntiface();
        var (instance, chat) = await Moving(intiface);
        await using var _ = instance;
        chat.Press("toy_stop", "toylimit_b_cum");
        await Until(() => intiface.DeviceMessages[^1] == "StopAllDevices", "stopped", 2);
        chat.Press("toy_fast");
        await AssertQuiet(intiface);
        Assert.Contains("toypace_toy_stop", chat.Flags.Keys);
    }

    [Fact]
    public async Task SpentHoldsTheDeviceUntilItGoes()
    {
        await using var intiface = new FakeIntiface();
        var (instance, chat) = await Moving(intiface);
        await using var _ = instance;
        chat.Press("toy_stop", "toy_spent", "toy_reply");
        await Until(() => intiface.DeviceMessages[^1] == "StopAllDevices", "stopped", 2);
        AssertParkedThenStopped(intiface);
        Assert.Equal(1, chat.Replies);
        chat.Press("toy_fast");
        await AssertQuiet(intiface);
        chat.Flags.TryRemove("toy_spent", out bool _);
        await AssertQuiet(intiface); // recovering starts nothing by itself
        chat.Press("toy_fast");
        var before = intiface.DeviceMessages.Length;
        await Until(() => intiface.DeviceMessages.Length > before + 6, "moving again");
    }

    [Fact]
    public async Task AChatStartsAtTheTopAndGoesDownOnInsertion()
    {
        await using var intiface = new FakeIntiface();
        var (api, chat) = FakeSession.Create("toy_scenario", "toypace_toy_stop");
        await using var instance = Open(api, intiface);
        await Until(() => intiface.DeviceMessages.Contains("StopAllDevices"), "settled", 4);
        Assert.Equal(["LinearCmd", "StopAllDevices"], intiface.DeviceMessages);
        var first = intiface.Received.Single(r => r.Kind == "LinearCmd").Body["Vectors"]![0]!;
        Assert.Equal(1, first["Position"]!.GetValue<double>());
        Assert.True(first["Duration"]!.GetValue<int>() >= 1600); // slowly, wherever it was
        await AssertQuiet(intiface);

        chat.Press("toy_slow", "toy_inserted");
        await Until(() => intiface.Received.Any(r => r.Kind == "LinearCmd"
            && r.Body["Vectors"]![0]!["Position"]!.GetValue<double>() < 0.3), "went down");
        chat.Press("toy_stop");
        await Until(() => intiface.DeviceMessages[^1] == "StopAllDevices", "stopped", 3);
        AssertParkedThenStopped(intiface);
    }

    [Fact]
    public async Task PullingOutRestsAtTheTopEvenWhenTheChatEnds()
    {
        await using var intiface = new FakeIntiface();
        var (instance, chat) = await Moving(intiface);
        chat.Press("toy_stop", "toy_spent");
        await Until(() => intiface.DeviceMessages[^1] == "StopAllDevices", "stopped", 2);
        intiface.Received.Clear();
        chat.Flags.TryRemove("toy_inserted", out bool _);
        await Until(() => intiface.DeviceMessages.Contains("StopAllDevices"), "stopped at the top", 4);
        await AssertQuiet(intiface);
        await instance.OnChatEndAsync(default);
        var moves = intiface.Received.Where(r => r.Kind == "LinearCmd").ToArray();
        Assert.Equal(1, Assert.Single(moves).Body["Vectors"]![0]!["Position"]!.GetValue<double>());
        Assert.Equal("StopAllDevices", intiface.DeviceMessages[^1]);
    }

    private static string Link(FakeSession chat) => string.Join(",", chat.Flags.Keys.Where(f => f.StartsWith("toy_link_")));

    [Fact]
    public async Task TheScenarioLearnsWhatTheDeviceDoes()
    {
        await using var intiface = new FakeIntiface { WithStroker = false };
        var (api, chat) = FakeSession.Create("toy_scenario", "toy_link_ready"); // left over from the last time
        await using var instance = Open(api, intiface);
        await Until(() => Link(chat) == "toy_link_nodevice", "no device");
        await intiface.SendAsync("""[{"DeviceAdded":{"Id":0,"DeviceName":"Stroker","DeviceIndex":7,"DeviceMessages":{"LinearCmd":[{}]}}}]""");
        await Until(() => Link(chat) == "toy_link_ready", "device came");
        chat.Flags.TryRemove("toy_link_ready", out bool _); // the scenario starts over
        await Until(() => Link(chat) == "toy_link_ready", "told again");
        await intiface.SendAsync("""[{"DeviceRemoved":{"Id":0,"DeviceIndex":7}}]""");
        await Until(() => Link(chat) == "toy_link_nodevice", "device left");
        intiface.Drop();
        await Until(() => Link(chat) == "toy_link_noserver", "connection lost");
        await Until(() => Link(chat) == "toy_link_nodevice", "connected again", 10);
    }

    [Fact]
    public async Task TheScenarioLearnsThatIntifaceIsNotThere()
    {
        var intiface = new FakeIntiface();
        await intiface.DisposeAsync();
        var (api, chat) = FakeSession.Create("toy_scenario");
        await using var instance = Open(api, intiface);
        await Until(() => Link(chat) == "toy_link_noserver", "no server", 8);
    }

    [Fact]
    public async Task TheScenarioLearnsOfTestModeAndOfAnotherChat()
    {
        var owner = new DeviceOwner();
        StrokeSyncInstance OpenDry(IChatSessionChatAugmentationApi api) => new(api, owner, () => new StrokePlayer(
            Pattern.LoadEmbedded(), new EngineOptions(), new DryOutput(NullLogger.Instance), NullLogger.Instance), new ScenarioSettings("ja", 90, 25, 50), NullLogger.Instance);
        var (firstApi, first) = FakeSession.Create("toy_scenario");
        await using var a = OpenDry(firstApi);
        await Until(() => Link(first) == "toy_link_test", "test mode");
        var (secondApi, second) = FakeSession.Create("toy_scenario");
        await using var b = OpenDry(secondApi);
        await Until(() => Link(second) == "toy_link_test" && Link(first) == "toy_link_taken", "taken", 8);
    }

    [Fact]
    public async Task TheAiChoiceMovesTheDevice()
    {
        await using var intiface = new FakeIntiface();
        var (api, chat) = FakeSession.Create("toy_scenario", "toypace_toy_stop");
        await using var instance = Open(api, intiface);
        await Until(() => intiface.DeviceMessages.Contains("StopAllDevices"), "settled");
        await instance.OnChatScriptEvent(
            new ActionInferenceSelectedActionScriptEvent { Layer = "limit", Action = "toy_fast", ContextKey = "_scenario", Arguments = null!, Character = null!, Message = null! }, null, null, default);
        await Task.Delay(300);
        Assert.Equal("StopAllDevices", intiface.DeviceMessages[^1]);
        await instance.OnChatScriptEvent(
            new ActionInferenceSelectedActionScriptEvent { Layer = "toy", Action = "toy_fast", ContextKey = "_scenario", Arguments = null!, Character = null!, Message = null! }, null, null, default);
        await Until(() => intiface.DeviceMessages.Length > 6, "moving");
        await Until(() => chat.Flags.ContainsKey("toypace_toy_fast"), "flag follows");
    }
}
