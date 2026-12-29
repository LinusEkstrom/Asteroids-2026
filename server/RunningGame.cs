using System.Threading.Channels;
using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>One connected browser: its ship, and the messages waiting to be sent to it.</summary>
public sealed class Player(Ship ship)
{
    public Ship Ship { get; } = ship;
    /// <summary>The last match whose score has been handed in for the high scores.</summary>
    public int ScoredMatch { get; set; }

    // A slow connection skips old states instead of holding up the game for everyone else.
    public Channel<byte[]> Outbox { get; } = Channel.CreateBounded<byte[]>(
        new BoundedChannelOptions(8) { FullMode = BoundedChannelFullMode.DropOldest });
}

/// <summary>What a player chooses for a new game. That player starts in the first team.</summary>
public sealed record GameOptions(WorldSize Size, Difficulty Difficulty, int Teammates, int Opponents)
{
    /// <summary>Numbers come from the browser, so anything that doesn't exist becomes something that does.</summary>
    public static GameOptions From(int? size, int? difficulty, int? teammates, int? opponents) => new(
        (WorldSize)Math.Clamp(size ?? 0, 0, 2), (Difficulty)Math.Clamp(difficulty ?? 0, 0, 2),
        Math.Clamp(teammates ?? 0, 0, World.MaxShips - 1), Math.Clamp(opponents ?? 0, 0, World.MaxShips - 1));
}

/// <summary>A game that people play right now. It is the only place that touches its world.</summary>
public sealed class RunningGame
{
    public const int TickRate = 60;
    private const int TicksPerState = 3; // 20 state messages per second

    private readonly Lock _lock = new();
    private readonly World _world;
    private readonly List<Player> _players = [];
    private readonly GameOptions _options;
    private double _emptyFor;

    /// <param name="code">Names the game in links.</param>
    /// <param name="address">Where others on the network reach the server, or null when they can't.</param>
    public RunningGame(string code, string host, GameOptions options, MatchRules rules, string? address, HighScores scores)
    {
        (Code, Host, _options, _address, _scores) = (code, host, options, address, scores);
        var (width, height) = WorldSizes.Of(options.Size);
        _world = new World(width, height, new Random(), rules);
        _world.SetDifficulty(options.Difficulty);
        _world.SetComputers(0, options.Teammates);
        _world.SetComputers(1, options.Opponents);
    }

    private readonly string? _address;
    private readonly HighScores _scores;
    public string Code { get; }
    /// <summary>The nickname of whoever started it, which can be empty.</summary>
    public string Host { get; }

    /// <summary>Seconds since the last player left, or 0 while someone plays.</summary>
    public double EmptyFor { get { lock (_lock) return _emptyFor; } }

    /// <summary>Adds a player, or returns null when the game is full.</summary>
    public Player? Join(int? team, string name)
    {
        lock (_lock)
        {
            if (_world.AddShip(team) is not { } ship) return null;
            ship.Name = name;
            var player = new Player(ship);
            player.Outbox.Writer.TryWrite(Json.Write(new WelcomeMessage(ship.Id, _world.Width, _world.Height, TickRate,
                [.. _world.Bases.Select(b => new BaseState(b.Side, b.X, b.Y, b.Radius))], Shop.Prices, Code, _options.Size, _address)));
            _players.Add(player);
            _emptyFor = 0;
            return player;
        }
    }

    public void Leave(Player player)
    {
        lock (_lock)
        {
            HandIn(player); // Leaving early counts too.
            _players.Remove(player);
            _world.RemoveShip(player.Ship);
        }
    }

    /// <summary>Offers what a player reached in this match to the high scores, once.</summary>
    private void HandIn(Player player)
    {
        if (player.ScoredMatch == _world.MatchNumber) return;
        player.ScoredMatch = _world.MatchNumber;
        var ship = player.Ship;
        _scores.Add(new(ship.Name, ship.Color, ship.Score, ship.Kills, _options.Size, _world.Difficulty, DateTime.UtcNow, Code, _world.MatchNumber, ship.Id));
    }

    public GameSummary Summarize()
    {
        lock (_lock)
            return new(Code, Host, _options.Size, _world.Difficulty, _players.Count, _world.Ships.Count - _players.Count, World.MaxShips);
    }

    public void SetInput(Player player, ShipInput input)
    {
        lock (_lock) player.Ship.Input = input;
    }

    public void SelectWeapon(Player player, Weapon weapon)
    {
        lock (_lock) player.Ship.SelectWeapon(weapon);
    }

    public void SetColor(Player player, int color)
    {
        lock (_lock) _world.TrySetColor(player.Ship, color);
    }

    public void SetName(Player player, string name)
    {
        lock (_lock) player.Ship.Name = name;
    }

    public void ChangeTeam(Player player, int team)
    {
        lock (_lock) _world.ChangeSide(player.Ship, team);
    }

    /// <summary>Everyone shares the game, so any player can change this.</summary>
    public void SetComputers(int? team, int? count, int? difficulty)
    {
        lock (_lock)
        {
            if (difficulty is { } wanted) _world.SetDifficulty((Difficulty)wanted);
            if (team is { } side && count is { } number) _world.SetComputers(side, number);
        }
    }

    public void Buy(Player player, ShopItem item)
    {
        lock (_lock) _world.Buy(player.Ship, item);
    }

    /// <summary>Uses a saved shield or health pickup.</summary>
    public void UseSaved(Player player, PickupKind kind)
    {
        lock (_lock)
            if (_world.Phase != MatchPhase.Results) player.Ship.UseSaved(kind);
    }

    public void SetReady(Player player)
    {
        lock (_lock) player.Ship.Ready = true;
    }

    public void SwitchShip(Player player, int level)
    {
        lock (_lock) Shop.TrySwitch(player.Ship, level);
    }

    /// <summary>Moves the game one tick on. Nothing happens while nobody plays.</summary>
    public void Advance()
    {
        lock (_lock)
        {
            if (_players.Count == 0)
            {
                _emptyFor += 1.0 / TickRate;
                return;
            }
            var before = _world.Phase;
            _world.Step(1.0 / TickRate);
            if (_world.Phase == MatchPhase.Results && before != MatchPhase.Results) _players.ForEach(HandIn);
            if (_world.Tick % TicksPerState != 0) return;

            var state = Json.Write(Describe(_world));
            foreach (var player in _players) player.Outbox.Writer.TryWrite(state);
        }
    }

    private static StateMessage Describe(World world) => new(world.Tick, world.Wave, Math.Round(world.NextWaveIn, 1),
        new MatchState(world.MatchNumber, world.Phase, Math.Round(world.PhaseLeft, 1), Math.Round(world.BaseSafeFor, 1), world.BaseSales, world.Winner, world.OnlySide),
        [.. world.Bases.Select(b => new BaseCondition(Math.Round(b.Health, 1), HomeBase.MaxHealth, Math.Round(b.Shield, 1), HomeBase.FirstShield, HomeBase.MaxShield, Math.Round(b.Healing), Math.Round(b.ShieldComing),
            new GunState(b.Gun.Level, Math.Round(b.Gun.Angle, 3), b.Gun.Class.Range, b.Gun.NextPrice)))],
        world.WantedComputers, world.Difficulty,
        [.. world.Ships.Select(s => new ShipState(s.Id, s.Name, s.Color, s.Level, Math.Round(s.X, 2), Math.Round(s.Y, 2), Math.Round(s.Angle, 4),
            s.Input.Thrust, s.Input.Brake && (s.VelocityX != 0 || s.VelocityY != 0),
            Math.Round(s.Health, 1), s.MaxHealth, Math.Round(s.Shield, 1), Math.Round(s.RespawnIn, 2), Math.Round(s.ProtectedFor, 2),
            s.Score, s.Coins, s.Weapon, s.Ammunition,
            s.Side, s.InBase, s.CanShop, s.Owned, world.IsComputer(s),
            Math.Round(s.DamageDone), s.Kills, s.CanBuyStarters, s.Ready, s.SavedHealth, s.SavedShield))],
        [.. world.Shots.Select(s => new ShotState(s.Kind, s.Color, Math.Round(s.X, 2), Math.Round(s.Y, 2),
            Math.Round(s.VelocityX, 1), Math.Round(s.VelocityY, 1), Math.Round(s.Age, 3)))],
        [.. world.Beams.Select(b => new BeamState(b.Color, Math.Round(b.X, 2), Math.Round(b.Y, 2), Math.Round(b.Angle, 4), b.Length, Math.Round(b.Age, 3)))],
        [.. world.Rocks.Select(r => new RockState(r.Id, r.Size, Math.Round(r.X, 1), Math.Round(r.Y, 1),
            Math.Round(r.VelocityX, 1), Math.Round(r.VelocityY, 1), Math.Round(r.Age, 3), r.Health))],
        [.. world.Pickups.Select(p => new PickupState(p.Id, p.Kind, p.Value, Math.Round(p.X, 1), Math.Round(p.Y, 1),
            Math.Round(p.VelocityX, 1), Math.Round(p.VelocityY, 1), Math.Round(p.Age, 3)))]);
}
