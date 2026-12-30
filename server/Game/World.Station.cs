namespace Asteroids.Server.Game;

/// <summary>The part of the rules that is about the neutral space station.</summary>
public sealed partial class World
{
    /// <summary>The one that is there, or on its way. There is never more than one.</summary>
    public Station? Station { get; private set; }
    /// <summary>When the next one is announced, in seconds of the match, or null for the first one.</summary>
    private double? _nextStation;

    /// <summary>At the top of the world in the middle: equally far from both bases, and far from where the Star Kraken wakes up.</summary>
    internal Station AddStation() => Station = new Station(
        (Bases[0].X + Bases[1].X) / 2, WrapMath.Wrap(Bases[0].Y + Height / 2, Height), Difficulty);

    private void ForgetStation() => (Station, _nextStation) = (null, null);

    private void StepStation(Random random, double seconds)
    {
        if (rules is not null && Station is null && _phaseTime >= (_nextStation ?? rules.Station - Station.Arrives)) AddStation();
        if (Station is not { } station) return;

        foreach (var stinger in station.Stingers.Where(s => !s.Alive)) Reward(stinger, random);
        station.Step(this, seconds, random);
        if (!station.Alive)
        {
            Reward(station, random);
            Station = null;
            _nextStation = _phaseTime + (rules?.StationAgain ?? double.MaxValue) - Station.Arrives;
        }
        else if (station.Solid) KeepOff(station);
    }

    /// <summary>Ships and rocks bounce off it, without damage.</summary>
    private void KeepOff(Station station)
    {
        foreach (var ship in _ships.Where(s => s.Alive))
        {
            if (HomeBase.PushOut(station, station.Radius, ship.X, ship.Y, ship.VelocityX, ship.VelocityY, ship.Radius, Width, Height) is not { } moved) continue;
            (ship.X, ship.Y, ship.VelocityX, ship.VelocityY, var speed) = moved;
            Crashed(station, ship, speed);
        }
        foreach (var rock in _rocks.Where(r => r.Alive))
        {
            if (HomeBase.PushOut(station, station.Radius, rock.X, rock.Y, rock.VelocityX, rock.VelocityY, rock.Radius, Width, Height) is not { } moved) continue;
            (rock.X, rock.Y, rock.VelocityX, rock.VelocityY, var speed) = moved;
            Crashed(station, rock, speed);
        }
    }

    /// <summary>A shot from the station or a Stinger. It hits whatever is in its way.</summary>
    internal void FireNeutral(double x, double y, double angle, double damage)
    {
        var speed = ShotClass.Of(ShotKind.Basic).Speed;
        _shots.Add(new Shot(null, Station.NoTeam, Station.Color, WrapMath.Wrap(x, Width), WrapMath.Wrap(y, Height),
            Math.Cos(angle) * speed, Math.Sin(angle) * speed, ShotKind.Basic, damage));
    }

    private void Reward(Stinger stinger, Random random)
    {
        if (stinger.KilledBy is not { } killer) return;
        killer.Score += Stinger.Score;
        Teach(killer, Stinger.Experience);
        var angle = random.NextDouble() * 2 * Math.PI;
        _pickups.Add(new Pickup(_nextPickupId++, PickupKind.Coin, Stinger.Coins, stinger.X, stinger.Y, Math.Cos(angle) * 25, Math.Sin(angle) * 25));
    }

    /// <summary>All who helped learn from it, and what flies out is for whoever picks it up.</summary>
    private void Reward(Station station, Random random)
    {
        var reward = Station.Reward;
        if (station.KilledBy is { } killer) killer.Score += reward.Score;
        foreach (var ship in station.Helpers) ship.Learn(reward.Experience);

        var loot = Pickup.Loot(reward.Loot, random).ToList();
        for (var i = 0; i < loot.Count; i++) Fling(loot[i].Kind, loot[i].Value, 2 * Math.PI * i / loot.Count, 60);
        const int coin = 10;
        var coins = reward.Coins / coin;
        for (var i = 0; i < coins; i++) Fling(PickupKind.Coin, coin, 2 * Math.PI * (i + 0.5) / coins, 125);

        void Fling(PickupKind kind, int value, double angle, double away) =>
            _pickups.Add(new Pickup(_nextPickupId++, kind, value, WrapMath.Wrap(station.X + Math.Cos(angle) * away, Width), WrapMath.Wrap(station.Y + Math.Sin(angle) * away, Height),
                Math.Cos(angle) * 14, Math.Sin(angle) * 14));
    }

    /// <summary>What shots, beams and thrown rocks can hit of it.</summary>
    private IEnumerable<ITarget> StationTargets => Station is { Solid: true } station ? [station, .. station.Stingers] : [];
}
