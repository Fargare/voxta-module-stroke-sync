using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Voxta.Abstractions.Chats.Objects.Chats;
using Voxta.Abstractions.Chats.Sessions;

namespace Voxta.Modules.StrokeSync.Tests;

/// <summary>A Buttplug v3 server with one stroker and one vibrator. Records every message it gets.</summary>
public sealed class FakeIntiface : IAsyncDisposable
{
    private readonly HttpListener _listener = new();
    private WebSocket? _socket;

    public bool WithStroker { get; init; } = true;

    public FakeIntiface()
    {
        using (var probe = new TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            Port = ((IPEndPoint)probe.LocalEndpoint).Port;
        }
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        _listener.Start();
        _ = Task.Run(AcceptAsync);
    }

    public int Port { get; }
    public Uri Url => new($"ws://127.0.0.1:{Port}");
    public ConcurrentQueue<(string Kind, JsonNode Body)> Received { get; } = new();
    public bool Open => _socket is { State: WebSocketState.Open };
    public string[] DeviceMessages => Received.Select(r => r.Kind).Where(k => k is "LinearCmd" or "StopAllDevices").ToArray();

    private async Task AcceptAsync()
    {
        while (true)
        {
            HttpListenerContext http;
            try
            {
                http = await _listener.GetContextAsync();
            }
            catch
            {
                return;
            }
            _socket = (await http.AcceptWebSocketAsync(null)).WebSocket;
            _ = Task.Run(() => ServeAsync(_socket));
        }
    }

    private async Task ServeAsync(WebSocket socket)
    {
        var buffer = new byte[65536];
        try
        {
            while (true)
            {
                var r = await socket.ReceiveAsync(buffer, default);
                if (r.MessageType == WebSocketMessageType.Close)
                    return;
                foreach (var item in JsonNode.Parse(Encoding.UTF8.GetString(buffer, 0, r.Count))!.AsArray())
                {
                    var (kind, body) = item!.AsObject().First();
                    Received.Enqueue((kind, body!));
                    if (kind == "RequestServerInfo")
                        await SendAsync("""[{"ServerInfo":{"Id":1,"ServerName":"fake","MessageVersion":3,"MaxPingTime":200}}]""");
                    if (kind == "RequestDeviceList")
                        await SendAsync(!WithStroker ? """[{"DeviceList":{"Id":2,"Devices":[]}}]""" : """
                            [{"DeviceList":{"Id":2,"Devices":[
                              {"DeviceName":"Vibe","DeviceIndex":0,"DeviceMessages":{"ScalarCmd":[{}],"StopDeviceCmd":{}}},
                              {"DeviceName":"Stroker","DeviceIndex":7,"DeviceMessages":{"LinearCmd":[{"StepCount":100}],"StopDeviceCmd":{}}}]}}]
                            """);
                }
            }
        }
        catch
        {
            // The client went away.
        }
    }

    public Task SendAsync(string json) => _socket!.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, default);

    public void Drop() => _socket!.Abort();

    public ValueTask DisposeAsync()
    {
        _listener.Close();
        return ValueTask.CompletedTask;
    }
}

/// <summary>Stands in for the Voxta session: holds flags, counts replies.</summary>
public class FakeSession : DispatchProxy
{
    private IChatInferenceData _chat = null!;

    public CancellationTokenSource Aborted { get; } = new();
    public ConcurrentDictionary<string, bool> Flags { get; } = new();
    public int Replies;
    public bool Broken { get; set; }

    public static (IChatSessionChatAugmentationApi Api, FakeSession Fake) Create(params string[] flags)
    {
        var api = DispatchProxy.Create<IChatSessionChatAugmentationApi, FakeSession>();
        var fake = (FakeSession)(object)api;
        fake._chat = DispatchProxy.Create<IChatInferenceData, FakeChat>();
        ((FakeChat)(object)fake._chat).Session = fake;
        fake.Set(flags);
        return (api, fake);
    }

    public void Set(params string[] flags)
    {
        foreach (var f in flags)
            Flags[f] = true;
    }

    /// <summary>What a pace button of the scenario does.</summary>
    public void Press(string pace, params string[] extra)
    {
        foreach (var f in Flags.Keys.Where(f => f.StartsWith("toypace_") && f != "toypace_" + pace))
            Flags.TryRemove(f, out _);
        Set(["toypace_" + pace, .. extra]);
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        switch (method!.Name)
        {
            case "get_Abort":
                return Aborted.Token;
            case "get_Chat":
                return _chat;
            case "get_SessionId":
                return Guid.Empty;
            case "SetFlags":
                foreach (var r in (SetFlagRequest[])args![0]!)
                {
                    if (r.Set)
                        Flags[r.Value] = true;
                    else
                        Flags.TryRemove(r.Value, out _);
                }
                return Task.CompletedTask;
            case "TriggerReplyAsync":
                Interlocked.Increment(ref Replies);
                return Task.CompletedTask;
            default:
                throw new NotSupportedException(method.Name);
        }
    }

    public class FakeChat : DispatchProxy
    {
        public FakeSession Session = null!;

        protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
        {
            "GetCurrentFlags" when Session.Broken => throw new InvalidOperationException("chat is gone"),
            "GetCurrentFlags" => Session.Flags.Keys.ToArray(),
            _ => throw new NotSupportedException(method.Name),
        };
    }
}
