namespace Asteroids.Server.Game;

/// <summary>The game rules. Knows nothing about networking and is not thread-safe; GameHost does the locking.</summary>
public sealed class World(double width, double height)
{
    public const int MaxShips = 8;
    private const double SpawnRadius = 250;

    private readonly List<Ship> _ships = [];
    private readonly List<Shot> _shots = [];
    private int _nextId = 1;

    public double Width { get; } = width;
    public double Height { get; } = height;
    public long Tick { get; private set; }
    public IReadOnlyList<Ship> Ships => _ships;
    public IReadOnlyList<Shot> Shots => _shots;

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
                ship.Step(seconds, Width, Height);
            }
            else if (ship.WaitForRespawn(seconds))
            {
                var (x, y) = StartingPlace(ship.Color);
                ship.Respawn(x, y);
            }
        }

        for (var i = 0; i < _ships.Count; i++)
        for (var j = i + 1; j < _ships.Count; j++)
            Collisions.Bounce(_ships[i], _ships[j], Width, Height);

        _shots.RemoveAll(shot => !shot.Step(seconds, _ships, Width, Height));
        foreach (var ship in _ships)
        {
            if (ship.TryFire(seconds, Width, Height) is { } shot) _shots.Add(shot);
        }
    }

    private (double X, double Y) StartingPlace(int color)
    {
        var direction = Math.PI + color * 5 * (2 * Math.PI / MaxShips);
        return (WrapMath.Wrap(Width / 2 + Math.Cos(direction) * SpawnRadius, Width),
                WrapMath.Wrap(Height / 2 + Math.Sin(direction) * SpawnRadius, Height));
    }
}
