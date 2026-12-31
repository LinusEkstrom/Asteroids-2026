using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class WaitingRoomTests
{
    private static readonly GameOptions Two = new(WorldSize.Small, 2, Difficulty.Easy);
    private readonly Lobby _lobby = new(new MatchRules { Waiting = 10 }, new ServerAddress(null), new HighScores(null));

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds * RunningGame.TickRate); i++) _lobby.Advance();
    }

    private int? StartsIn => _lobby.List().Single().StartsIn;

    /// <summary>The newest state that a player was sent.</summary>
    private static JsonElement StateFor(Player player)
    {
        JsonElement state = default;
        while (player.Outbox.Reader.TryRead(out var message)) state = JsonDocument.Parse(message).RootElement;
        return state;
    }

    /// <summary>For each team its players, and how many computer ships it has.</summary>
    private static string Teams(Player player)
    {
        var ships = StateFor(player).GetProperty("ships").EnumerateArray().ToList();
        return string.Join(" / ", new[] { 0, 1 }.Select(side =>
        {
            var team = ships.Where(s => s.GetProperty("side").GetInt32() == side).ToList();
            var computers = team.Count(s => s.GetProperty("computer").GetBoolean());
            return string.Join(" ", team.Where(s => !s.GetProperty("computer").GetBoolean()).Select(s => s.GetProperty("name").GetString()).Append($"+{computers}"));
        }));
    }

    [Fact]
    public void A_new_game_is_listed_while_it_waits_and_then_starts_by_itself_for_everyone()
    {
        var (game, ann) = _lobby.Create(Two, "Ann")!.Value;
        Assert.Equal(10, StartsIn);
        Run(6);
        Assert.Equal(4, StartsIn);
        var bo = game.Join(null, "Bo")!;
        Run(3.9);
        foreach (var player in new[] { ann, bo })
        {
            var state = StateFor(player);
            Assert.Equal(15, state.GetProperty("match").GetProperty("left").GetDouble()); // The world stands still,
            Assert.InRange(state.GetProperty("tick").GetInt64(), 590, 594); // but the clock doesn't.
            Assert.Equal(ann.Ship.Id, state.GetProperty("room").GetProperty("host").GetInt32());
        }
        Run(1.1);
        Assert.Null(StartsIn);
        Assert.Equal(14, StateFor(bo).GetProperty("match").GetProperty("left").GetDouble(), 0.11);
    }

    [Fact]
    public void Whoever_joins_while_the_shield_of_a_base_is_gone_hears_how_large_it_is_with_a_shield()
    {
        var lobby = new Lobby(new MatchRules { Waiting = 0, Opening = 0, BaseSafe = 0 }, new ServerAddress(null), new HighScores(null));
        var (game, ann) = lobby.Create(Two, "Ann")!.Value;
        lobby.Advance();
        lobby.Advance();
        game.Bases[1].TakeDamage(HomeBase.MaxShield, ann.Ship);
        Assert.Equal(0, game.Bases[1].Shield);

        Assert.True(game.Join(null, "Bo")!.Outbox.Reader.TryRead(out var welcome));
        foreach (var home in JsonDocument.Parse(welcome).RootElement.GetProperty("bases").EnumerateArray())
            Assert.Equal(HomeBase.Size, home.GetProperty("radius").GetDouble());
    }

    [Fact]
    public void Only_the_first_player_can_start_early_and_passes_that_on_when_leaving()
    {
        var (game, ann) = _lobby.Create(Two, "Ann")!.Value;
        var bo = game.Join(null, "Bo")!;
        game.StartNow(bo);
        Assert.NotNull(StartsIn);
        game.Leave(ann);
        Assert.Equal("Bo", _lobby.List()[0].Host);
        game.StartNow(bo);
        Assert.Null(StartsIn);
    }

    [Fact]
    public void The_match_starts_when_players_have_all_places()
    {
        var game = _lobby.Create(Two with { TeamSize = 1 }, "Ann")!.Value.Game;
        Assert.NotNull(StartsIn);
        Assert.NotNull(game.Join(0, "Bo"));
        Assert.Null(StartsIn);
        Assert.Null(game.Join(null, "Cleo"));
    }

    [Theory]
    [InlineData(0)] // In the waiting room,
    [InlineData(12)] // and in the opening of a match.
    public void Players_take_the_places_of_computers_and_give_them_back(double after)
    {
        var (game, ann) = _lobby.Create(Two, "Ann")!.Value;
        Run(after + 0.1);
        Assert.Equal("Ann +1 / +2", Teams(ann));

        var bo = game.Join(null, "Bo")!; // The team with the fewest players.
        Run(0.1);
        Assert.Equal("Ann +1 / Bo +1", Teams(ann));

        game.ChangeTeam(bo, 0);
        Run(0.1);
        Assert.Equal("Ann Bo +0 / +2", Teams(ann));

        var cleo = game.Join(0, "Cleo")!; // That team is full now.
        game.ChangeTeam(cleo, 0);
        Run(0.1);
        Assert.Equal("Ann Bo +0 / Cleo +1", Teams(ann));

        game.Leave(bo);
        Run(0.1);
        Assert.Equal("Ann +1 / Cleo +1", Teams(ann));

        game.SetComputers(cleo, false); // Only the first player can.
        Run(0.1);
        Assert.Equal("Ann +1 / Cleo +1", Teams(ann));
        game.SetComputers(ann, false);
        Run(0.1);
        Assert.Equal("Ann +0 / Cleo +0", Teams(ann));
        Assert.False(_lobby.List()[0].Computers);
    }

    [Fact]
    public void Nobody_can_change_team_during_a_match_but_again_after_it()
    {
        var lobby = new Lobby(new MatchRules { Waiting = 10, Opening = 5, Length = 20 }, new ServerAddress(null), new HighScores(null));
        void Run(double seconds) { for (var i = 0; i < Math.Round(seconds * RunningGame.TickRate); i++) lobby.Advance(); }
        var (game, ann) = lobby.Create(Two with { Computers = false }, "Ann")!.Value;
        Run(15.5);
        var (x, y) = (ann.Ship.X, ann.Ship.Y);
        game.ChangeTeam(ann, 1);
        Assert.Equal((0, x, y), (ann.Ship.Side, ann.Ship.X, ann.Ship.Y));

        Run(20); // The time is up, and everyone sees the results.
        Assert.Equal(2, StateFor(ann).GetProperty("match").GetProperty("phase").GetInt32());
        game.ChangeTeam(ann, 1);
        Assert.Equal(1, ann.Ship.Side);
    }

    [Fact]
    public void A_player_who_joins_during_a_match_takes_the_place_of_a_computer_and_gives_it_back()
    {
        var (game, ann) = _lobby.Create(Two, "Ann")!.Value;
        Run(30.1);
        var bo = game.Join(null, "Bo")!;
        Run(0.1);
        Assert.Equal("Ann +1 / Bo +1", Teams(ann));
        game.Leave(bo);
        Run(0.1);
        Assert.Equal("Ann +1 / +2", Teams(ann));
    }

    [Fact]
    public void The_first_player_can_remove_another_who_then_stays_out()
    {
        var (game, ann) = _lobby.Create(Two, "Ann")!.Value;
        var (away, friend) = (new Visitor("1.2.3.4", false), new Visitor("5.6.7.8", false));
        var bo = game.Join(null, "Bo", away)!;
        var cleo = game.Join(null, "Cleo", friend)!;
        game.Remove(cleo, bo.Ship.Id);
        game.Remove(ann, ann.Ship.Id);
        Assert.False(bo.Removed.Task.IsCompleted || ann.Removed.Task.IsCompleted);
        game.Remove(ann, bo.Ship.Id);
        Assert.True(bo.Removed.Task.IsCompleted);
        Assert.True(game.HasRemoved(away));
        Assert.False(game.HasRemoved(friend));

        // Another window on Ann's own computer can come back, or Ann couldn't either.
        var window = game.Join(null, "Window")!;
        game.Remove(ann, window.Ship.Id);
        Assert.True(window.Removed.Task.IsCompleted);
        Assert.False(game.HasRemoved(Visitor.Here));
    }

    [Fact]
    public void Whoever_made_the_game_is_first_again_after_reloading()
    {
        var (game, ann) = _lobby.Create(Two, "Ann")!.Value;
        Assert.True(ann.Outbox.Reader.TryRead(out var welcome));
        var key = JsonDocument.Parse(welcome).RootElement.GetProperty("hostKey").GetString();
        var bo = game.Join(null, "Bo")!;
        Assert.True(bo.Outbox.Reader.TryRead(out welcome));
        Assert.Equal(JsonValueKind.Null, JsonDocument.Parse(welcome).RootElement.GetProperty("hostKey").ValueKind);
        game.Leave(ann);
        Assert.Equal("Bo", _lobby.List()[0].Host);
        game.Join(null, "Cleo", hostKey: "guess");
        Assert.Equal("Bo", _lobby.List()[0].Host);
        game.Join(null, "Ann", hostKey: key);
        Assert.Equal("Ann", _lobby.List()[0].Host);
    }

    [Fact]
    public void Finding_a_game_joins_one_that_waits_or_makes_a_new_one()
    {
        var (first, _) = _lobby.FindOrCreate(Two, "Ann")!.Value;
        Assert.Same(first, _lobby.FindOrCreate(Two, "Bo")!.Value.Game);
        Run(11); // It has started.
        var (second, _) = _lobby.FindOrCreate(Two, "Cleo")!.Value;
        Assert.NotSame(first, second);
    }

    [Fact]
    public void Before_joining_you_see_how_much_help_the_difficulty_allows()
    {
        var (game, ann) = _lobby.Create(Two, "Ann")!.Value;
        var most = Enum.GetValues<Difficulty>().Select(d =>
        {
            game.SetDifficulty(ann, d);
            return game.Detail().MostHelp;
        });
        Assert.Equal([HelpLevel.Lots, HelpLevel.Lots, HelpLevel.Some, HelpLevel.Some, HelpLevel.None], most);
        game.SetComputers(ann, false); // Monsters are still as hard.
        Assert.Equal((HelpLevel.None, 5, false), (game.Detail().MostHelp, game.Detail().About.Level, game.Detail().About.Computers));
        game.SetDifficulty(game.Join(1, "Bo")!, Difficulty.Easy); // Only the first player can.
        Assert.Equal(5, game.Detail().About.Level);
    }

    [Fact]
    public void Before_joining_you_see_who_is_in_each_team()
    {
        var (game, _) = _lobby.Create(Two, "Ann")!.Value;
        Run(10.1);
        var (about, ships, mostHelp) = game.Detail();
        Assert.Equal(HelpLevel.Lots, mostHelp);
        Assert.Null(about.StartsIn);
        Assert.Equal(["Ann", "", "", ""], ships.OrderBy(s => s.Computer).Select(s => s.Name));
        Assert.Equal(2, ships.Count(s => s.Side == 1 && s.Computer));
    }

    [Fact]
    public void Whoever_has_just_picked_a_team_never_ends_up_in_the_other_one()
    {
        var (game, _) = _lobby.Create(Two, "Ann")!.Value;
        Run(10.1);
        Assert.Equal(0, game.Join(0, "Bo", fresh: true)!.Ship.Side);
        Assert.Null(game.Join(0, "Cleo", fresh: true));
        Assert.Equal(1, game.Join(1, "Cleo", fresh: true)!.Ship.Side);
        Assert.Equal(1, game.Join(0, "Dan")!.Ship.Side); // Anyone else gets a place wherever there is one.
    }

    [Fact]
    public async Task A_tab_that_comes_back_before_its_old_connection_has_ended_gets_the_same_ship()
    {
        var (game, ann) = _lobby.Create(Two, "Ann", tab: "tab of Ann")!.Value;
        var bo = game.Join(null, "Bo", tab: "tab of Bo")!;
        Run(10.1);
        bo.Ship.Score = 70;
        var back = game.Join(null, "Bo", tab: "tab of Bo")!;
        Assert.Same(bo.Ship, back.Ship);
        Assert.Equal("moved", await bo.Removed.Task);
        game.Leave(bo); // The old connection ends at last, and that changes nothing.
        Run(0.1);
        Assert.Equal(("Ann +1 / Bo +1", 70), (Teams(ann), back.Ship.Score));
    }

    [Fact]
    public void A_tab_that_picks_the_other_team_leaves_its_old_ship_to_a_computer()
    {
        var (game, ann) = _lobby.Create(Two, "Ann")!.Value;
        var bo = game.Join(1, "Bo", tab: "tab of Bo")!;
        Run(10.1);
        bo.Ship.Coins = 300;
        game.Join(0, "Bo", tab: "tab of Bo", fresh: true);
        Run(0.1);
        Assert.Equal("Ann Bo +0 / +2", Teams(ann));
        Assert.Equal((1, 300), (bo.Ship.Side, bo.Ship.Coins));
    }
}
