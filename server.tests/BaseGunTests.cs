using Asteroids.Server.Game;
using Xunit.Abstractions;

namespace Asteroids.Server.Tests;

public class BaseGunTests
{
    private const double Tick = 1.0 / 60;
    private readonly World _world = new(3200, 1800, rules: new MatchRules { Opening = 0.1, BaseSafe = 0.5, BaseSalesEnd = 60, Length = 100 });
    private readonly Ship _comet;
    private readonly Ship _meteor;
    private readonly HomeBase _target;

    private readonly ITestOutputHelper output;

    public BaseGunTests(ITestOutputHelper output)
    {
        this.output = output;
        _comet = _world.AddShip(0)!;
        _meteor = _world.AddShip(1)!;
        _comet.Hero = _meteor.Hero = Hero.Bulk;
        _target = _world.Bases[1]; // At (2400, 900).
        Run(1);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    private void PutComet(double fromBase)
    {
        (_comet.X, _comet.Y, _comet.Angle) = (2400, 900 + fromBase, -Math.PI / 2);
        _world.Step(Tick);
    }

    [Fact]
    public void It_fires_at_opponents_who_come_close()
    {
        PutComet(650);
        Run(3);
        Assert.Empty(_world.Shots);
        Assert.Equal(100, _comet.Health);

        PutComet(500);
        Run(3);
        Assert.InRange(_comet.Health, 60, 90);
        Assert.Equal(0, _meteor.Score); // Nobody gets points for what a gun does.
    }

    [Fact]
    public void Whoever_attacks_from_far_away_is_fired_at_too()
    {
        PutComet(850);
        _comet.Input = new ShipInput(false, false, false, Fire: true);
        Run(3);
        Assert.True(_target.Shield < HomeBase.FirstShield);
        Assert.True(_comet.Health < 100);
    }

    [Fact]
    public void It_leaves_its_own_team_and_protected_ships_alone()
    {
        (_meteor.X, _meteor.Y) = (2400, 1300);
        Run(3);
        Assert.Equal(100, _meteor.Health);
        Assert.Empty(_world.Shots);

        PutComet(500);
        _comet.TakeDamage(1000);
        Run(Ship.RespawnSeconds + 0.1);
        PutComet(500);
        Assert.False(_comet.Solid);
        Run(1);
        Assert.Empty(_world.Shots);
    }

    [Fact]
    public void Better_guns_are_bought_one_step_at_a_time_until_the_best()
    {
        _meteor.Coins = 700;
        foreach (var (level, coins) in new[] { (2, 600), (3, 400), (4, 100) })
        {
            Assert.True(_world.Buy(_meteor, ShopItem.BaseGun));
            Assert.Equal((level, coins), (_target.Gun.Level, _meteor.Coins));
        }
        _meteor.Coins = 1000;
        Assert.False(_world.Buy(_meteor, ShopItem.BaseGun));
        Assert.Equal((1000, 1), (_meteor.Coins, _world.Bases[0].Gun.Level));

        PutComet(700);
        Run(1.5); // The laser hits at once, and only at this distance.
        Assert.Equal(60, _comet.Health);
        Assert.All(_world.Beams, beam => Assert.Equal(_target.Color, beam.Color));
        _target.Reset();
        Assert.Equal(1, _target.Gun.Level);
    }

    [Fact]
    public void It_costs_what_the_next_step_costs()
    {
        _meteor.Coins = 99;
        Assert.False(_world.Buy(_meteor, ShopItem.BaseGun));
        _meteor.Coins = 250;
        Assert.True(_world.Buy(_meteor, ShopItem.BaseGun));
        Assert.False(_world.Buy(_meteor, ShopItem.BaseGun));
        Assert.Equal(150, _meteor.Coins);
    }

    [Fact]
    public void The_base_of_an_empty_team_does_not_fire()
    {
        _world.RemoveShip(_meteor);
        PutComet(500);
        Run(3);
        Assert.Equal(100, _comet.Health);
    }

    [Fact]
    public void It_breaks_rocks_that_come_close_but_opponents_come_first_unless_a_rock_is_about_to_hit()
    {
        Assert.Equal(2, _world.Ships.Count);
        var passing = new Rock(1, 2, 2400 + 400, 900, 0, 1);
        _world.AddRock(passing);
        Run(2);
        Assert.False(passing.Alive);

        PutComet(500); // Below, and the rock is above.
        var far = new Rock(2, 0, 2400, 900 - 500, 0, 20);
        _world.AddRock(far);
        Run(3);
        Assert.Equal(far.Class.Hits * Shot.Damage, far.Health);
        Assert.True(_comet.Health < 100);

        var near = new Rock(3, 0, 2400, 900 - 240, 0, 40);
        _world.AddRock(near);
        Run(1.2);
        Assert.True(near.Health < near.Class.Hits * Shot.Damage);
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3), InlineData(4)]
    public void Every_shot_leaves_from_where_the_gun_points_and_it_stays_there_for_a_moment(int level)
    {
        var world = new World(3200, 1800, new Random(level), new MatchRules { Opening = 0.1, Length = 1000 });
        world.SetDifficulty(Difficulty.Easy); // Most shots miss.
        var ship = world.AddShip(0)!;
        world.AddShip(1);
        var home = world.Bases[1];
        for (var i = 1; i < level; i++) home.Gun.Upgrade();
        var known = new HashSet<object>();
        var (fired, held, angle) = (0, 0.0, 0.0);
        var directions = new List<double>();
        for (var i = 0; i < 90 / Tick; i++)
        {
            // In circles around the base, sometimes near and sometimes far.
            var (around, away) = (i * Tick * 0.8, 350 + 200 * Math.Sin(i * Tick));
            ship.TakeDamage(-1000);
            (ship.X, ship.Y, ship.VelocityX, ship.VelocityY) = (home.X + Math.Cos(around) * away, home.Y + Math.Sin(around) * away, -Math.Sin(around) * 0.8 * away, Math.Cos(around) * 0.8 * away);
            world.Step(Tick);
            foreach (var (it, x, y, way) in world.Shots.Where(s => s.Color == home.Color).Select(s => ((object)s, s.X, s.Y, Math.Atan2(s.VelocityY, s.VelocityX)))
                .Concat(world.Beams.Where(b => b.Color == home.Color).Select(b => ((object)b, b.X, b.Y, b.Angle))))
            {
                if (!known.Add(it)) continue;
                fired++;
                Assert.Equal(0, WrapMath.Delta(home.Gun.Angle, way, 2 * Math.PI), 6);
                Assert.InRange(Math.Abs(WrapMath.Delta(home.X, x, 3200) * -Math.Sin(way) + WrapMath.Delta(home.Y, y, 1800) * Math.Cos(way)), level == 2 ? 5.9 : 0, level == 2 ? 6.1 : 0.001);
                (held, angle) = (0.15, way);
                directions.Add(WrapMath.Delta(around, way, 2 * Math.PI));
            }
            if ((held -= Tick) > 0) Assert.Equal(0, WrapMath.Delta(angle, home.Gun.Angle, 2 * Math.PI), 6);
        }
        Assert.True(fired > 30, $"{fired} shots");
        Assert.Contains(directions, d => d < -0.15); // Misses on one side.
    }

    /// <summary>Fires at a ship that flies straight for ten minutes. Returns the share of shots that would hit it, and the damage they would do.</summary>
    private static (double Rate, double Damage) Practice(Difficulty difficulty, int level, double speed = 200)
    {
        var random = new Random(5);
        var gun = new BaseGun();
        for (var i = 1; i < level; i++) gun.Upgrade();
        var (fired, hits) = (0, 0);
        const double distance = 400;
        var flight = gun.Class.Shot is { } shot ? (distance - HomeBase.Size) / ShotClass.Of(shot).Speed : 0;
        for (var i = 0; i < 600 / Tick; i++)
        {
            if (gun.Step(Tick, (distance, 0, 0, speed), difficulty, random) is not { } angle) continue;
            fired++;
            if (Math.Abs(distance * Math.Tan(angle) - speed * flight) < 30) hits++;
        }
        return ((double)hits / fired, hits * gun.Class.Damage);
    }

    [Fact]
    public void A_ship_that_stands_still_is_hit_most_of_the_time_and_a_slow_one_more_often_than_a_fast_one()
    {
        foreach (var d in Enum.GetValues<Difficulty>())
        {
            var (still, slow, normal) = (Practice(d, 1, 0).Rate, Practice(d, 1, 60).Rate, Practice(d, 1).Rate);
            output.WriteLine($"near {d}: still {still:0.00}, slow {slow:0.00}, normal {normal:0.00}");
            Assert.InRange(still, 0.6, 1);
            Assert.True(still > slow && slow > normal);
        }
    }

    [Fact]
    public void Guns_hit_more_and_harder_with_each_step_and_on_harder_levels()
    {
        var results = Enumerable.Range(1, GunClass.Best).Select(level => Enum.GetValues<Difficulty>().Select(d => Practice(d, level)).ToList()).ToList();
        foreach (var row in results) output.WriteLine($"near {string.Join(", ", row.Select(r => $"{r.Rate:0.00} hit {r.Damage:0} damage"))}");
        for (var level = 0; level < GunClass.Best; level++)
        {
            foreach (var d in Enum.GetValues<Difficulty>()) Assert.Equal(GunSkill.AccuracyOf(d, level + 1), results[level][(int)d].Rate, 0.08);
            Assert.True(results[level][0].Damage < results[level][1].Damage && results[level][1].Damage < results[level][2].Damage);
            if (level > 0) Assert.All(results[level].Zip(results[level - 1]), pair => Assert.True(pair.First.Damage > pair.Second.Damage));
        }
    }
}
