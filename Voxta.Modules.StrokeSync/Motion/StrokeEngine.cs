namespace Voxta.Modules.StrokeSync.Motion;

/// <summary>What to send to the device now: a move (position 0-1 over a duration), or a full stop.</summary>
public readonly record struct DeviceCommand(bool IsStop, double Position, int DurationMs)
{
    public static readonly DeviceCommand Stop = new(true, 0, 0);
}

public sealed record EngineOptions
{
    public double MaxHz { get; init; } = 2.4;
    public double MaxSpeed { get; init; } = 400; // position units (0-100) per second
    public double Organic { get; init; } = 0.6;
    public double Speed { get; init; } = 1.0;
    public double IdleSeconds { get; init; } = 180; // 0 = never stop on silence
}

/// <summary>
/// Turns the current motion into device commands. It only does arithmetic: the caller passes the time (seconds) to
/// every method and sends what <see cref="Tick"/> returns. Not thread-safe; <see cref="StrokePlayer"/> locks around it.
/// </summary>
public sealed class StrokeEngine
{
    public const double ParkSpeed = 150;
    public const double PullOutSpeed = 60;

    private readonly IReadOnlyDictionary<string, Pattern> _patterns;
    private readonly EngineOptions _options;
    private readonly double _maxSpeed;
    private readonly double _organic;
    private readonly Random _random;
    private readonly Queue<(double At, double Position, double Seconds)> _plan = new();

    // The last move sent, to know where the device is in the middle of it. Unknown counts as the far end.
    private double _moveFrom = 1, _moveTo = 1, _moveStart, _moveSeconds;
    private bool _positionKnown;
    private double _homeAt = double.NegativeInfinity; // until then the first return to the base is under way

    private double _driftSpeed, _driftDepth;
    private bool _goingUp = true;
    private bool _parked;
    private double _parkedAt;
    private bool _stopping;
    private bool _stopSent;
    private double _nextTurn;
    private double _started, _segmentStart;
    private int _segmentIndex;
    private double _lastActivity;
    private double _holdUntil = double.NegativeInfinity;
    private double _lastTick;

    public StrokeEngine(IReadOnlyDictionary<string, Pattern> patterns, EngineOptions options, double now, Random? random = null)
    {
        _patterns = patterns;
        _options = options;
        _maxSpeed = Math.Max(10, options.MaxSpeed);
        _organic = Math.Clamp(options.Organic, 0, 1);
        _random = random ?? new Random();
        Current = patterns[Pattern.Stop];
        _started = _segmentStart = _lastActivity = _lastTick = now;
    }

    public Pattern Current { get; private set; }

    /// <summary>Where the device rests when stopped: at the base (0), or at the top (1) while he is outside her.</summary>
    public double RestPosition { get; set; }

    /// <summary>Stopped, at the rest position, and the stop was sent.</summary>
    public bool Settled => Current.IsStop && _stopping && _stopSent && _parkedAt == RestPosition;

    public void Touch(double now) => _lastActivity = now;

    /// <summary>Switches the motion. Returns false when nothing changed.</summary>
    public bool Apply(string name, double now)
    {
        if (!_patterns.TryGetValue(name, out var next) || next.Keep || next.Name == Current.Name)
            return false;
        if (!next.IsStop && now < _holdUntil)
            return false;
        Current = next;
        _started = _segmentStart = now;
        _segmentIndex = 0;
        _plan.Clear();
        _stopping = false;
        _nextTurn = 0;
        return true;
    }

    /// <summary>Stops, and ignores every motion until the time is over or <see cref="Release"/> is called.</summary>
    public void StopAndHold(double now, double seconds)
    {
        Apply(Pattern.Stop, now);
        _holdUntil = now + seconds;
    }

    public void Release() => _holdUntil = double.NegativeInfinity;

    /// <summary>The device went away or just arrived: stop, and do not trust the last position.</summary>
    public void ResetDevice(double now)
    {
        Apply(Pattern.Stop, now);
        _plan.Clear();
        _positionKnown = false;
        _parked = false;
        _stopping = false;
    }

    public void Tick(double now, bool deviceReady, List<DeviceCommand> output)
    {
        var dt = Math.Clamp(now - _lastTick, 0, 0.5);
        _lastTick = now;

        if (Current is { Duration: { } duration, Then: { } then } && now - _started >= duration)
            Apply(then, now);
        if (!Current.IsStop && _options.IdleSeconds > 0 && now - _lastActivity > _options.IdleSeconds)
            Apply(Pattern.Stop, now);

        DriftStep(dt);

        if (!deviceReady)
        {
            _plan.Clear();
            return;
        }

        if (Current.IsStop)
        {
            if (!_stopping || _parkedAt != RestPosition)
            {
                Park(now, RestPosition, output);
                _stopping = true;
                _stopSent = false;
            }
            if (!_stopSent && now >= _nextTurn)
            {
                output.Add(DeviceCommand.Stop);
                _stopSent = true;
            }
            return;
        }

        if (!_positionKnown) // first move on this device: go to the base slowly, wherever it is
        {
            Park(now, 0, output);
            return;
        }
        if (now < _homeAt) // the real position is only certain once it got there
            return;

        var (segment, u) = AdvanceSegment(now);
        if (segment.HzAt(u) is not { } hz || hz <= 0)
        {
            if (!_parked)
                Park(now, 0, output);
        }
        else if (now >= _nextTurn && _plan.Count == 0)
        {
            PlanHalf(now, segment, hz);
        }

        while (_plan.TryPeek(out var step) && step.At <= now + 0.01)
        {
            _plan.Dequeue();
            Move(now, step.Position, step.Seconds, _maxSpeed, output);
        }
    }

    /// <summary>Where the device is now, in the middle of a move or not.</summary>
    private double PositionAt(double now)
    {
        if (!_positionKnown)
            return 1;
        return _moveSeconds <= 0 ? _moveTo : _moveFrom + (_moveTo - _moveFrom) * Math.Clamp((now - _moveStart) / _moveSeconds, 0, 1);
    }

    /// <summary>The only place that makes a move, so the speed limit holds whatever the plan says.</summary>
    private double Move(double now, double target, double seconds, double maxSpeed, List<DeviceCommand> output)
    {
        var from = PositionAt(now);
        var ms = (int)Math.Ceiling(Math.Max(seconds, Math.Abs(target - from) * 100 / maxSpeed) * 1000);
        output.Add(new DeviceCommand(false, target, ms));
        _moveFrom = from;
        _moveTo = target;
        _moveStart = now;
        _moveSeconds = ms / 1000.0;
        return _moveSeconds;
    }

    private void Park(double now, double target, List<DeviceCommand> output)
    {
        _plan.Clear();
        var speed = Math.Min(_maxSpeed, target > 0 ? PullOutSpeed : ParkSpeed);
        var uncertain = !_positionKnown || now < _homeAt; // it may be at the other end: allow time for all of it
        var seconds = Move(now, target, uncertain ? 100 / speed : 0.6, speed, output);
        if (uncertain)
            _homeAt = now + seconds;
        _positionKnown = true;
        _parked = true;
        _parkedAt = target;
        _goingUp = target <= 0;
        _nextTurn = now + seconds;
    }

    private (Segment Segment, double U) AdvanceSegment(double now)
    {
        var p = Current;
        while (true)
        {
            var s = p.Segments[_segmentIndex];
            var last = _segmentIndex == p.Segments.Count - 1;
            var elapsed = now - _segmentStart;
            if (s.Seconds <= 0)
                return (s, 1);
            if (elapsed < s.Seconds || (last && !p.Repeat && !p.Shuffle))
                return (s, Math.Clamp(elapsed / s.Seconds, 0, 1));
            _segmentStart += s.Seconds;
            if (now - _segmentStart > 60)
                _segmentStart = now;
            if (p.Shuffle && p.Segments.Count > 1)
                _segmentIndex = (_segmentIndex + 1 + _random.Next(p.Segments.Count - 1)) % p.Segments.Count;
            else
                _segmentIndex = (_segmentIndex + 1) % p.Segments.Count;
        }
    }

    /// <summary>Plans the next half-stroke as short moves that speed up and slow down smoothly.</summary>
    private void PlanHalf(double now, Segment segment, double hz)
    {
        _parked = false;
        hz = Math.Max(0.05, Math.Min(hz * Math.Max(0.1, _options.Speed) * (1 + _driftSpeed), _options.MaxHz));
        var lo = Math.Clamp(segment.Min / 100, 0, 1);
        var hi = Math.Clamp(segment.Max / 100, 0, 1);
        var span = Math.Max(0, hi - lo);
        var up = Math.Clamp(segment.Up, 0.15, 0.85);
        var half = 1 / hz * (_goingUp ? up : 1 - up);

        var variation = span * 0.10 * _organic * (0.6 + 0.4 * Math.Abs(_driftDepth));
        var offset = Math.Abs(Gauss() * variation);
        var target = _goingUp ? hi - offset : lo + offset;
        if (_random.NextDouble() < 0.12 * _organic) // now and then a shallow stroke
        {
            target += ((lo + hi) / 2 - target) * Uniform(0.25, 0.45);
            half *= 0.8;
        }
        target = Math.Clamp(target, 0, 1);

        var count = _organic <= 0 ? 1 : (int)Math.Clamp(half / 0.14, 1, 6);
        var start = PositionAt(now);
        var previous = start;
        var at = now;
        for (var k = 1; k <= count; k++)
        {
            var position = start + (target - start) * (1 - Math.Cos(Math.PI * k / count)) / 2;
            var seconds = Math.Max(half / count, Math.Abs(position - previous) * 100 / _maxSpeed);
            _plan.Enqueue((at, position, seconds));
            at += seconds;
            previous = position;
        }

        var pause = hz < 1.4 && _random.NextDouble() < 0.08 * _organic
            ? Uniform(0.2, 0.6) * Math.Min(1, 1 / hz)
            : 0;
        _goingUp = !_goingUp;
        _nextTurn = at + pause;
    }

    private void DriftStep(double dt)
    {
        _driftSpeed = Step(_driftSpeed, 5.0, 0.13);
        _driftDepth = Step(_driftDepth, 4.0, 1.0);
        return;

        double Step(double x, double tau, double sd) =>
            x - x / tau * dt + sd * _organic * Math.Sqrt(2 / tau) * Math.Sqrt(dt) * Gauss();
    }

    private double Uniform(double a, double b) => a + (b - a) * _random.NextDouble();

    private double Gauss() =>
        Math.Sqrt(-2 * Math.Log(1 - _random.NextDouble())) * Math.Cos(2 * Math.PI * _random.NextDouble());
}
