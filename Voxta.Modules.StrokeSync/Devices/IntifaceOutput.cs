using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;

namespace Voxta.Modules.StrokeSync.Devices;

/// <summary>
/// Intiface Central over the Buttplug v3 protocol. Only devices that take LinearCmd (strokers) are moved.
/// Reconnects by itself. Every move has an end, so a lost connection cannot leave the device running.
/// </summary>
public sealed class IntifaceOutput(Uri url, ILogger logger, Action<string>? onProblem = null) : IStrokeOutput
{
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<int, int> _strokers = new(); // device index -> number of linear axes
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private ClientWebSocket? _socket;
    private Task _loop = Task.CompletedTask;
    private int _id = 1;
    private int _generation;
    private bool _problemReported;
    private volatile OutputStatus _status = OutputStatus.Connecting; // stays NoServer while it retries

    public bool Ready => !_strokers.IsEmpty && _socket is { State: WebSocketState.Open };

    public OutputStatus Status => _status;

    public int Generation => Volatile.Read(ref _generation);

    public void Start() => _loop = Task.Run(RunAsync);

    public async Task MoveAsync(double position, int durationMs)
    {
        foreach (var (index, axes) in _strokers)
        {
            var vectors = new JsonArray();
            for (var i = 0; i < axes; i++)
                vectors.Add(new JsonObject { ["Index"] = i, ["Duration"] = durationMs, ["Position"] = Math.Round(position, 3) });
            await SendAsync("LinearCmd", new JsonObject { ["DeviceIndex"] = index, ["Vectors"] = vectors });
        }
    }

    public Task StopAsync() => SendAsync("StopAllDevices", []);

    private async Task RunAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                await ConnectAndReadAsync(_stop.Token);
                logger.LogWarning("[Stroke Sync] Intiface closed the connection");
            }
            catch (Exception) when (_stop.IsCancellationRequested)
            {
                // Closing.
            }
            catch (Exception e)
            {
                logger.LogWarning("[Stroke Sync] Intiface at {Url}: {Message}", url, e.Message);
                if (!_problemReported)
                {
                    _problemReported = true;
                    onProblem?.Invoke($"Cannot use Intiface Central at {url}. Start it and press \"Start Server\".");
                }
            }
            finally
            {
                _strokers.Clear();
                _status = OutputStatus.NoServer;
                Interlocked.Increment(ref _generation);
                Interlocked.Exchange(ref _socket, null)?.Dispose();
            }

            try
            {
                await Task.Delay(RetryDelay, _stop.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task ConnectAndReadAsync(CancellationToken cancellationToken)
    {
        var socket = new ClientWebSocket();
        _socket = socket;
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            await socket.ConnectAsync(url, timeout.Token);
        }
        await SendAsync("RequestServerInfo", new JsonObject { ["ClientName"] = "Voxta Stroke Sync", ["MessageVersion"] = 3 });

        using var pingStop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var ping = Task.CompletedTask;
        try
        {
            while (await ReceiveAsync(socket, cancellationToken) is { } text)
            {
                foreach (var item in JsonNode.Parse(text)!.AsArray())
                {
                    var (kind, body) = item!.AsObject().First();
                    switch (kind)
                    {
                        case "ServerInfo":
                            _problemReported = false;
                            logger.LogInformation("[Stroke Sync] Connected to Intiface");
                            if (body!["MaxPingTime"]?.GetValue<int>() is > 0 and var ms)
                                ping = PingAsync(TimeSpan.FromMilliseconds(ms / 2.0), pingStop.Token);
                            await SendAsync("RequestDeviceList", []);
                            await SendAsync("StartScanning", []);
                            break;
                        case "DeviceList":
                            foreach (var device in body!["Devices"]!.AsArray())
                                AddDevice(device!);
                            if (_strokers.IsEmpty)
                                _status = OutputStatus.NoDevice;
                            break;
                        case "DeviceAdded":
                            AddDevice(body!);
                            break;
                        case "DeviceRemoved":
                            if (_strokers.TryRemove(body!["DeviceIndex"]!.GetValue<int>(), out _))
                            {
                                if (_strokers.IsEmpty)
                                    _status = OutputStatus.NoDevice;
                                Interlocked.Increment(ref _generation);
                                logger.LogWarning("[Stroke Sync] The stroker disconnected");
                            }
                            break;
                        case "Error":
                            logger.LogWarning("[Stroke Sync] Intiface error: {Message}", body!["ErrorMessage"]?.ToString());
                            break;
                    }
                }
            }
        }
        finally
        {
            await pingStop.CancelAsync();
            await ping;
        }
    }

    private void AddDevice(JsonNode device)
    {
        var name = device["DeviceName"]?.ToString() ?? "?";
        var axes = (device["DeviceMessages"]?["LinearCmd"] as JsonArray)?.Count ?? 0;
        if (axes == 0)
        {
            logger.LogInformation("[Stroke Sync] {Device} cannot stroke, not used", name);
            return;
        }
        if (!_strokers.TryAdd(device["DeviceIndex"]!.GetValue<int>(), axes))
            return;
        _status = OutputStatus.Ready;
        Interlocked.Increment(ref _generation);
        logger.LogInformation("[Stroke Sync] Stroker ready: {Device}", name);
    }

    private async Task PingAsync(TimeSpan interval, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                await Task.Delay(interval, cancellationToken);
                await SendAsync("Ping", []);
            }
        }
        catch (OperationCanceledException)
        {
            // Connection closing.
        }
    }

    private static async Task<string?> ReceiveAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        using var message = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
                return null;
            message.Write(buffer, 0, result.Count);
            if (result.EndOfMessage)
                return Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
        }
    }

    /// <summary>Never throws. A send that hangs aborts the socket; the last move then runs out by itself.</summary>
    private async Task SendAsync(string kind, JsonObject body)
    {
        await _sendLock.WaitAsync();
        try
        {
            if (_socket is not { State: WebSocketState.Open } socket)
                return;
            body["Id"] = _id++;
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new JsonArray(new JsonObject { [kind] = body }));
            using var timeout = new CancellationTokenSource(SendTimeout);
            await socket.SendAsync(bytes, WebSocketMessageType.Text, true, timeout.Token);
        }
        catch (Exception e)
        {
            logger.LogWarning("[Stroke Sync] Could not send {Kind} to Intiface: {Message}", kind, e.Message);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        await Task.Delay(200); // let the stop reach the device before the connection goes
        await _stop.CancelAsync();
        await _loop;
    }
}
