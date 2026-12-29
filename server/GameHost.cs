using System.Diagnostics;
using System.Threading.Channels;
using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>One connected browser: its ship, and the messages waiting to be sent to it.</summary>
public sealed class Player(Ship ship)
{
    public Ship Ship { get; } = ship;

    // A slow connection skips old states instead of holding up the game for everyone else.
    public Channel<byte[]> Outbox { get; } = Channel.CreateBounded<byte[]>(
        new BoundedChannelOptions(8) { FullMode = BoundedChannelFullMode.DropOldest });
}

/// <summary>Runs the game loop and is the only place that touches the world.</summary>
public sealed class GameHost(ILogger<GameHost> logger, MatchRules rules) : BackgroundService
{
    public const int TickRate = 60;
    private const int TicksPerState = 3; // 20 state messages per second

    private readonly Lock _lock = new();
    private readonly World _world = new(3200, 1800, new Random(), rules);
    private readonly List<Player> _players = [];

    /// <summary>Adds a player, or returns null when the game is full.</summary>
    public Player? Join(int? team)
    {
        lock (_lock)
        {
            if (_world.AddShip(team) is not { } ship) return null;
            var player = new Player(ship);
            player.Outbox.Writer.TryWrite(Json.Write(new WelcomeMessage(ship.Id, _world.Width, _world.Height, TickRate,
                [.. _world.Bases.Select(b => new BaseState(b.Side, b.X, b.Y, b.Radius))], Shop.Prices)));
            _players.Add(player);
            logger.LogInformation("Player {Id} joined, {Count} in the game", ship.Id, _players.Count);
            return player;
        }
    }

    public void Leave(Player player)
    {
        lock (_lock)
        {
            _players.Remove(player);
            _world.RemoveShip(player.Ship);
            logger.LogInformation("Player {Id} left, {Count} in the game", player.Ship.Id, _players.Count);
        }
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

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        // Timers are imprecise, especially on Windows, so the clock decides how many ticks are due.
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(5));
        var clock = Stopwatch.StartNew();
        long done = 0;

        while (await timer.WaitForNextTickAsync(stopping))
        {
            var due = (long)(clock.Elapsed.TotalSeconds * TickRate);
            // After a long pause, such as the laptop sleeping, carry on instead of catching up.
            if (due - done > TickRate / 4) done = due - 1;

            for (; done < due; done++)
            {
                lock (_lock) Advance();
            }
        }
    }

    private void Advance()
    {
        _world.Step(1.0 / TickRate);
        if (_world.Tick % TicksPerState != 0 || _players.Count == 0) return;

        var state = Json.Write(Describe(_world));
        foreach (var player in _players) player.Outbox.Writer.TryWrite(state);
    }

    private static StateMessage Describe(World world) => new(world.Tick, world.Wave, Math.Round(world.NextWaveIn, 1),
        new MatchState(world.MatchNumber, world.Phase, Math.Round(world.PhaseLeft, 1), Math.Round(world.BaseSafeFor, 1), world.BaseSales, world.Winner, world.OnlySide),
        [.. world.Bases.Select(b => new BaseCondition(Math.Round(b.Health, 1), HomeBase.MaxHealth, Math.Round(b.Shield, 1), HomeBase.FirstShield, HomeBase.MaxShield, Math.Round(b.Healing), Math.Round(b.ShieldComing),
            new GunState(b.Gun.Level, Math.Round(b.Gun.Angle, 3), b.Gun.Class.Range, b.Gun.NextPrice)))],
        world.WantedComputers, world.Difficulty,
        [.. world.Ships.Select(s => new ShipState(s.Id, s.Color, s.Level, Math.Round(s.X, 2), Math.Round(s.Y, 2), Math.Round(s.Angle, 4),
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
