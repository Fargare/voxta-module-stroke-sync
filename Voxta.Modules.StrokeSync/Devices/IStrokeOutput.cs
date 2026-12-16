using Microsoft.Extensions.Logging;

namespace Voxta.Modules.StrokeSync.Devices;

/// <summary>What the user is told about the device. The names become flags that the scenario reads.</summary>
public enum OutputStatus
{
    Connecting,
    Ready,
    Test,
    NoServer,
    NoDevice,
}

public interface IStrokeOutput : IAsyncDisposable
{
    /// <summary>A device is there and takes moves.</summary>
    bool Ready { get; }

    OutputStatus Status { get; }

    /// <summary>Changes each time a device or the connection comes or goes, so a short drop is never missed.</summary>
    int Generation { get; }

    void Start();

    Task MoveAsync(double position, int durationMs);

    Task StopAsync();
}

/// <summary>Moves nothing. Writes to the Voxta log, to try the module without a device.</summary>
public sealed class DryOutput(ILogger logger) : IStrokeOutput
{
    public bool Ready => true;
    public OutputStatus Status => OutputStatus.Test;
    public int Generation => 0;

    public void Start() => logger.LogInformation("[Stroke Sync] Test mode: no device will move");

    public Task MoveAsync(double position, int durationMs)
    {
        logger.LogDebug("[Stroke Sync] test move {Position:0.00} ({Duration} ms)", position, durationMs);
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        logger.LogInformation("[Stroke Sync] test: device stopped");
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
