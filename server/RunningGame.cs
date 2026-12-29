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

/// <summary>What a player chooses for a new game.</summary>
/// <param name="TeamSize">Places in each team.</param>
/// <param name="Computers">How good the computer ships in the empty places are, or null to leave the places empty.</param>
public sealed record GameOptions(WorldSize Size, int TeamSize, Difficulty? Computers)
{
    /// <summary>Numbers come from the browser, so anything that doesn't exist becomes something that does. Computers is 0 for none, and then goes from 1, easy.</summary>
    public static GameOptions From(int? size, int? teamSize, int? computers) => new(
        (WorldSize)Math.Clamp(size ?? 0, 0, 2), Math.Clamp(teamSize ?? 2, 1, World.MaxShips / 2),
        Math.Clamp(computers ?? 1, 0, 3) is > 0 and var level ? (Difficulty)(level - 1) : null);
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
    private double _untilStart;
    private long _ticks;

    /// <param name="code">Names the game in links.</param>
    /// <param name="address">Where others on the network reach the server, or null when they can't.</param>
    public RunningGame(string code, GameOptions options, MatchRules rules, string? address, HighScores scores)
    {
        (Code, _options, _address, _scores, _untilStart) = (code, options, address, scores, rules.Waiting);
        var (width, height) = WorldSizes.Of(options.Size);
        _world = new World(width, height, new Random(), rules);
        SetComputers(options.Computers);
    }

    private readonly string? _address;
    private readonly HighScores _scores;
    public string Code { get; }
    /// <summary>Whether players gather for the first match. The world stands still until then.</summary>
    private bool IsWaiting => _untilStart > 0;
    private int Places => 2 * _world.TeamSize;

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
            if (_players.Count == Places) _untilStart = 0; // Nobody else can come.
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
        _scores.Add(new(ship.Name, ship.Color, ship.Score, ship.Kills, _options.Size, _world.FillsPlaces ? _world.Difficulty : null, DateTime.UtcNow, Code, _world.MatchNumber, ship.Id));
    }

    public GameSummary Summarize()
    {
        lock (_lock)
            return new(Code, _players.FirstOrDefault()?.Ship.Name ?? "", _options.Size, _world.FillsPlaces ? _world.Difficulty : null, _players.Count, Places,
                IsWaiting ? (int)Math.Ceiling(_untilStart) : null);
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

    public void SetHero(Player player, Hero hero)
    {
        lock (_lock) _world.SetHero(player.Ship, hero);
    }

    public void UseSkill(Player player, bool big)
    {
        lock (_lock)
            if (IsWaiting) return;
            else if (big) _world.UseBigSkill(player.Ship);
            else _world.UseSkill(player.Ship);
    }

    public void SetName(Player player, string name)
    {
        lock (_lock) player.Ship.Name = name;
    }

    public void ChangeTeam(Player player, int team)
    {
        lock (_lock) _world.ChangeSide(player.Ship, team);
    }

    /// <summary>Sets how good the computer ships in the empty places are, or null for none. Everyone shares the game, so any player can change this.</summary>
    public void SetComputers(Difficulty? difficulty)
    {
        lock (_lock)
        {
            if (difficulty is { } wanted) _world.SetDifficulty(wanted);
            _world.SetTeams(_options.TeamSize, fillPlaces: difficulty is not null);
        }
    }

    /// <summary>Ends the wait for others. Only the player who has been here the longest can, and that is normally who made the game.</summary>
    public void StartNow(Player player)
    {
        lock (_lock)
            if (_players.FirstOrDefault() == player) _untilStart = 0;
    }

    public void Buy(Player player, ShopItem item)
    {
        lock (_lock)
            if (!IsWaiting) _world.Buy(player.Ship, item);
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
            if (IsWaiting) _untilStart -= 1.0 / TickRate;
            else
            {
                var before = _world.Phase;
                _world.Step(1.0 / TickRate);
                if (_world.Phase == MatchPhase.Results && before != MatchPhase.Results) _players.ForEach(HandIn);
            }
            if (++_ticks % TicksPerState != 0) return;

            var state = Json.Write(Describe(_world, new(IsWaiting ? Math.Round(_untilStart, 1) : null, _players[0].Ship.Id, _world.TeamSize, _world.FillsPlaces ? _world.Difficulty : null)));
            foreach (var player in _players) player.Outbox.Writer.TryWrite(state);
        }
    }

    private static StateMessage Describe(World world, RoomState room) => new(world.Tick, world.Wave, Math.Round(world.NextWaveIn, 1),
        new MatchState(world.MatchNumber, world.Phase, Math.Round(world.PhaseLeft, 1), Math.Round(world.BaseSafeFor, 1), world.BaseSales, world.Winner, world.OnlySide),
        [.. world.Bases.Select(b => new BaseCondition(Math.Round(b.Health, 1), HomeBase.MaxHealth, Math.Round(b.Shield, 1), HomeBase.FirstShield, HomeBase.MaxShield, Math.Round(b.Healing), Math.Round(b.ShieldComing), b.UnderAttack, b.WorkPaused,
            new GunState(b.Gun.Level, Math.Round(b.Gun.Angle, 3), b.Gun.Class.Range, b.Gun.NextPrice), Math.Round(b.WeakFor, 1)))],
        room,
        [.. world.Ships.Select(s => new ShipState(s.Id, s.Name, s.Color, s.Level, Math.Round(s.X, 2), Math.Round(s.Y, 2), Math.Round(s.Angle, 4),
            s.Input.Thrust, s.Input.Brake && (s.VelocityX != 0 || s.VelocityY != 0),
            Math.Round(s.Health, 1), s.MaxHealth, Math.Round(s.Shield, 1), Math.Round(s.RespawnIn, 2), Math.Round(s.ProtectedFor, 2),
            s.Score, s.Coins, s.Weapon, s.Ammunition,
            s.Side, s.InBase, s.CanShop, s.Owned, world.IsComputer(s),
            Math.Round(s.DamageDone), s.Kills, s.Deaths, s.CanBuyStarters, s.Ready, s.SavedHealth, s.SavedShield, s.Hero, Math.Round(s.SkillReadyIn, 1), s.DashFor > 0, s.CanPickHero,
            s.Experience, s.HeroLevel, Math.Round(s.BigReadyIn, 1), s.GhostFor > 0, s.UmbrellaFor > 0, Math.Round(s.Repairing, 1), s.SlowFor > 0))],
        [.. world.Shots.Select(s => new ShotState(s.Kind, s.Color, Math.Round(s.X, 2), Math.Round(s.Y, 2),
            Math.Round(s.VelocityX, 1), Math.Round(s.VelocityY, 1), Math.Round(s.Age, 3)))],
        [.. world.Beams.Select(b => new BeamState(b.Color, Math.Round(b.X, 2), Math.Round(b.Y, 2), Math.Round(b.Angle, 4), b.Length, Math.Round(b.Age, 3)))],
        [.. world.Rocks.Select(r => new RockState(r.Id, r.Size, Math.Round(r.X, 1), Math.Round(r.Y, 1),
            Math.Round(r.VelocityX, 1), Math.Round(r.VelocityY, 1), Math.Round(r.Age, 3), r.Health, r.ThrownBy is not null,
            r.Hides is null ? 0 : MonsterSkill.Of(world.Difficulty).Glow, r.Hides ?? 0))],
        [.. world.Pickups.Select(p => new PickupState(p.Id, p.Kind, p.Value, Math.Round(p.X, 1), Math.Round(p.Y, 1),
            Math.Round(p.VelocityX, 1), Math.Round(p.VelocityY, 1), Math.Round(p.Age, 3), p.Level))],
        [.. world.Crashes.Select(c => new CrashState(c.Id, Math.Round(c.X), Math.Round(c.Y), Math.Round(c.Strength, 2), c.Ships))],
        [.. world.Holes.Select(h => new HoleState(Math.Round(h.X), Math.Round(h.Y), Math.Round(h.Age, 2)))],
        [.. world.Monsters.Select(m => new MonsterState(m.Id, m.Kind, Math.Round(m.X, 1), Math.Round(m.Y, 1), Math.Round(m.Angle, 3), Math.Round(m.Health), m.MaxHealth, Math.Round(m.Age, 2),
            [.. m.Parts.SelectMany(p => new[] { Math.Round(p.X), Math.Round(p.Y) })], Math.Round(m.WakesIn, 1),
            [.. m.Trail.SelectMany(e => new[] { Math.Round(e.X), Math.Round(e.Y), Math.Round(m.Age - e.LitAt, 2) })],
            [.. m.Strikes.Select(s => new StrikeState(Math.Round(s.Angle, 3), Math.Round(s.Length), Math.Round(s.Age, 2)))], m.Friend?.Side, Math.Round(m.CharmedFor, 1), m.FrozenFor > 0, m.Level, m.ResistedFor > 0))]);
}
