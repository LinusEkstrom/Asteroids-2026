namespace Asteroids.Server.Game;

/// <summary>What a home base sells.</summary>
public enum ShopItem { Heavy, Laser, HomingMissile, ClusterBomb, Repair, Shield, ShipUpgrade, BaseHealing, BaseShield, StarterHeavy, StarterMissiles, StarterShield, BaseGun, Drones }

public static class Shop
{
    /// <summary>Ships must slow down to this before they can buy anything.</summary>
    public const double MaxSpeed = 60.0;

    public const double ShieldSold = 50;

    /// <summary>What one coin repairs. It takes a while, and what isn't used is paid back.</summary>
    public const double HealthPerCoin = 4;

    /// <summary>In coins, in the order of ShopItem. A repair costs at least this, and more the worse the damage. A gun costs more for each step, see GunClass, and so does a ship, see ShipClass. Missiles cost less when not all of them fit, and drones once the base has the system for them, see BaseDrones.</summary>
    public static readonly IReadOnlyList<int> Prices = [30, 100, 40, 80, 1, 40, 150, 75, 60, 10, 10, 15, 100, BaseDrones.SystemPrice];

    public const int StarterHeavyShots = 10;
    public const int StarterMissiles = 3;
    public const double StarterShield = 20;

    /// <summary>Buys something, or returns false and takes no coins when the ship can't buy it or has no use for it.</summary>
    /// <param name="home">The ship's base, if things for it are for sale now.</param>
    public static bool TryBuy(Ship ship, ShopItem item, HomeBase? home = null)
    {
        if (!ship.CanShop || !Enum.IsDefined(item)) return false;

        if (item == ShopItem.ShipUpgrade && (ship.UpgradePrice is null || ship.Upgrading > 0)) return false;
        if (item is ShopItem.Shield or ShopItem.StarterShield && ship.Shield + ship.ShieldComing >= Ship.MaxShield - 1e-9) return false;
        if (item == ShopItem.Repair && (ship.Health >= ship.MaxHealth || ship.Repairing > 0)) return false;

        if (item is ShopItem.StarterHeavy or ShopItem.StarterMissiles or ShopItem.StarterShield && !ship.CanBuyStarters) return false;
        if (item == ShopItem.BaseShield && home is not { HasRoomForShield: true }) return false;
        if (item == ShopItem.BaseHealing && home is not { Healing: <= 0, Health: < HomeBase.MaxHealth }) return false;

        // As many missiles as there is room for.
        var pack = item == ShopItem.HomingMissile ? WeaponClass.Of(Weapon.HomingMissile).Ammunition : StarterMissiles;
        var missiles = Math.Min(pack, ship.RoomFor(Weapon.HomingMissile));
        if (item is ShopItem.HomingMissile or ShopItem.StarterMissiles && missiles <= 0) return false;

        if (item == ShopItem.BaseGun && home?.Gun.NextPrice is null) return false;

        var drones = item == ShopItem.Drones ? home?.Drones.Offer(ship.Coins) : null;
        if (item == ShopItem.Drones && drones is null) return false;

        var price = item switch
        {
            ShopItem.BaseGun => home!.Gun.NextPrice!.Value,
            ShopItem.ShipUpgrade => ship.UpgradePrice!.Value,
            ShopItem.Drones => drones!.Value.Price,
            ShopItem.HomingMissile or ShopItem.StarterMissiles => (int)Math.Ceiling(Prices[(int)item] * missiles / (double)pack),
            _ => Prices[(int)item],
        };
        if (ship.Coins < price) return false;
        // Too few coins for a full repair still repair something.
        if (item == ShopItem.Repair) price = Math.Min(ship.Coins, (int)Math.Ceiling((ship.MaxHealth - ship.Health) / HealthPerCoin));
        ship.Coins -= price;
        switch (item)
        {
            case ShopItem.Heavy: ship.AddAmmunition(Weapon.Heavy); break;
            case ShopItem.Laser: ship.AddAmmunition(Weapon.Laser); break;
            case ShopItem.HomingMissile or ShopItem.StarterMissiles: ship.AddAmmunition(Weapon.HomingMissile, missiles); break;
            case ShopItem.ClusterBomb: ship.AddAmmunition(Weapon.ClusterBomb); break;
            case ShopItem.Shield: ship.LoadShield(ShieldSold, price); break;
            case ShopItem.Repair: ship.StartRepair(price); break;
            case ShopItem.BaseShield: home!.StartShield(); break;
            case ShopItem.BaseHealing: home!.StartHealing(); break;
            case ShopItem.BaseGun: home!.Gun.Upgrade(); break;
            case ShopItem.Drones: home!.Drones.Add(drones!.Value.Drones); break;
            case ShopItem.StarterHeavy: ship.AddAmmunition(Weapon.Heavy, StarterHeavyShots); break;
            case ShopItem.StarterShield: ship.LoadShield(StarterShield, price); break;
            case ShopItem.ShipUpgrade: ship.StartUpgrade(price); break;
        }
        return true;
    }
}
