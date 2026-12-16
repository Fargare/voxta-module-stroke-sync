namespace Voxta.Modules.StrokeSync.ChatAugmentations;

/// <summary>There is one device, so only one chat drives it: the last one that asked.</summary>
public sealed class DeviceOwner
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private Func<Task>? _release;

    /// <summary>Stops the chat that has the device, then runs <paramref name="start"/>.</summary>
    public async Task TakeAsync(Action start, Func<Task> release, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_release != null)
                await _release();
            cancellationToken.ThrowIfCancellationRequested();
            _release = release;
            start();
        }
        finally
        {
            _lock.Release();
        }
    }
}
