using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Voxta.Modules.StrokeSync.Devices;

namespace Voxta.Modules.StrokeSync.Motion;

/// <summary>Runs the engine in real time against one output, and owns the output.</summary>
public sealed class StrokePlayer : IAsyncDisposable
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(50);

    private readonly IStrokeOutput _output;
    private readonly ILogger _logger;
    private readonly StrokeEngine _engine;
    private readonly Lock _lock = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Lazy<Task> _shutdown;
    private Task _loop = Task.CompletedTask;
    private int _generation;
    private bool _closed;

    public StrokePlayer(IReadOnlyDictionary<string, Pattern> patterns, EngineOptions options, IStrokeOutput output, ILogger logger)
    {
        _output = output;
        _logger = logger;
        _engine = new StrokeEngine(patterns, options, Now);
        _shutdown = new Lazy<Task>(() => Task.Run(ShutdownCoreAsync));
    }

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    public string Current
    {
        get
        {
            lock (_lock)
                return _engine.Current.Name;
        }
    }

    public OutputStatus OutputStatus => _output.Status;

    public void Start()
    {
        _output.Start();
        _loop = Task.Run(RunAsync);
    }

    public void Touch()
    {
        lock (_lock)
            _engine.Touch(Now);
    }

    public void Apply(string name, string reason)
    {
        lock (_lock)
        {
            if (_closed)
                return;
            var now = Now;
            _engine.Touch(now);
            var before = _engine.Current.Name;
            if (_engine.Apply(name, now))
                _logger.LogInformation("[Stroke Sync] {Before} -> {After} ({Reason})", before, name, reason);
        }
    }

    public void StopAndHold(double seconds, string reason)
    {
        lock (_lock)
            _engine.StopAndHold(Now, seconds);
        _logger.LogInformation("[Stroke Sync] stopped and held ({Reason})", reason);
    }

    /// <summary>He is outside her: rest at the top instead of at the base.</summary>
    public void RestAtTop(bool top)
    {
        lock (_lock)
            _engine.RestPosition = top ? 1 : 0;
    }

    public void Release()
    {
        lock (_lock)
            _engine.Release();
    }

    private async Task RunAsync()
    {
        var commands = new List<DeviceCommand>();
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                Step(commands);
                await SendAsync(commands);
                await Task.Delay(TickInterval, _stop.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
        catch (Exception e)
        {
            _logger.LogError(e, "[Stroke Sync] Motion failed, stopping the device");
            lock (_lock)
            {
                _closed = true;
                _engine.Apply(Pattern.Stop, Now);
            }
            await _output.StopAsync();
        }
    }

    private void Step(List<DeviceCommand> commands)
    {
        commands.Clear();
        lock (_lock)
        {
            var now = Now;
            var generation = _output.Generation;
            if (generation != _generation)
            {
                _generation = generation;
                _engine.ResetDevice(now);
            }
            _engine.Tick(now, _output.Ready, commands);
        }
    }

    private async Task SendAsync(List<DeviceCommand> commands)
    {
        foreach (var command in commands)
            await (command.IsStop ? _output.StopAsync() : _output.MoveAsync(command.Position, command.DurationMs));
    }

    /// <summary>Returns the device to where it rests, stops it and disconnects. Runs once, however many callers there are.</summary>
    public ValueTask DisposeAsync() => new(_shutdown.Value);

    private async Task ShutdownCoreAsync()
    {
        try
        {
            lock (_lock)
            {
                _closed = true;
                _engine.Apply(Pattern.Stop, Now);
            }
            await _stop.CancelAsync();
            await _loop;

            // Let the engine finish its return to the base. At the lowest top speed it can be slow: give up after 3 s.
            var commands = new List<DeviceCommand>();
            var deadline = Now + 3;
            while (_output.Ready && Now < deadline && !_engine.Settled)
            {
                Step(commands);
                await SendAsync(commands);
                await Task.Delay(TickInterval);
            }
        }
        catch (Exception e)
        {
            _logger.LogError(e, "[Stroke Sync] Could not return to the base before stopping");
        }
        finally
        {
            await _output.StopAsync();
            await _output.DisposeAsync();
            _logger.LogInformation("[Stroke Sync] Device stopped and released");
        }
    }
}
