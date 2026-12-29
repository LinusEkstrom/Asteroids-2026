import { drawBase, drawHomePointer } from './base.ts';
import { drawBeam, drawShot, Explosions } from './effects.ts';
import type { Scene } from './interpolation.ts';
import { drawPickup } from './pickups.ts';
import type { BaseState, ShipState } from './protocol.ts';
import { drawRock, ROCK_RADIUS } from './rocks.ts';
import { COLORS, drawShip } from './ships.ts';
import { Space } from './space.ts';
import { TEAMS } from './teams.ts';
import { viewFor } from './view.ts';
import { delta } from './wrap.ts';

export class Renderer {
  private readonly canvas: HTMLCanvasElement;
  private readonly world: { width: number; height: number; bases: BaseState[] };
  private readonly ctx: CanvasRenderingContext2D;
  private readonly space: Space;
  /** The size of what we see, in world units. */
  private view = viewFor(16, 9);
  /** Where our base, or the house that points to it, was last drawn. */
  private home: { x: number; y: number; radius: number } | null = null;
  private readonly explosions = new Explosions();
  /** When each ship and rock last lost health or shield, and what it had left. */
  private readonly hits = new Map<string, { left: number; at: number }>();

  constructor(canvas: HTMLCanvasElement, world: { width: number; height: number; bases: BaseState[] }) {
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
    const view = this.view = viewFor(width, height);
    const scale = width / view.width;
    ctx.setTransform(scale, 0, 0, scale, width / 2, height / 2);
    this.space.draw(ctx, own, view, now);

    // Everything is placed by its shortest distance from our own ship. That is the whole wrapping trick.
    const place = (x: number, y: number): [number, number] => [delta(own.x, x, world.width), delta(own.y, y, world.height)];

    for (const base of world.bases) {
      const [x, y] = place(base.x, base.y);
      if (Math.abs(x) > view.width / 2 + base.radius || Math.abs(y) > view.height / 2 + base.radius + 30) continue;
      ctx.save();
      ctx.translate(x, y);
      drawBase(ctx, base, base.side === own.side, now);
      ctx.restore();
    }
    this.explosions.watchRocks(rocks, now);
    for (const rock of rocks) {
      const [x, y] = place(rock.x, rock.y);
      const hit = this.wasJustHit(`rock ${rock.id}`, rock.health, now);
      const reach = ROCK_RADIUS[rock.size]! * 1.3;
      if (Math.abs(x) > view.width / 2 + reach || Math.abs(y) > view.height / 2 + reach) continue;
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
      if (Math.abs(x) > view.width / 2 || Math.abs(y) > view.height / 2) {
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
      if (ship.id !== ownId) this.drawTeamMark(x, y, ship);
    }
    this.explosions.draw(ctx, now, place);
    const home = world.bases.find((b) => b.side === own.side);
    if (home) {
      const [x, y] = place(home.x, home.y);
      const fit = Math.min((view.width / 2 - 34) / Math.abs(x), (view.height / 2 - 34) / Math.abs(y));
      this.home = fit < 1 ? { x: x * fit, y: y * fit, radius: 26 } : { x, y, radius: home.radius };
      if (fit < 1) {
        ctx.save();
        ctx.translate(x * fit, y * fit);
        drawHomePointer(ctx, Math.atan2(y, x), own.side);
        ctx.restore();
      }
    }
    ctx.restore();
  }

  /** Whether a point in the window is on our own base, or on the house that points to it. */
  isHome(clientX: number, clientY: number): boolean {
    if (!this.home) return false;
    const scale = this.canvas.clientWidth / this.view.width;
    const x = (clientX - this.canvas.clientWidth / 2) / scale;
    const y = (clientY - this.canvas.clientHeight / 2) / scale;
    return Math.hypot(x - this.home.x, y - this.home.y) < this.home.radius;
  }

  /** A small triangle over other ships, in the color of their team. */
  private drawTeamMark(x: number, y: number, ship: ShipState): void {
    const { ctx } = this;
    ctx.save();
    ctx.translate(x, y - 46);
    ctx.fillStyle = TEAMS[ship.side]!.color;
    ctx.beginPath();
    ctx.moveTo(0, 7);
    ctx.lineTo(-7, -4);
    ctx.lineTo(7, -4);
    ctx.fill();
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
    const fit = Math.min((this.view.width / 2 - 30) / Math.abs(x), (this.view.height / 2 - 30) / Math.abs(y));
    ctx.save();
    ctx.translate(x * fit, y * fit);
    ctx.rotate(Math.atan2(y, x));
    ctx.fillStyle = COLORS[ship.color % COLORS.length]!.value;
    ctx.strokeStyle = TEAMS[ship.side]!.color;
    ctx.lineWidth = 2.5;
    ctx.beginPath();
    ctx.moveTo(12, 0);
    ctx.lineTo(-8, 9);
    ctx.lineTo(-8, -9);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
    ctx.restore();
  }
}
