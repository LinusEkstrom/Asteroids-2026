import type { ShipState } from './protocol.ts';
import { delta } from './wrap.ts';

/** Everyone sees this much of the world, whatever the size of their screen. */
const VIEW_WIDTH = 1600;
const VIEW_HEIGHT = 900;
const COLORS = ['#7fdbff', '#ffb347', '#8cff8c', '#ff7f9f', '#d3a4ff', '#ffff7f', '#5fe0c0', '#ffffff'];

interface World { width: number; height: number }
interface Star { x: number; y: number; size: number; light: number }

export class Renderer {
  private readonly canvas: HTMLCanvasElement;
  private readonly world: World;
  private readonly ctx: CanvasRenderingContext2D;
  private readonly stars: Star[];
  /** When each ship last lost health or shield, and what it had left. */
  private readonly hits = new Map<number, { left: number; at: number }>();

  constructor(canvas: HTMLCanvasElement, world: World) {
    this.canvas = canvas;
    this.world = world;
    this.ctx = canvas.getContext('2d')!;
    this.stars = makeStars(world);
  }

  draw(ships: ShipState[], ownId: number, now: number): void {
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
    const scale = Math.min(width / VIEW_WIDTH, height / VIEW_HEIGHT);
    ctx.setTransform(scale, 0, 0, scale, width / 2, height / 2);
    ctx.beginPath();
    ctx.rect(-VIEW_WIDTH / 2, -VIEW_HEIGHT / 2, VIEW_WIDTH, VIEW_HEIGHT);
    ctx.clip();
    ctx.fillStyle = '#05070f';
    ctx.fillRect(-VIEW_WIDTH / 2, -VIEW_HEIGHT / 2, VIEW_WIDTH, VIEW_HEIGHT);

    // Everything is placed by its shortest distance from our own ship. That is the whole wrapping trick.
    const dx = (x: number) => delta(own.x, x, world.width);
    const dy = (y: number) => delta(own.y, y, world.height);

    for (const star of this.stars) {
      ctx.fillStyle = `rgba(200, 215, 255, ${star.light})`;
      ctx.fillRect(dx(star.x), dy(star.y), star.size, star.size);
    }

    for (const ship of ships) {
      if (ship.health <= 0) continue;
      const x = ship === own ? 0 : dx(ship.x);
      const y = ship === own ? 0 : dy(ship.y);
      if (Math.abs(x) > VIEW_WIDTH / 2 || Math.abs(y) > VIEW_HEIGHT / 2) this.drawPointer(x, y, ship);
      else this.drawShip(x, y, ship, now);
    }
    ctx.restore();
  }

  private drawShip(x: number, y: number, ship: ShipState, now: number): void {
    const { ctx } = this;
    ctx.save();
    ctx.translate(x, y);
    ctx.rotate(ship.angle);
    ctx.lineWidth = 2.5;
    ctx.lineJoin = 'round';

    if (ship.thrust) {
      ctx.strokeStyle = '#ff9f43';
      ctx.beginPath();
      ctx.moveTo(-13, -6);
      ctx.lineTo(-24 - 6 * Math.abs(Math.sin(now / 35)), 0);
      ctx.lineTo(-13, 6);
      ctx.stroke();
    }

    if (ship.brake) {
      const length = 8 + 5 * Math.abs(Math.sin(now / 35));
      ctx.strokeStyle = '#ff9f43';
      ctx.beginPath();
      for (const side of [-1, 1]) {
        ctx.moveTo(14, 7 * side);
        ctx.lineTo(14 + length, 9 * side);
      }
      ctx.stroke();
    }

    // Blink while protected, flash white when hit.
    if (ship.protected && now % 240 < 110) ctx.globalAlpha = 0.25;
    ctx.strokeStyle = this.wasJustHit(ship, now) ? '#ffffff' : COLORS[ship.color % COLORS.length]!;
    ctx.beginPath();
    ctx.moveTo(20, 0);
    ctx.lineTo(-16, 13);
    ctx.lineTo(-10, 0);
    ctx.lineTo(-16, -13);
    ctx.closePath();
    ctx.stroke();
    ctx.restore();
  }

  private wasJustHit(ship: ShipState, now: number): boolean {
    const left = ship.health + ship.shield;
    const before = this.hits.get(ship.id);
    const hit = before !== undefined && left < before.left;
    const at = hit ? now : (before?.at ?? -Infinity);
    this.hits.set(ship.id, { left, at });
    return now - at < 180;
  }

  /** An arrow at the edge of the view, pointing at a ship too far away to see. */
  private drawPointer(x: number, y: number, ship: ShipState): void {
    const { ctx } = this;
    const fit = Math.min((VIEW_WIDTH / 2 - 30) / Math.abs(x), (VIEW_HEIGHT / 2 - 30) / Math.abs(y));
    ctx.save();
    ctx.translate(x * fit, y * fit);
    ctx.rotate(Math.atan2(y, x));
    ctx.fillStyle = COLORS[ship.color % COLORS.length]!;
    ctx.beginPath();
    ctx.moveTo(12, 0);
    ctx.lineTo(-8, 9);
    ctx.lineTo(-8, -9);
    ctx.fill();
    ctx.restore();
  }
}

/** The same stars for every player, fixed in the world so that they show how fast you move. */
function makeStars(world: World): Star[] {
  let seed = 1;
  const random = () => {
    seed = (seed * 48271) % 2147483647;
    return seed / 2147483647;
  };
  const count = Math.round((world.width * world.height) / 12000);
  return Array.from({ length: count }, () => ({
    x: random() * world.width,
    y: random() * world.height,
    size: 1 + random() * 2,
    light: 0.25 + random() * 0.6,
  }));
}
