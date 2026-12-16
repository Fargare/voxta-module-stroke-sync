using Microsoft.Extensions.Logging;
using Voxta.Abstractions.Chats.Objects.Characters;
using Voxta.Abstractions.Chats.Objects.Chats;
using Voxta.Abstractions.Chats.Sessions;
using Voxta.Abstractions.Model;
using Voxta.Abstractions.Scripting.ActionScripts;
using Voxta.Abstractions.Services.ChatAugmentations;
using Voxta.Model.Shared;
using Voxta.Modules.StrokeSync.Devices;
using Voxta.Modules.StrokeSync.Motion;

namespace Voxta.Modules.StrokeSync.ChatAugmentations;

/// <summary>
/// One chat. The Stroker Play scenario says what to do through flags (toypace_*, toy_spent, toy_reply), set by its
/// buttons, its climax meter and the action the AI picks. The toylimit_* flags come from the older scenario that was
/// made for the Python version. A chat without that scenario never touches the device.
/// </summary>
public sealed class StrokeSyncInstance : IChatScriptEventsAugmentation, IChatEndAugmentation
{
    private const string ScenarioFlag = "toy_scenario";
    private const string PacePrefix = "toypace_";
    private const string LimitPrefix = "toylimit_";
    private const string ReplyFlag = "toy_reply";
    private const string SpentFlag = "toy_spent"; // they climaxed and recover: hold still until it goes
    private const string InsertedFlag = "toy_inserted"; // without it he is outside her: rest at the top
    private const string LinkPrefix = "toy_link_"; // tells the scenario that the module is here, and how the device is
    private const string ClimaxAction = "toy_climax";
    private const string ActionLayer = "toy";
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private readonly IChatSessionChatAugmentationApi _session;
    private readonly DeviceOwner _owner;
    private readonly Func<StrokePlayer> _createPlayer;
    private readonly ScenarioSettings _settings;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _stop;
    private readonly Lazy<Task> _close;
    private readonly Task _loop;
    private volatile StrokePlayer? _player;
    private HashSet<string> _paces = [];
    private bool _spent;
    private volatile bool _taken;
    private bool _pollFailed;

    public StrokeSyncInstance(
        IChatSessionChatAugmentationApi session,
        DeviceOwner owner,
        Func<StrokePlayer> createPlayer,
        ScenarioSettings settings,
        ILogger logger)
    {
        _session = session;
        _owner = owner;
        _createPlayer = createPlayer;
        _settings = settings;
        _logger = logger;
        _stop = CancellationTokenSource.CreateLinkedTokenSource(session.Abort);
        _close = new Lazy<Task>(() => Task.Run(CloseCoreAsync));
        _loop = Task.Run(WatchAsync);
    }

    public ServiceTypes[] GetRequiredServiceTypes() => [];

    public Task OnChatScriptEvent(
        IActionScriptEvent e,
        ChatMessageData? message,
        ICharacterOrUserData? character,
        CancellationToken cancellationToken)
    {
        var player = _player;
        if (player == null)
            return Task.CompletedTask;
        switch (e)
        {
            // Flags do not change when the AI picks the same motion again, so listen to its choice too.
            // Not to a climax: what that does is up to the scenario.
            case ActionInferenceSelectedActionScriptEvent { Layer: ActionLayer, Action: not ClimaxAction } selected:
                player.Apply(selected.Action, "AI choice");
                break;
            case UserMessageReceivedActionScriptEvent:
            case GeneratingActionScriptEvent:
            case GeneratingCompleteActionScriptEvent:
            case SpeechStartActionScriptEvent:
            case SpeechCompleteActionScriptEvent:
                player.Touch();
                break;
        }
        return Task.CompletedTask;
    }

    private async Task WatchAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    await PollAsync(_stop.Token);
                    _pollFailed = false;
                }
                catch (Exception e) when (!_stop.IsCancellationRequested)
                {
                    if (!_pollFailed)
                        _logger.LogWarning(e, "[Stroke Sync] Could not follow the chat, stopping the motion");
                    _pollFailed = true;
                    _player?.Apply(Pattern.Stop, "chat unreadable");
                }
                await Task.Delay(PollInterval, _stop.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // The chat is ending.
        }
        finally
        {
            // Also the way out when Voxta aborts the session without ending it properly.
            if (_player is { } player)
                await player.DisposeAsync();
        }
    }

    private async Task PollAsync(CancellationToken cancellationToken)
    {
        var flags = _session.Chat.GetCurrentFlags().ToHashSet();
        if (!flags.Contains(ScenarioFlag))
        {
            _player?.Apply(Pattern.Stop, "scenario ended");
            return;
        }

        var paces = flags.Where(f => f.StartsWith(PacePrefix)).Select(f => f[PacePrefix.Length..]).ToHashSet();
        var limits = flags.Where(f => f.StartsWith(LimitPrefix)).ToArray();
        var reply = flags.Contains(ReplyFlag);

        if (_player is not { } player)
        {
            // Before anything that can fail or wait: without it the scenario says that the module is not here.
            await _session.SetFlags(StatusRequests(flags, OutputStatus.Connecting.ToString()).ToArray(), cancellationToken);
            player = _createPlayer();
            player.RestAtTop(!flags.Contains(InsertedFlag));
            _logger.LogInformation("[Stroke Sync] This chat runs the scenario, taking the device");
            await _owner.TakeAsync(() =>
            {
                _player = player;
                player.Start();
            }, async () =>
            {
                _taken = true;
                await player.DisposeAsync();
            }, cancellationToken);
            flags = _session.Chat.GetCurrentFlags().ToHashSet();
            // What is set now is left over from before: forget it, and wait for the next choice.
            reply = false;
        }
        else
        {
            // Up before the stop and down after the start, so that it does not head for the base in between.
            var top = !flags.Contains(InsertedFlag);
            if (top)
                player.RestAtTop(true);

            var spent = flags.Contains(SpentFlag);
            if (spent && !_spent)
                player.StopAndHold(double.PositiveInfinity, "climax, until they recovered");
            else if (_spent && !spent)
                player.Release();
            _spent = spent;

            var added = paces.Except(_paces).ToArray();
            if (added.Length == 1)
                player.Apply(added[0], "scenario");
            if (!top)
                player.RestAtTop(false);

            foreach (var limit in limits)
            {
                switch (limit[LimitPrefix.Length..])
                {
                    case "b_cum" or "v_cum":
                        player.StopAndHold(_settings.RecoverySeconds, "climax");
                        break;
                    case "b_down":
                        player.Release();
                        break;
                }
            }
        }
        _paces = paces;

        var requests = limits.Select(Unset).ToList();
        if (flags.Contains(ReplyFlag))
            requests.Add(Unset(ReplyFlag));

        // The motion can change by itself (it ran out, went idle, the device left). Keep the flags true, so that
        // pressing the same button again is a change, and the AI knows what the device does.
        var current = player.Current;
        if (!paces.SetEquals([current]))
        {
            requests.AddRange(paces.Where(p => p != current).Select(p => Unset(PacePrefix + p)));
            requests.Add(new SetFlagRequest(PacePrefix + current));
            _paces = [current];
        }

        requests.AddRange(StatusRequests(flags, _taken ? "Taken" : player.OutputStatus.ToString()));

        if (requests.Count > 0)
            await _session.SetFlags(requests.ToArray(), cancellationToken);
        if (reply)
            await _session.TriggerReplyAsync(cancellationToken);
    }

    /// <summary>Compared with the real flags each time: the scenario clears them when a chat is opened again.</summary>
    private IEnumerable<SetFlagRequest> StatusRequests(HashSet<string> flags, string status) =>
        Only(flags, LinkPrefix, status.ToLowerInvariant())
            .Concat(_settings.Flags.SelectMany(f => Only(flags, f.Prefix, f.Value)));

    private static IEnumerable<SetFlagRequest> Only(HashSet<string> flags, string prefix, string value)
    {
        foreach (var old in flags.Where(f => f.StartsWith(prefix) && f != prefix + value))
            yield return Unset(old);
        if (!flags.Contains(prefix + value))
            yield return new SetFlagRequest(prefix + value);
    }

    private static SetFlagRequest Unset(string flag) => new(flag, Set: false);

    public ValueTask OnChatEndAsync(CancellationToken cancellationToken) => DisposeAsync();

    public ValueTask DisposeAsync() => new(_close.Value);

    private async Task CloseCoreAsync()
    {
        // Device first: a chat call that hangs must not keep it moving.
        if (_player is { } player)
            await player.DisposeAsync();
        await _stop.CancelAsync();
        try
        {
            await _loop.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("[Stroke Sync] The chat did not let go in time");
        }
    }
}
