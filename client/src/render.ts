import { drawBeam, drawShot, Explosions } from './effects.ts';
import type { Scene } from './interpolation.ts';
import { drawPickup } from './pickups.ts';
import type { ShipState } from './protocol.ts';
import { drawRock, ROCK_RADIUS } from './rocks.ts';
import { COLORS, drawShip } from './ships.ts';
import { Space } from './space.ts';
import { delta } from './wrap.ts';

/** Everyone sees this much of the world, whatever the size of their screen. */
const VIEW = { width: 1600, height: 900 };

export class Renderer {
  private readonly canvas: HTMLCanvasElement;
  private readonly world: { width: number; height: number };
  private readonly ctx: CanvasRenderingContext2D;
  private readonly space: Space;
  private readonly explosions = new Explosions();
  /** When each ship and rock last lost health or shield, and what it had left. */
  private readonly hits = new Map<string, { left: number; at: number }>();

  constructor(canvas: HTMLCanvasElement, world: { width: number; height: number }) {
    this.canvas = canvas;
    this.world = world;
    this.ctx = canvas.getContext('2d')!;
    this.space = new Space(world);
  }

  draw({ ships, shots, beams, rocks, pickups }: Scene, ownId: number, now: number): void {
    const own = ships.find((s) => s.id === ownId);
    if (!own) return;
    const { ctx, canvas, world } = this;

    const width = Math.round(canvas.clientWidth * devicePixelRatio);
    const height = Math.round(canvas.clientHeight * devicePixelRatio);
    if (canvas.width !== width || canvas.height !== height) {
      canvas.width = width;
      canvas.height = height;
    }
    ctx.save();
    ctx.fillStyle = '#000';
    ctx.fillRect(0, 0, width, height);

    // From here on, (0, 0) is the middle of the screen and one unit is one world unit.
    const scale = Math.min(width / VIEW.width, height / VIEW.height);
    ctx.setTransform(scale, 0, 0, scale, width / 2, height / 2);
    ctx.beginPath();
    ctx.rect(-VIEW.width / 2, -VIEW.height / 2, VIEW.width, VIEW.height);
    ctx.clip();
    this.space.draw(ctx, own, VIEW, now);

    // Everything is placed by its shortest distance from our own ship. That is the whole wrapping trick.
    const place = (x: number, y: number): [number, number] => [delta(own.x, x, world.width), delta(own.y, y, world.height)];

    this.explosions.watchRocks(rocks, now);
    for (const rock of rocks) {
      const [x, y] = place(rock.x, rock.y);
      const hit = this.wasJustHit(`rock ${rock.id}`, rock.health, now);
      const reach = ROCK_RADIUS[rock.size]! * 1.3;
      if (Math.abs(x) > VIEW.width / 2 + reach || Math.abs(y) > VIEW.height / 2 + reach) continue;
      ctx.save();
      ctx.translate(x, y);
      drawRock(ctx, rock, now, hit);
      ctx.restore();
    }
    for (const pickup of pickups) {
      ctx.save();
      ctx.translate(...place(pickup.x, pickup.y));
      drawPickup(ctx, pickup, now);
      ctx.restore();
    }
    for (const beam of beams) {
      ctx.save();
      ctx.translate(...place(beam.x, beam.y));
      drawBeam(ctx, beam);
      ctx.restore();
    }
    for (const shot of shots) {
      ctx.save();
      ctx.translate(...place(shot.x, shot.y));
      drawShot(ctx, shot);
      ctx.restore();
    }
    for (const ship of ships) {
      this.explosions.watch(ship, now);
      if (ship.health <= 0 && !ship.ghost) continue;
      const [x, y] = place(ship.x, ship.y);
      if (Math.abs(x) > VIEW.width / 2 || Math.abs(y) > VIEW.height / 2) {
        this.drawPointer(x, y, ship);
        continue;
      }
      ctx.save();
      ctx.translate(x, y);
      ctx.rotate(ship.angle);
      // Compare shares of full health, because changing to another kind of ship changes the number too.
      const hit = this.wasJustHit(`ship ${ship.id}`, ship.health / ship.maxHealth + ship.shield, now);
      drawShip(ctx, { ...ship, hit }, now);
      ctx.restore();
    }
    this.explosions.draw(ctx, now, place);
    ctx.restore();
  }

  private wasJustHit(key: string, left: number, now: number): boolean {
    const before = this.hits.get(key);
    const hit = before !== undefined && left < before.left - 0.005;
    const at = hit ? now : (before?.at ?? -Infinity);
    this.hits.set(key, { left, at });
    return now - at < 180;
  }

  /** An arrow at the edge of the view, pointing at a ship too far away to see. */
  private drawPointer(x: number, y: number, ship: ShipState): void {
    const { ctx } = this;
    const fit = Math.min((VIEW.width / 2 - 30) / Math.abs(x), (VIEW.height / 2 - 30) / Math.abs(y));
    ctx.save();
    ctx.translate(x * fit, y * fit);
    ctx.rotate(Math.atan2(y, x));
    ctx.fillStyle = COLORS[ship.color % COLORS.length]!.value;
    ctx.beginPath();
    ctx.moveTo(12, 0);
    ctx.lineTo(-8, 9);
    ctx.lineTo(-8, -9);
    ctx.fill();
    ctx.restore();
  }
}
