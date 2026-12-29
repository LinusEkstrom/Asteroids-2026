namespace Asteroids.Server.Game;

/// <summary>The game rules. Knows nothing about networking and is not thread-safe; GameHost does the locking.</summary>
/// <param name="random">Decides where rocks and returning ships appear. Leave it out for a predictable world without rocks.</param>
public sealed class World(double width, double height, Random? random = null)
{
    public const int MaxShips = 8;
    public const double WaveDelay = 3.0; // seconds
    private const double SpawnRadius = 250;
    private const double SafeDistance = 350; // Kept free around rocks and ships that appear.
    private const int MaxRocksPerWave = 12;

    private readonly List<Ship> _ships = [];
    private readonly List<Shot> _shots = [];
    private readonly List<Rock> _rocks = [];
    private int _nextId = 1;
    private int _nextRockId = 1;
    private double _untilWave = WaveDelay;

    public double Width { get; } = width;
    public double Height { get; } = height;
    public long Tick { get; private set; }
    public IReadOnlyList<Ship> Ships => _ships;
    public IReadOnlyList<Shot> Shots => _shots;
    public IReadOnlyList<Rock> Rocks => _rocks;
    public int Wave { get; private set; }

    /// <summary>Adds a ship near the middle of the world, or returns null when the game is full.</summary>
    public Ship? AddShip()
    {
        if (_ships.Count >= MaxShips) return null;

        // The lowest free colour also decides the starting place, so ships never start on the same spot.
        var color = Enumerable.Range(0, MaxShips).First(c => _ships.All(s => s.Color != c));
        var (x, y) = StartingPlace(color);
        var ship = new Ship(_nextId++, color) { X = x, Y = y };
        _ships.Add(ship);
        return ship;
    }

    /// <summary>Gives a ship another color, unless that color doesn't exist or another ship has it.</summary>
    public bool TrySetColor(Ship ship, int color)
    {
        if (color is < 0 or >= MaxShips || _ships.Any(s => s != ship && s.Color == color)) return false;
        ship.Color = color;
        return true;
    }

    public void RemoveShip(Ship ship) => _ships.Remove(ship);

    public void Step(double seconds)
    {
        Tick++;
        foreach (var ship in _ships)
        {
            if (ship.Alive)
            {
                var wasProtected = !ship.Solid;
                ship.Step(seconds, Width, Height);
                if (wasProtected && ship.Solid && Targets().Any(t => t != ship && t.Solid && Room(t, ship.X, ship.Y) < ship.Radius))
                    ship.ExtendProtection(seconds);
            }
            else
            {
                ship.WaitForRespawn(seconds, () => random is null ? StartingPlace(ship.Color) : SafePlace(random, Targets()));
            }
        }

        for (var i = 0; i < _ships.Count; i++)
        for (var j = i + 1; j < _ships.Count; j++)
            Collisions.Bounce(_ships[i], _ships[j], Width, Height);

        foreach (var rock in _rocks)
        {
            rock.Step(seconds, Width, Height);
            foreach (var ship in _ships) Collisions.Bounce(ship, rock, Width, Height);
        }

        var targets = Targets();
        _shots.RemoveAll(shot => !shot.Step(seconds, targets, Width, Height));
        foreach (var ship in _ships)
        {
            if (ship.TryFire(seconds, Width, Height) is { } shot) _shots.Add(shot);
        }

        if (random is not null) UpdateRocks(random, seconds);
    }

    private void UpdateRocks(Random random, double seconds)
    {
        if (_ships.Count == 0)
        {
            // Nobody is playing, so the next player starts from the beginning.
            _rocks.Clear();
            Wave = 0;
            _untilWave = WaveDelay;
            return;
        }

        var broken = _rocks.Where(r => !r.Alive).ToList();
        _rocks.RemoveAll(r => !r.Alive);
        foreach (var rock in broken) _rocks.AddRange(rock.Split(() => _nextRockId++, random, Width, Height));

        if (_rocks.Count > 0) return;
        _untilWave -= seconds;
        if (_untilWave > 0) return;

        _untilWave = WaveDelay;
        Wave++;
        for (var i = 0; i < Math.Min(3 + Wave, MaxRocksPerWave); i++) _rocks.Add(NewRock(random));
    }

    private Rock NewRock(Random random)
    {
        var size = RockSize.All[0];
        var (x, y) = SafePlace(random, _ships);
        var direction = random.NextDouble() * 2 * Math.PI;
        var speed = size.MinSpeed + random.NextDouble() * (size.MaxSpeed - size.MinSpeed);
        return new Rock(_nextRockId++, 0, x, y, Math.Cos(direction) * speed, Math.Sin(direction) * speed);
    }

    /// <summary>A random place far from the things to avoid, or the best of many tries when the world is crowded.</summary>
    private (double X, double Y) SafePlace(Random random, IReadOnlyCollection<ITarget> avoid)
    {
        (double X, double Y) best = default;
        var most = double.MinValue;
        for (var tries = 0; tries < 200 && most < SafeDistance; tries++)
        {
            var (x, y) = (random.NextDouble() * Width, random.NextDouble() * Height);
            var room = avoid.Where(t => t.Solid).Select(t => Room(t, x, y)).DefaultIfEmpty(double.MaxValue).Min();
            if (room > most) (best, most) = ((x, y), room);
        }
        return best;
    }

    private ITarget[] Targets() => [.. _ships, .. _rocks];

    private double Room(ITarget target, double x, double y)
    {
        var dx = WrapMath.Delta(target.X, x, Width);
        var dy = WrapMath.Delta(target.Y, y, Height);
        return Math.Sqrt(dx * dx + dy * dy) - target.Radius;
    }

    private (double X, double Y) StartingPlace(int color)
    {
        var direction = Math.PI + color * 5 * (2 * Math.PI / MaxShips);
        return (WrapMath.Wrap(Width / 2 + Math.Cos(direction) * SpawnRadius, Width),
                WrapMath.Wrap(Height / 2 + Math.Sin(direction) * SpawnRadius, Height));
    }
}
