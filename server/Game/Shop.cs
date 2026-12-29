namespace Asteroids.Server.Game;

/// <summary>What a home base sells.</summary>
public enum ShopItem { Heavy, ShortLaser, LongLaser, ClusterBomb, Shield, Repair, Fighter, Cruiser, BaseShield, BaseHealing, StarterHeavy, StarterLaser, StarterShield, BaseGun }

public static class Shop
{
    /// <summary>Ships must slow down to this before they can buy anything.</summary>
    public const double MaxSpeed = 60.0;

    public const double ShieldSold = 50;

    /// <summary>What one coin repairs. It takes a while, and what isn't used is paid back.</summary>
    public const double HealthPerCoin = 4;

    /// <summary>In coins, in the order of ShopItem. A repair costs at least this, and more the worse the damage. A gun costs more for each step, see GunClass.</summary>
    public static readonly IReadOnlyList<int> Prices = [30, 50, 100, 80, 40, 1, 150, 400, 60, 75, 10, 10, 15, 100];

    public const int StarterHeavyShots = 10;
    public const int StarterLaserBeams = 3;
    public const double StarterShield = 20;

    /// <summary>Buys something, or returns false and takes no coins when the ship can't buy it or has no use for it.</summary>
    /// <param name="home">The ship's base, if things for it are for sale now.</param>
    public static bool TryBuy(Ship ship, ShopItem item, HomeBase? home = null)
    {
        if (!ship.CanShop || !Enum.IsDefined(item)) return false;

        // A ship that you own is yours to change back to for free. The Scout is everyone's first ship.
        if (item is ShopItem.Fighter or ShopItem.Cruiser && ship.Owns(LevelOf(item))) return false;
        if (item == ShopItem.Shield && ship.Shield >= Ship.MaxShield) return false;
        if (item == ShopItem.Repair && (ship.Health >= ship.MaxHealth || ship.Repairing > 0)) return false;

        if (item is ShopItem.StarterHeavy or ShopItem.StarterLaser or ShopItem.StarterShield && !ship.CanBuyStarters) return false;
        if (item == ShopItem.StarterShield && ship.Shield >= Ship.MaxShield) return false;
        if (item == ShopItem.BaseShield && home is not { HasRoomForShield: true }) return false;
        if (item == ShopItem.BaseHealing && home is not { Healing: <= 0, Health: < HomeBase.MaxHealth }) return false;

        if (item == ShopItem.BaseGun && home?.Gun.NextPrice is null) return false;

        var price = item == ShopItem.BaseGun ? home!.Gun.NextPrice!.Value : Prices[(int)item];
        if (ship.Coins < price) return false;
        // Too few coins for a full repair still repair something.
        if (item == ShopItem.Repair) price = Math.Min(ship.Coins, (int)Math.Ceiling((ship.MaxHealth - ship.Health) / HealthPerCoin));
        ship.Coins -= price;
        switch (item)
        {
            case ShopItem.Heavy: ship.AddAmmunition(Weapon.Heavy); break;
            case ShopItem.ShortLaser: ship.AddAmmunition(Weapon.ShortLaser); break;
            case ShopItem.LongLaser: ship.AddAmmunition(Weapon.LongLaser); break;
            case ShopItem.ClusterBomb: ship.AddAmmunition(Weapon.ClusterBomb); break;
            case ShopItem.Shield: ship.AddShield(ShieldSold); break;
            case ShopItem.Repair: ship.StartRepair(price); break;
            case ShopItem.BaseShield: home!.StartShield(); break;
            case ShopItem.BaseHealing: home!.StartHealing(); break;
            case ShopItem.BaseGun: home!.Gun.Upgrade(); break;
            case ShopItem.StarterHeavy: ship.AddAmmunition(Weapon.Heavy, StarterHeavyShots); break;
            case ShopItem.StarterLaser: ship.AddAmmunition(Weapon.ShortLaser, StarterLaserBeams); break;
            case ShopItem.StarterShield: ship.AddShield(StarterShield); break;
            case ShopItem.Fighter or ShopItem.Cruiser:
                ship.AddShip(LevelOf(item));
                ship.SetLevel(LevelOf(item));
                ship.Repair(); // A new ship has nothing wrong with it.
                break;
        }
        return true;
    }

    /// <summary>Changes to a ship that the player already owns.</summary>
    public static bool TrySwitch(Ship ship, int level)
    {
        if (!ship.CanShop || !ship.Owns(level)) return false;
        ship.SetLevel(level);
        return true;
    }

    private static int LevelOf(ShopItem item) => item == ShopItem.Fighter ? 1 : 2;
}
