using Voxta.Modules.StrokeSync.Motion;
using Xunit;

namespace Voxta.Modules.StrokeSync.Tests;

/// <summary>Plays the engine on a fake clock against a device that moves in a straight line, as a real one does.</summary>
public class EngineTests
{
    private static readonly IReadOnlyDictionary<string, Pattern> Patterns = Pattern.LoadEmbedded();

    private sealed class Sim
    {
        private readonly Random _random;
        private readonly StrokeEngine _engine;
        private readonly List<DeviceCommand> _commands = [];
        private double _from, _to, _start, _seconds;

        public Sim(EngineOptions options, int seed, double realPosition = 0.5)
        {
            _random = new Random(seed);
            _engine = new StrokeEngine(Patterns, options, 0, new Random(seed));
            _from = _to = realPosition;
        }

        public StrokeEngine Engine => _engine;
        public double Now { get; private set; }
        public double TopSpeed { get; private set; }
        public int Moves { get; private set; }
        public int Stops { get; private set; }
        public double Lowest { get; private set; } = 1;
        public double Highest { get; private set; }
        public double Position => _seconds <= 0 ? _to : _from + (_to - _from) * Math.Clamp((Now - _start) / _seconds, 0, 1);

        public void ResetCounts() => (TopSpeed, Moves, Stops, Lowest, Highest) = (0, 0, 0, 1, 0);

        public void Run(double seconds, bool ready = true, bool keepAwake = true)
        {
            var end = Now + seconds;
            while (Now < end)
            {
                Now += 0.045 + _random.NextDouble() * 0.04; // ticks are never on time
                if (keepAwake)
                    _engine.Touch(Now);
                _commands.Clear();
                _engine.Tick(Now, ready, _commands);
                foreach (var c in _commands)
                {
                    if (c.IsStop)
                    {
                        Stops++;
                        continue;
                    }
                    Assert.InRange(c.Position, 0, 1);
                    Assert.True(c.DurationMs > 0);
                    var from = Position;
                    TopSpeed = Math.Max(TopSpeed, Math.Abs(c.Position - from) * 100 / (c.DurationMs / 1000.0));
                    (_from, _to, _start, _seconds) = (from, c.Position, Now, c.DurationMs / 1000.0);
                    Moves++;
                }
                Lowest = Math.Min(Lowest, Position);
                Highest = Math.Max(Highest, Position);
            }
        }
    }

    public static TheoryData<string> Moving => new(Patterns.Values.Where(p => !p.IsStop && !p.Keep).Select(p => p.Name));

    [Fact]
    public void LoadsTheSameMotionsAsThePythonVersion()
    {
        Assert.Equal(19, Patterns.Count);
        Assert.Equal("toy_afterglow", Patterns["toy_climax"].Then);
        Assert.True(Patterns["toy_stop"].IsStop);
    }

    [Theory]
    [MemberData(nameof(Moving))]
    public void StaysUnderTheSpeedLimitAndInRange(string name)
    {
        foreach (var maxSpeed in new double[] { 50, 400 })
        foreach (var organic in new[] { 0, 0.6, 1.0 })
        {
            for (var seed = 0; seed < 5; seed++)
            {
                var sim = new Sim(new EngineOptions { MaxSpeed = maxSpeed, Organic = organic, Speed = 1.5 }, seed);
                sim.Engine.Apply(name, sim.Now);
                sim.Run(300);
                Assert.True(sim.Moves > 5, $"{name} barely moved");
                Assert.True(sim.TopSpeed <= maxSpeed * 1.001, $"{name}: {sim.TopSpeed:0} > {maxSpeed}");
            }
        }
    }

    [Fact]
    public void RandomSwitchingStaysUnderTheSpeedLimit()
    {
        var names = Patterns.Keys.ToArray();
        for (var seed = 0; seed < 20; seed++)
        {
            var random = new Random(seed);
            var sim = new Sim(new EngineOptions { Speed = 1.5, Organic = seed % 3 / 2.0 }, seed, random.NextDouble());
            for (var i = 0; i < 500; i++)
            {
                sim.Engine.Apply(names[random.Next(names.Length)], sim.Now);
                sim.Run(random.NextDouble() * 3);
                if (random.Next(20) == 0)
                    sim.Engine.ResetDevice(sim.Now);
                if (random.Next(5) == 0)
                    sim.Engine.RestPosition = random.Next(2);
            }
            Assert.True(sim.TopSpeed <= 400.001 * 1.001, $"{sim.TopSpeed:0}");
        }
    }

    [Theory]
    [MemberData(nameof(Moving))]
    public void StopReturnsToTheBaseThenStopsAndStaysStopped(string name)
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var sim = new Sim(new EngineOptions(), seed);
            sim.Engine.Apply(name, sim.Now);
            sim.Run(3 + seed * 0.37);
            sim.ResetCounts();
            sim.Engine.Apply("toy_stop", sim.Now);
            sim.Run(1.2);
            Assert.Equal(0, sim.Position, 3);
            Assert.True(sim.TopSpeed <= StrokeEngine.ParkSpeed * 1.001);
            Assert.Equal(1, sim.Moves);
            Assert.Equal(1, sim.Stops);
            Assert.True(sim.Engine.Settled);
            sim.Run(600);
            Assert.Equal(1, sim.Moves);
            Assert.Equal(1, sim.Stops);
        }
    }

    [Fact]
    public void PullingOutRisesSlowlyAndStaysUpUntilHeIsInside()
    {
        var sim = new Sim(new EngineOptions(), 1);
        sim.Engine.Apply("toy_fast", sim.Now);
        sim.Run(5);
        sim.Engine.StopAndHold(sim.Now, double.PositiveInfinity);
        sim.Run(2);
        Assert.Equal(0, sim.Position, 3);

        sim.ResetCounts();
        sim.Engine.RestPosition = 1;
        Assert.False(sim.Engine.Settled);
        sim.Run(2);
        Assert.Equal(1, sim.Position, 3);
        Assert.True(sim.TopSpeed <= StrokeEngine.PullOutSpeed * 1.001);
        Assert.Equal((1, 1), (sim.Moves, sim.Stops));
        Assert.True(sim.Engine.Settled);
        sim.Run(300);
        Assert.Equal(1, sim.Moves);

        sim.Engine.Release();
        sim.ResetCounts();
        sim.Engine.Apply("toy_slow", sim.Now);
        sim.Engine.RestPosition = 0;
        sim.Run(3);
        Assert.True(sim.Lowest < 0.3);
        Assert.True(sim.TopSpeed <= 400.4);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    public void ADeviceThatArrivesWhileOutGoesToTheTopSlowly(double realPosition)
    {
        var sim = new Sim(new EngineOptions(), 1, realPosition);
        sim.Engine.RestPosition = 1;
        sim.Run(2.5);
        Assert.Equal(1, sim.Position, 3);
        Assert.True(sim.TopSpeed <= StrokeEngine.PullOutSpeed * 1.001);
        Assert.True(sim.Engine.Settled);
    }

    [Fact]
    public void ClimaxWindsDownToAStopByItself()
    {
        var sim = new Sim(new EngineOptions(), 1);
        sim.Engine.Apply("toy_climax", sim.Now);
        sim.Run(17);
        Assert.Equal("toy_afterglow", sim.Engine.Current.Name);
        sim.Run(25);
        Assert.True(sim.Engine.Settled);
    }

    [Fact]
    public void SilenceStopsTheDevice()
    {
        var sim = new Sim(new EngineOptions { IdleSeconds = 180 }, 1);
        sim.Engine.Apply("toy_fast", sim.Now);
        sim.Run(170, keepAwake: false);
        Assert.Equal("toy_fast", sim.Engine.Current.Name);
        sim.Run(15, keepAwake: false);
        Assert.True(sim.Engine.Settled);
    }

    [Fact]
    public void HoldIgnoresMotionsUntilItEndsOrIsReleased()
    {
        var sim = new Sim(new EngineOptions(), 1);
        sim.Engine.Apply("toy_fast", 0);
        sim.Engine.StopAndHold(0, 60);
        Assert.False(sim.Engine.Apply("toy_fast", 59));
        Assert.True(sim.Engine.Apply("toy_fast", 61));
        sim.Engine.StopAndHold(62, 60);
        sim.Engine.Release();
        Assert.True(sim.Engine.Apply("toy_fast", 63));
    }

    [Fact]
    public void ADeviceThatComesBackStaysStopped()
    {
        var sim = new Sim(new EngineOptions(), 1);
        sim.Engine.Apply("toy_fast", sim.Now);
        sim.Run(5);
        sim.Run(3, ready: false);
        sim.Engine.ResetDevice(sim.Now);
        sim.ResetCounts();
        sim.Run(30);
        Assert.Equal("toy_stop", sim.Engine.Current.Name);
        Assert.Equal(1, sim.Moves);
        Assert.True(sim.TopSpeed <= StrokeEngine.ParkSpeed * 1.001);
    }

    [Fact]
    public void KeepAndUnknownNamesChangeNothing()
    {
        var sim = new Sim(new EngineOptions(), 1);
        sim.Engine.Apply("toy_slow", 0);
        Assert.False(sim.Engine.Apply("toy_keep", 1));
        Assert.False(sim.Engine.Apply("toy_insert", 1));
        Assert.Equal("toy_slow", sim.Engine.Current.Name);
    }
}
