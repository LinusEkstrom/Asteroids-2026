namespace Asteroids.Server.Game;

/// <summary>
/// A huge round mouth, as far from both bases as possible. It never moves, but pulls in everything that comes close, and whatever ends up in the mouth is gone.
/// Each rock, ship and monster that it eats makes it stronger. It can't reach far, so shoot it from outside the pull, and keep its food away.
/// </summary>
public sealed class GravityGulper : Monster
{
    public const double Sleeps = 30;          // seconds from the warning until it wakes up
    public const double FirstReach = 480;     // of the pull
    private const double ReachPerMeal = 14;
    private const double FullHealth = 1800;
    private const double HealthPerMeal = 120;
    private const double FirstSize = 52;
    private const double SizePerMeal = 3;
    /// <summary>It gets no stronger after this many, but still heals from what it eats.</summary>
    public const double MostMeals = 10;
    /// <summary>What a ship or another monster is worth. A huge rock is one meal, and each size after that half of the one before.</summary>
    public const double ShipMeal = 2;
    private const double MonsterMeal = 1;

    // Units per second, per second. In the outer third every ship can get away with full thrust, however much it has eaten.
    private const double EdgePull = 80;
    private const double MiddlePull = 900;
    private const double PullPerMeal = 0.04;  // more in the middle, as a share
    private const double RockSpeed = 380;     // units per second, at most
    private const int CoinsPerMeal = 10;
    private const int MostKept = 6;

    private readonly MonsterPart[] _parts;
    private readonly double _healthPerMeal;
    private readonly List<(PickupKind Kind, int Value)> _kept = [];
    private int _coins;

    public GravityGulper(int id, double x, double y, Difficulty difficulty) : base(id, x, y, FullHealth * MonsterSkill.Of(difficulty).Health)
    {
        _healthPerMeal = HealthPerMeal * MonsterSkill.Of(difficulty).Health;
        _parts = [new MonsterPart(this, FirstSize)];
    }

    public override MonsterKind Kind => MonsterKind.Gulper;
    public override int Level => 5;
    public override MonsterReward Reward => new(Experience: 300, Score: 500, Coins: 100 + (int)(Meals * CoinsPerMeal) + _coins, DropLevel.Rare, DropLevel.Rare, DropLevel.Good, DropLevel.Good, DropLevel.Good);
    public override IReadOnlyList<MonsterPart> Parts => _parts;
    public override double WakesIn => Math.Max(0, Sleeps - Age);

    /// <summary>What has made it stronger so far, from 0 to MostMeals.</summary>
    public double Meals { get; private set; }
    /// <summary>How far away it pulls.</summary>
    public override double PullReach => FirstReach + ReachPerMeal * Meals;
    /// <summary>Power-ups that it has swallowed. They come out again when it is beaten.</summary>
    public IReadOnlyList<(PickupKind Kind, int Value)> Kept => _kept;
    /// <summary>What is this near its middle is swallowed.</summary>
    private double Mouth => _parts[0].Radius * 0.8;

    /// <summary>How hard it pulls at a distance, in units per second, per second.</summary>
    public double PullAt(double distance, Difficulty difficulty)
    {
        if (distance >= PullReach) return 0;
        var near = 1 - distance / PullReach;
        return (EdgePull + MiddlePull * (1 + PullPerMeal * Meals) * near * near) * MonsterSkill.Of(difficulty).Speed;
    }

    private void Eat(double meals)
    {
        var grows = Math.Min(meals, MostMeals - Meals);
        Meals += grows;
        MaxHealth += grows * _healthPerMeal;
        Heal(meals * _healthPerMeal);
        _parts[0].Radius = FirstSize + SizePerMeal * Meals;
    }

    protected override void Move(World world, MonsterSkill skill, double seconds, Random random)
    {
        if (WakesIn > 0) return;

        foreach (var ship in world.Ships.Where(s => s.Solid))
        {
            var (dirX, dirY, distance) = Inwards(world, ship.X, ship.Y);
            var pull = PullAt(distance, world.Difficulty);
            if (pull <= 0) continue;
            ship.VelocityX += dirX * pull * seconds;
            ship.VelocityY += dirY * pull * seconds;
            if (distance >= Mouth) continue;
            ship.TakeDamage(double.MaxValue);
            Eat(ShipMeal);
        }

        // A thrown rock hits it instead of being eaten.
        foreach (var rock in world.Rocks.Where(r => r is { Alive: true, ThrownBy: null }))
        {
            var (dirX, dirY, distance) = Inwards(world, rock.X, rock.Y);
            var pull = PullAt(distance, world.Difficulty);
            if (pull <= 0) continue;
            // It bends their way until they fly straight in, or they could circle around it for ever.
            var (needX, needY) = (dirX * RockSpeed - rock.VelocityX, dirY * RockSpeed - rock.VelocityY);
            var need = Math.Max(1, Math.Sqrt(needX * needX + needY * needY));
            var step = Math.Min(need, pull * seconds);
            rock.VelocityX += needX / need * step;
            rock.VelocityY += needY / need * step;
            if (distance >= Mouth) continue;
            rock.Eat();
            Eat(Math.Pow(0.5, rock.Size));
        }

        foreach (var pickup in world.Pickups.Where(p => !p.Taken))
        {
            var (dirX, dirY, distance) = Inwards(world, pickup.X, pickup.Y);
            var pull = PullAt(distance, world.Difficulty);
            if (pull <= 0) continue;
            pickup.Drag(dirX * pull * seconds, dirY * pull * seconds);
            if (distance >= Mouth) continue;
            pickup.Taken = true;
            if (pickup.Kind == PickupKind.Coin) _coins += pickup.Value;
            else if (_kept.Count < MostKept) _kept.Add((pickup.Kind, pickup.Value));
        }

        foreach (var monster in world.Monsters.Where(m => m is { Alive: true, WakesIn: <= 0 } and not (GravityGulper or StarKraken)))
        {
            var (dirX, dirY, distance) = Inwards(world, monster.X, monster.Y);
            // They steer by themselves, so it drags them along instead.
            var speed = PullAt(distance, world.Difficulty) / 2;
            if (speed <= 0) continue;
            monster.Drag(world, dirX * speed * seconds, dirY * speed * seconds);
            if (distance >= Mouth) continue;
            monster.TakeDamage(double.MaxValue, null);
            Eat(MonsterMeal);
        }
    }

    /// <summary>The direction to its middle, and how far away that is.</summary>
    private (double X, double Y, double Distance) Inwards(World world, double x, double y)
    {
        var (dx, dy) = Towards(world, x, y);
        var distance = Math.Sqrt(dx * dx + dy * dy);
        return distance < 1 ? (0, 0, distance) : (-dx / distance, -dy / distance, distance);
    }
}
