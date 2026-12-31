using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server;

// Everything sent over the WebSocket is JSON, with enums as numbers. client/src/protocol.ts describes the same messages.

public sealed record WelcomeMessage(int Id, double Width, double Height, int TickRate, IReadOnlyList<BaseState> Bases, IReadOnlyList<int> Prices,
    string Code, WorldSize Size, string? Address, string ScoreId, string? HostKey, bool Tutorial)
{
    public string Type => "welcome";
}

/// <summary>Radius is that of the shield, also while it is gone, because pages only hear it when they join.</summary>
public sealed record BaseState(int Side, double X, double Y, double Radius);

/// <summary>Left is how many seconds this phase has left, and BaseSafeFor how many until bases can be damaged.
/// Winner is a team, or null after a draw. OnlySide is the team that everyone is in, if the other one is empty.</summary>
public sealed record MatchState(int Number, MatchPhase Phase, double Left, double BaseSafeFor, bool BaseSales, int? Winner, int? OnlySide);

public sealed record BaseCondition(double Health, double MaxHealth, double Shield, double MaxShield, double Healing, double ShieldComing, bool UnderAttack, bool WorkPaused, GunState Gun, double WeakFor, DronesState Drones);

/// <summary>Installed tells whether the team has bought the system. Waiting is how many are still to be launched, the next one in NextIn seconds. Price is for each new drone, once it is installed.</summary>
public sealed record DronesState(bool Installed, int Waiting, double NextIn, int Most, int Price, IEnumerable<FighterState> Flying);

/// <summary>Level goes from 1, and NextPrice is null for the best gun.</summary>
public sealed record GunState(int Level, double Angle, double Range, int? NextPrice);

/// <summary>The neutral space station. ArrivesIn is in seconds, and Guns has where each of them points.</summary>
public sealed record StationState(double X, double Y, double Shield, double MaxShield, double Health, double MaxHealth, double ArrivesIn, bool Angry, IEnumerable<double> Guns, IEnumerable<FighterState> Stingers);
/// <summary>A Stinger of the station, or a drone of a base.</summary>
public sealed record FighterState(int Id, double X, double Y, double Angle, double Health, double MaxHealth);

/// <summary>StartsIn is how many seconds the waiting room is still open, or null when the game has started. Host is the ship of the player who can start it.
/// Computers is whether computer ships take the empty places, and Level goes from 1, easy, to 5, hard. MostHelp is the most help that the difficulty allows.</summary>
public sealed record RoomState(double? StartsIn, int Host, int TeamSize, bool Computers, int Level, HelpLevel MostHelp);

public sealed record StateMessage(long Tick, int Wave, double NextWaveIn, MatchState Match, StationState? Station, IReadOnlyList<BaseCondition> Bases, RoomState Room, IReadOnlyList<ShipState> Ships,
    IReadOnlyList<ShotState> Shots, IReadOnlyList<BeamState> Beams, IReadOnlyList<RockState> Rocks, IReadOnlyList<PickupState> Pickups, IReadOnlyList<CrashState> Crashes, IReadOnlyList<HoleState> Holes,
    IReadOnlyList<MonsterState> Monsters, TutorialState? Tutorial)
{
    public string Type => "state";
}

/// <summary>What a new player learns now, and where the arrow points, if anywhere. Null in ordinary games.</summary>
public sealed record TutorialState(TutorialStep Step, double? X, double? Y);

public sealed record ShipState(int Id, string Name, int Color, int Level, double X, double Y, double Angle, bool Thrust, bool Brake,
    double Health, double MaxHealth, double Shield, double RespawnIn, double ProtectedFor,
    int Score, int Coins, Weapon Weapon, IReadOnlyList<int> Ammunition,
    int Side, bool InBase, bool CanShop, int? UpgradePrice, double Upgrading, double ShieldComing, bool Computer,
    double Damage, int Kills, int Deaths, bool CanBuyStarters, bool Ready, IReadOnlyList<int> SavedHealth, IReadOnlyList<int> SavedShield,
    Hero Hero, double SkillReadyIn, bool Dashing, bool CanPickHero, int Experience, int HeroLevel, double BigReadyIn, bool Ghost, bool Umbrella, double Repairing, bool Slow,
    double Vx, double Vy, double TopSpeed, double DashFor, HelpLevel Help);

/// <summary>Answers a ping at once, so that the page knows how far away the server is.</summary>
public sealed record PongMessage(int Id)
{
    public string Type => "pong";
}

/// <summary>The wanted nickname is rude, so the player keeps the one from before.</summary>
public sealed record NameRefusedMessage
{
    public string Type => "nameRefused";
}

/// <summary>Vx and Vy are units per second, and Age is in seconds.</summary>
public sealed record ShotState(ShotKind Kind, int Color, double X, double Y, double Vx, double Vy, double Age);

public sealed record BeamState(int Color, double X, double Y, double Angle, double Length, double Age);

/// <summary>Value is what a coin is worth, or how much shield or health the pickup gives.</summary>
public sealed record PickupState(int Id, PickupKind Kind, int Value, double X, double Y, double Vx, double Vy, double Age, DropLevel Level);

/// <summary>A black hole.</summary>
public sealed record HoleState(double X, double Y, double Age);

/// <summary>Strength goes from 0 to 1, and Ships are the ids of those in it.</summary>
public sealed record CrashState(int Id, double X, double Y, double Strength, IReadOnlyList<int> Ships);

/// <summary>Size goes from 0, huge, to 3, tiny.</summary>
public sealed record RockState(int Id, int Size, double X, double Y, double Vx, double Vy, double Age, double Health, bool Thrown,
    double Glow, MonsterKind Inside);

/// <summary>Body is x and y for each part, with the head first. Trail is x, y and age for each burning spot. Side is the team that it helps while it is charmed. Size is the radius of its head, and Reach how far away it pulls things in, or 0.</summary>
public sealed record MonsterState(int Id, MonsterKind Kind, double X, double Y, double Angle, double Health, double MaxHealth, double Age, IReadOnlyList<double> Body,
    double WakesIn, IReadOnlyList<double> Trail, IReadOnlyList<StrikeState> Strikes, int? Side, double CharmedFor, bool Frozen, int Level, bool Resisted, double Size, double Reach);
public sealed record StrikeState(double Angle, double Length, double Age);

/// <summary>From the browser. Type "input" holds the pressed controls, with an aim in radians and a push from 0 to 1 from a joystick, "settings" the wanted color and how much help the player wants,
/// "name" the wanted nickname, which is refused when it is rude, "weapon" the wanted weapon, "team" the team to change to, "buy" something to buy in the base,
/// "hero" the wanted hero, "skill" uses its skill, or the big one when the item is 1, "use" a saved pickup, with its kind as the item, "ready" skips the rest of the results,
/// "start" ends the waiting, and "computers" fills the empty places with computer ships when the item is 1, or not when it is 0, and "level" sets how hard the game is, from 1 to 5.
/// "remove" takes the player with that ship out of the game. Only the first player can send those four.
/// "skip" leaves out a step of the tutorial, with the step as the item.
/// "logout" plays on without the account.
/// "ping" is answered with the same number.</summary>
public sealed record ClientMessage(string? Type, bool Left, bool Right, bool Thrust, bool Brake, bool Fire, int? Color, int? Weapon, int? Item, int? Team, int? Level, int? Hero, string? Name, int? Ship, double? Aim, double? Push, int? Help);

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static byte[] Write<T>(T message) => JsonSerializer.SerializeToUtf8Bytes(message, Options);
}
