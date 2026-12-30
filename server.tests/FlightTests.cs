using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

/// <summary>
/// The page guesses how the own ship flies when the server is far away. These flights are the examples that client/test/client.test.ts checks its rules against.
/// After changing how ships fly, run this once with UPDATE_FLIGHTS=1, and then change client/src/flight.ts until its test passes too.
/// </summary>
public class FlightTests
{
    public sealed record Leg(int Ticks, bool Left = false, bool Right = false, bool Thrust = false, bool Brake = false, double? Aim = null, double Push = 1);
    public sealed record RockAt(int Size, double X, double Y, double Vx, double Vy);
    public sealed record Example(string Name, int Level, Hero Hero, double X, double Y, double Angle, double Vx, double Vy, Leg[] Legs, RockAt[] Rocks, bool Dash = false, bool Slow = false);
    public sealed record Place(double X, double Y, double Angle, double Vx, double Vy);
    public sealed record Flown(Example Flight, IReadOnlyList<object> Bases, Place End, double StartTopSpeed, double StartDashFor);

    private const double Width = 4800, Height = 2700;

    private static readonly Example[] Examples =
    [
        new("a scout turns while it thrusts and then drifts", 0, Hero.Magda, 2400, 500, 0, 0, 0, [new(40, Thrust: true, Right: true), new(30)], []),
        new("a fighter reaches its top speed", 1, Hero.Flint, 2400, 500, 1, 400, 200, [new(90, Thrust: true)], []),
        new("a cruiser brakes until it stands still", 2, Hero.Wilma, 4790, 500, 0, 200, 50, [new(30, Brake: true), new(60, Brake: true, Left: true)], []),
        new("Vega is quicker", 0, Hero.Vega, 2400, 500, 0, 0, 0, [new(80, Thrust: true)], []),
        new("Bulk is slower", 1, Hero.Bulk, 2400, 500, 0, 0, 0, [new(50, Thrust: true)], []),
        new("a dash and what comes after it", 0, Hero.Vega, 2400, 300, 0.4, 0, 0, [new(40, Right: true), new(50)], [], Dash: true),
        new("a whistle slows down", 0, Hero.Magda, 2400, 500, 0, 300, 0, [new(40, Thrust: true)], [], Slow: true),
        new("a rock in the way", 0, Hero.Magda, 2400, 500, 0, 300, 20, [new(40)], [new(1, 2520, 510, -40, 0)]),
        new("a huge rock in the way", 2, Hero.Magda, 2400, 500, 0, 300, 20, [new(40, Thrust: true)], [new(0, 2550, 520, 10, -30)]),
        new("coming to rest in the own base", 0, Hero.Magda, 0, 0, 0, 200, 40, [new(40)], []),
        new("a joystick turns the ship the short way without thrust", 0, Hero.Magda, 2400, 500, 3, 100, 0, [new(40, Aim: -2.5)], []),
        new("a joystick far out turns and flies", 1, Hero.Vega, 2400, 500, 0, 0, 0, [new(90, Thrust: true, Aim: 2.5)], []),
        new("a joystick halfway out keeps half the speed", 0, Hero.Magda, 2400, 500, 0, 0, 0, [new(90, Thrust: true, Aim: 0.3, Push: 0.5)], []),
        new("pulling a joystick back slows down", 2, Hero.Flint, 2400, 500, 0, 450, 60, [new(50, Thrust: true, Aim: 0.1, Push: 0.3)], []),
        new("a dash with a joystick", 0, Hero.Vega, 2400, 300, 0.4, 0, 0, [new(80, Thrust: true, Aim: 1, Push: 0.4)], [], Dash: true),
        new("bouncing off the other base", 0, Hero.Magda, 0, 1, 0, 400, 30, [new(50, Thrust: true)], []),
    ];

    private static Flown Fly(Example flight)
    {
        var world = new World(Width, Height);
        var ship = world.AddShipInSpace(0);
        ship.Hero = flight.Hero;
        ship.SetLevel(flight.Level);
        // Where bases are depends on the world, so 0 means the own one and 1 left of the other one.
        var (x, y) = flight.X != 0 ? (flight.X, flight.Y) : flight.Y == 0 ? (world.Bases[0].X - 60, world.Bases[0].Y) : (world.Bases[1].X - 260, world.Bases[1].Y + 20);
        (ship.X, ship.Y, ship.Angle, ship.VelocityX, ship.VelocityY) = (x, y, flight.Angle, flight.Vx, flight.Vy);
        ship.InBase = flight is { X: 0, Y: 0 };
        if (flight.Dash) ship.Dash();
        if (flight.Slow) ship.SlowFor = 100;
        var start = (ship.VelocityX, ship.VelocityY);
        var (topSpeed, dashFor) = (ship.TopSpeed, ship.DashFor);
        for (var i = 0; i < flight.Rocks.Length; i++) world.AddRock(new Rock(i + 1, flight.Rocks[i].Size, flight.Rocks[i].X, flight.Rocks[i].Y, flight.Rocks[i].Vx, flight.Rocks[i].Vy));
        foreach (var leg in flight.Legs)
        {
            ship.Input = new ShipInput(leg.Left, leg.Right, leg.Thrust, leg.Brake, Aim: leg.Aim, Push: leg.Push);
            for (var i = 0; i < leg.Ticks; i++) world.Step(1.0 / 60);
        }
        return new(flight with { X = x, Y = y, Vx = start.VelocityX, Vy = start.VelocityY }, [.. world.Bases.Select(b => new { b.Side, b.X, b.Y, b.Radius })],
            new(ship.X, ship.Y, ship.Angle, ship.VelocityX, ship.VelocityY), topSpeed, dashFor);
    }

    [Fact]
    public void Ships_fly_like_in_the_shared_examples()
    {
        var flown = Examples.Select(Fly).ToList();
        if (Environment.GetEnvironmentVariable("UPDATE_FLIGHTS") == "1")
        {
            var folder = AppContext.BaseDirectory;
            while (!Directory.Exists(Path.Combine(folder, "testcases"))) folder = Path.GetDirectoryName(folder)!;
            File.WriteAllText(Path.Combine(folder, "testcases", "flight.json"), JsonSerializer.Serialize(flown, new JsonSerializerOptions(Json.Options) { WriteIndented = true }) + "\n");
            return;
        }
        var saved = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "flight.json"))).RootElement.EnumerateArray().ToList();
        Assert.Equal(flown.Count, saved.Count);
        foreach (var (now, then) in flown.Zip(saved))
        {
            var end = then.GetProperty("end").Deserialize<Place>(Json.Options)!;
            Assert.Equal(end.X, now.End.X, 6);
            Assert.Equal(end.Y, now.End.Y, 6);
            Assert.Equal(end.Angle, now.End.Angle, 6);
            Assert.Equal(end.Vx, now.End.Vx, 6);
            Assert.Equal(end.Vy, now.End.Vy, 6);
        }
    }

    [Fact]
    public void A_joystick_halfway_out_keeps_half_the_top_speed()
    {
        var ship = new World(Width, Height).AddShipInSpace(0);
        ship.Hero = Hero.Magda;
        ship.Input = new ShipInput(false, false, Thrust: true, Aim: 1, Push: 0.5);
        for (var i = 0; i < 300; i++) ship.Step(1.0 / 60, Width, Height);
        Assert.Equal(1, ship.Angle, 6);
        Assert.Equal(Ship.MaxSpeed / 2, Math.Sqrt(ship.VelocityX * ship.VelocityX + ship.VelocityY * ship.VelocityY), Ship.MaxSpeed * 0.01);
    }

    [Fact]
    public void A_joystick_first_turns_the_ship_around_and_then_thrusts()
    {
        var ship = new World(Width, Height).AddShipInSpace(0);
        (ship.Angle, ship.VelocityX, ship.VelocityY) = (0, 0, 0);
        ship.Input = new ShipInput(false, false, Thrust: true, Aim: Math.PI);
        for (var i = 0; i < 20; i++) ship.Step(1.0 / 60, Width, Height);
        Assert.Equal(0, ship.VelocityX);
        for (var i = 0; i < 60; i++) ship.Step(1.0 / 60, Width, Height);
        Assert.True(ship.VelocityX < -100);
    }

    [Fact]
    public void Odd_numbers_from_a_browser_do_no_harm()
    {
        Assert.Null(ShipInput.From(false, false, true, false, false, double.PositiveInfinity, 1).Aim);
        Assert.Equal(1, ShipInput.From(false, false, true, false, false, 7 * Math.PI, 40).Push);
        Assert.Equal(Math.PI, Math.Abs(ShipInput.From(false, false, true, false, false, 7 * Math.PI, null).Aim!.Value), 6);
        Assert.Equal(1, ShipInput.From(false, false, true, false, false, 0, double.NaN).Push);
    }
}
