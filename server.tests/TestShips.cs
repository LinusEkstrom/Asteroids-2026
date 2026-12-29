using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

internal static class TestShips
{
    /// <summary>Adds a ship that points up and isn't sheltered by its base. The test puts it where it wants.</summary>
    public static Ship AddShipInSpace(this World world, int? side = null)
    {
        var ship = world.AddShip(side)!;
        ship.Angle = -Math.PI / 2;
        ship.InBase = false;
        return ship;
    }
}
