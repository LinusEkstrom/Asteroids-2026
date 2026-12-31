using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class GulperTests
{
    private const double Tick = 1.0 / 60;
    private readonly Random _random = new(1);
    private readonly World _world = new(4800, 2700, new Random(1));
    private readonly Ship _ship;

    public GulperTests()
    {
        _world.SetDifficulty(Difficulty.Hard);
        _ship = _world.AddShipInSpace(0);
        (_ship.X, _ship.Y) = (2400, 1350);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    /// <summary>One in the corner of the world that is awake, and has eaten this many ships.</summary>
    private GravityGulper AddAwake(int ships = 0)
    {
        var gulper = (GravityGulper)_world.AddMonster(MonsterKind.Gulper, 0, 0, _random);
        while (gulper.WakesIn > 0) gulper.Step(_world, 1, _random);
        for (var i = 0; i < ships; i++) Feed(gulper);
        return gulper;
    }

    private void Feed(GravityGulper gulper)
    {
        var meal = _world.AddShipInSpace(1);
        (meal.X, meal.Y) = (gulper.X + 5, gulper.Y);
        gulper.Step(_world, Tick, _random);
        Assert.False(meal.Alive);
        _world.RemoveShip(meal);
    }

    private double Away(GravityGulper gulper) => _world.Room(gulper.Parts[0], _ship.X, _ship.Y) + gulper.Parts[0].Radius;

    [Fact]
    public void It_does_nothing_while_it_sleeps()
    {
        var gulper = _world.AddMonster(MonsterKind.Gulper, 0, 0, _random);
        (_ship.X, _ship.Y) = (200, 0);
        gulper.TakeDamage(500, _ship);
        Run(2);
        Assert.Equal((200, gulper.MaxHealth), (_ship.X, gulper.Health));
    }

    [Theory]
    [InlineData(300, 0)]
    [InlineData(-200, -200)] // Across both edges of the world.
    public void A_ship_that_drifts_near_is_pulled_in_and_destroyed_whatever_shield_it_has(double x, double y)
    {
        var gulper = AddAwake();
        (_ship.X, _ship.Y, _ship.Shield, _ship.Coins) = (WrapMath.Wrap(x, 4800), WrapMath.Wrap(y, 2700), 100, 40);
        for (var i = 0; i < 5 / Tick && _ship.Alive; i++) _world.Step(Tick);
        Assert.False(_ship.Alive);
        Assert.Equal(GravityGulper.ShipMeal, gulper.Meals);
    }

    public static TheoryData<Hero, int, int> AllShips()
    {
        var all = new TheoryData<Hero, int, int>();
        foreach (var hero in Enum.GetValues<Hero>())
            for (var level = 0; level < ShipClass.Levels.Length; level++)
                foreach (var eaten in new[] { 0, 5 }) all.Add(hero, level, eaten);
        return all;
    }

    [Theory]
    [MemberData(nameof(AllShips))]
    public void Every_ship_gets_away_from_the_outer_part_with_full_thrust(Hero hero, int level, int eaten)
    {
        var gulper = AddAwake(eaten);
        _ship.Hero = hero;
        _ship.SetLevel(level);
        (_ship.X, _ship.Y, _ship.Angle, _ship.Input) = (gulper.PullReach * 0.7, 0, 0, new ShipInput(false, false, Thrust: true));
        for (var i = 0; i < 6 / Tick && Away(gulper) < gulper.PullReach; i++) _world.Step(Tick);
        Assert.True(_ship.Alive && Away(gulper) >= gulper.PullReach);
    }

    [Fact]
    public void Nobody_gets_away_from_right_outside_the_mouth()
    {
        AddAwake();
        (_ship.X, _ship.Y, _ship.Angle, _ship.Input) = (90, 0, 0, new ShipInput(false, false, Thrust: true));
        Run(2);
        Assert.False(_ship.Alive);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void The_basic_gun_beats_it_from_outside_the_pull(int eaten)
    {
        var gulper = AddAwake(eaten);
        (_ship.X, _ship.Y, _ship.Angle, _ship.Input) = (gulper.PullReach + 60, 0, Math.PI, new ShipInput(false, false, false, Fire: true));
        for (var i = 0; i < 90 / Tick && gulper.Alive; i++) _world.Step(Tick);
        Assert.False(gulper.Alive);
        Assert.Equal((100, _ship), (_ship.Health, gulper.KilledBy));
    }

    [Fact]
    public void Rocks_and_ships_make_it_stronger_up_to_a_limit()
    {
        var gulper = AddAwake();
        var before = (gulper.MaxHealth, gulper.PullReach, gulper.Parts[0].Radius, Pull: gulper.PullAt(200, Difficulty.Hard));
        var rock = new Rock(1, 0, 200, 0, 0, 60);
        _world.AddRock(rock);
        Run(2.5); // Before the first wave.
        Assert.True(rock.Eaten);
        Assert.Empty(_world.Rocks);
        Assert.Equal(1, gulper.Meals);
        Assert.Equal(before.MaxHealth + 120, gulper.Health);
        Assert.True(gulper.PullReach > before.PullReach && gulper.Parts[0].Radius > before.Radius && gulper.PullAt(200, Difficulty.Hard) > before.Pull);

        for (var i = 0; i < 8; i++) Feed(gulper);
        Assert.Equal((GravityGulper.MostMeals, before.MaxHealth + 1200), (gulper.Meals, gulper.MaxHealth));
        // After that a meal only heals.
        gulper.TakeDamage(500, _ship);
        Feed(gulper);
        Assert.Equal((GravityGulper.MostMeals, gulper.MaxHealth - 260), (gulper.Meals, gulper.Health));
    }

    [Fact]
    public void What_it_swallows_comes_out_again_when_it_is_beaten()
    {
        var gulper = AddAwake();
        _world.AddPickup(new Pickup(900, PickupKind.Coin, 25, 150, 0, 0, 0));
        _world.AddPickup(new Pickup(901, PickupKind.Shield, 100, 0, 150, 0, 0));
        Run(3);
        Assert.Empty(_world.Pickups);
        gulper.TakeDamage(5000, _ship);
        _world.Step(Tick);
        Assert.Equal(120, _world.Pickups.Where(p => p.Kind == PickupKind.Coin).Sum(p => p.Value)); // In tens.
        Assert.Equal(6, _world.Pickups.Count(p => p.Kind != PickupKind.Coin));
    }

    [Fact]
    public void Other_monsters_are_swallowed_too_but_a_thrown_rock_hits_it()
    {
        var gulper = AddAwake();
        _world.AddMonster(MonsterKind.Worm, 120, 0, _random);
        Run(1.7); // The first wave of rocks comes after 3 seconds.
        Assert.Equal(gulper, Assert.Single(_world.Monsters));
        Assert.Equal(1, gulper.Meals);

        var rock = new Rock(1, 3, 300, 0, 0, 0); // Leaves no pieces to eat.
        rock.Throw(_ship, -HeroClass.ThrowSpeed, 0);
        _world.AddRock(rock);
        Run(1);
        Assert.Equal((1, gulper.MaxHealth - HeroClass.ThrowDamage), (gulper.Meals, gulper.Health));
    }

    [Fact]
    public void A_whistle_stops_the_pull_for_a_moment()
    {
        var gulper = AddAwake();
        (_ship.X, _ship.Y) = (300, 0);
        gulper.Freeze(1);
        Run(0.9);
        Assert.Equal(300, _ship.X);
        Run(0.5);
        Assert.True(_ship.X < 300);
    }

    [Theory]
    [InlineData(3200, 1800)]
    [InlineData(6400, 3600)]
    public void It_comes_once_and_far_from_both_bases(double width, double height)
    {
        var world = new World(width, height, new Random(3), new MatchRules { Opening = 0, Gulper = 40 });
        world.AddShip(0);
        world.AddShip(1);
        while (world.Phase != MatchPhase.Playing) world.Step(Tick);
        while (world.PhaseLeft > 900 - 9) world.Step(Tick);
        Assert.DoesNotContain(world.Monsters, m => m is GravityGulper);
        while (world.PhaseLeft > 900 - 11) world.Step(Tick);
        var gulper = Assert.IsType<GravityGulper>(Assert.Single(world.Monsters));
        Assert.InRange(gulper.WakesIn, 28, 30);
        const double mostReach = 620;
        Assert.All(world.Bases, home => Assert.True(world.Room(home, gulper.X, gulper.Y) > mostReach + 200));
        while (world.PhaseLeft > 900 - 45) world.Step(Tick);
        gulper.TakeDamage(5000, world.Ships[0]);
        while (world.PhaseLeft > 900 - 60) world.Step(Tick);
        Assert.DoesNotContain(world.Monsters, m => m is GravityGulper);
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Mild)]
    [InlineData(Difficulty.Moderate)]
    [InlineData(Difficulty.Tough)]
    [InlineData(Difficulty.Hard)]
    public void Computers_keep_out_of_its_mouth(Difficulty difficulty)
    {
        var (deaths, beaten) = (0, 0);
        for (var seed = 0; seed < 4; seed++)
        {
            var world = new World(4800, 2700, new Random(seed));
            world.SetDifficulty(difficulty);
            world.SetComputers(1, 1);
            world.AddShip(0);
            var pilot = world.Ships.First(world.IsComputer);
            var gulper = (GravityGulper)world.AddMonster(MonsterKind.Gulper, 0, 0, new Random(seed));
            while (gulper.WakesIn > 0) gulper.Step(world, 1, _random);
            (pilot.X, pilot.Y, pilot.InBase) = (800, 0, false);
            for (var i = 0; i < 60 / Tick && gulper.Alive; i++)
            {
                var alive = pilot.Alive;
                world.Step(Tick);
                if (alive && !pilot.Alive && world.Room(gulper.Parts[0], pilot.X, pilot.Y) < 0) deaths++;
            }
            if (!gulper.Alive) beaten++;
        }
        Assert.Equal(0, deaths);
        // Easy ones leave it alone.
        Assert.Equal(difficulty != Difficulty.Easy, beaten > 0);
    }
}
