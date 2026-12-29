namespace Asteroids.Server.Game;

/// <summary>The game rules. Knows nothing about networking and is not thread-safe; GameHost does the locking.</summary>
public sealed class World(double width, double height)
{
    public const int MaxShips = 8;
    private const double SpawnRadius = 250;

    private readonly List<Ship> _ships = [];
    private int _nextId = 1;

    public double Width { get; } = width;
    public double Height { get; } = height;
    public long Tick { get; private set; }
    public IReadOnlyList<Ship> Ships => _ships;

    /// <summary>Adds a ship near the middle of the world, or returns null when the game is full.</summary>
    public Ship? AddShip()
    {
        if (_ships.Count >= MaxShips) return null;

        // The lowest free colour also decides the starting place, so ships never start on the same spot.
        var color = Enumerable.Range(0, MaxShips).First(c => _ships.All(s => s.Color != c));
        var direction = Math.PI + color * 5 * (2 * Math.PI / MaxShips);
        var ship = new Ship(_nextId++, color)
        {
            X = WrapMath.Wrap(Width / 2 + Math.Cos(direction) * SpawnRadius, Width),
            Y = WrapMath.Wrap(Height / 2 + Math.Sin(direction) * SpawnRadius, Height),
        };
        _ships.Add(ship);
        return ship;
    }

    public void RemoveShip(Ship ship) => _ships.Remove(ship);

    public void Step(double seconds)
    {
        Tick++;
        foreach (var ship in _ships) ship.Step(seconds, Width, Height);
    }
}
