import type { BeamState, CrashState, RockState, ShipState, ShotState, StationState, FighterState, MonsterState } from './protocol.ts';
import { levelGain } from './heroes.ts';
import { wearOf } from './ships.ts';
import { ROCK_RADIUS } from './rocks.ts';
import { COLORS } from './ships.ts';
import { STATION_COLOR } from './station.ts';
import type { Drone } from './drones.ts';
import { TEAMS } from './teams.ts';

/** What a base fires has the color of its team. Those numbers come after the colors of ships, and then comes the neutral station. */
function colorOf(number: number): string {
  return (COLORS[number]?.value ?? TEAMS[number - COLORS.length]?.color) ?? STATION_COLOR;
}

interface Piece { angle: number; speed: number; size: number; color: string }
interface Explosion { x: number; y: number; start: number; size: number; glow: number; pieces: Piece[] }

const EXPLOSION_MS = 900;

/** Size of a shot by its kind: basic, heavy, bomb, fragment and bomblet. Missiles are drawn in their own way. */
const SHOT_SIZE = [1, 1.8, 1, 0.8, 0.65];
/** Seconds that a beam is seen, as in server/Game/Shot.cs. */
const BEAM_LIFETIME = 0.2;

/** Draws a laser beam from (0, 0) of ctx. It fades quickly. */
export function drawBeam(ctx: CanvasRenderingContext2D, beam: BeamState): void {
  const left = Math.max(0, 1 - beam.age / BEAM_LIFETIME);
  const color = colorOf(beam.color);
  ctx.rotate(beam.angle);
  ctx.globalCompositeOperation = 'lighter';
  ctx.lineCap = 'round';
  for (const [width, alpha, line] of [[18, 0.2, color], [8, 0.6, color], [3, 1, '#ffffff']] as const) {
    ctx.globalAlpha = alpha * left;
    ctx.strokeStyle = line;
    ctx.lineWidth = width;
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.lineTo(beam.length, 0);
    ctx.stroke();
  }
}

function drawBomb(ctx: CanvasRenderingContext2D, color: string, age: number, size: number): void {
  ctx.save();
  ctx.scale(size, size);
  ctx.fillStyle = '#20263a';
  ctx.strokeStyle = color;
  ctx.lineWidth = 2.5;
  ctx.beginPath();
  ctx.arc(0, 0, 9, 0, 2 * Math.PI);
  ctx.fill();
  ctx.stroke();
  // The light blinks faster and faster.
  ctx.fillStyle = Math.sin(age * age * 40) > 0 ? '#ffffff' : '#ff4040';
  ctx.beginPath();
  ctx.arc(0, 0, 3.5, 0, 2 * Math.PI);
  ctx.fill();
  ctx.restore();
}

/** A flash where a bomb or bomblet has just split. */
function drawSplit(ctx: CanvasRenderingContext2D, age: number): void {
  if (age > SPLIT_SECONDS) return;
  const left = 1 - age / SPLIT_SECONDS;
  const glow = ctx.createRadialGradient(0, 0, 0, 0, 0, 34);
  glow.addColorStop(0, `rgba(255, 244, 210, ${0.8 * left})`);
  glow.addColorStop(0.4, `rgba(255, 160, 60, ${0.45 * left})`);
  glow.addColorStop(1, 'rgba(255, 90, 20, 0)');
  ctx.fillStyle = glow;
  ctx.fillRect(-34, -34, 68, 68);
}
const SPLIT_SECONDS = 0.16;

/** A glowing ball with a tail of fire, so that it can't be mistaken for an ordinary shot. */
function drawHeavyShot(ctx: CanvasRenderingContext2D, color: string, shot: ShotState): void {
  ctx.save();
  ctx.rotate(Math.atan2(shot.vy, shot.vx));
  ctx.globalCompositeOperation = 'lighter';
  const tail = ctx.createLinearGradient(-46, 0, 4, 0);
  tail.addColorStop(0, 'rgba(255, 90, 20, 0)');
  tail.addColorStop(1, 'rgba(255, 170, 60, 0.85)');
  ctx.fillStyle = tail;
  ctx.beginPath();
  ctx.moveTo(-46 + 8 * Math.sin(shot.age * 60), 0);
  ctx.lineTo(0, -8);
  ctx.lineTo(0, 8);
  ctx.fill();
  const ball = ctx.createRadialGradient(0, 0, 0, 0, 0, 17);
  ball.addColorStop(0, '#ffffff');
  ball.addColorStop(0.35, '#ffb347');
  ball.addColorStop(0.55, `${color}aa`);
  ball.addColorStop(1, `${color}00`);
  ctx.fillStyle = ball;
  ctx.beginPath();
  ctx.arc(0, 0, 17, 0, 2 * Math.PI);
  ctx.fill();
  ctx.restore();
}

/** A small rocket with a flame and a trail of smoke. */
function drawMissile(ctx: CanvasRenderingContext2D, color: string, shot: ShotState): void {
  ctx.save();
  ctx.rotate(Math.atan2(shot.vy, shot.vx));
  const long = 60 * Math.min(1, shot.age / 0.15);
  const smoke = ctx.createLinearGradient(-12 - long, 0, -12, 0);
  smoke.addColorStop(0, 'rgba(200, 210, 230, 0)');
  smoke.addColorStop(1, 'rgba(200, 210, 230, 0.4)');
  ctx.fillStyle = smoke;
  ctx.beginPath();
  ctx.moveTo(-12, -3);
  ctx.lineTo(-12 - long, -7);
  ctx.lineTo(-12 - long, 7);
  ctx.lineTo(-12, 3);
  ctx.fill();
  const flame = 14 + 5 * Math.sin(shot.age * 70);
  for (const [fill, length, half] of [['#ff8a2a', flame, 4.5], ['#fff1b8', flame * 0.55, 2.5]] as const) {
    ctx.fillStyle = fill;
    ctx.beginPath();
    ctx.moveTo(-10, -half);
    ctx.lineTo(-10 - length, 0);
    ctx.lineTo(-10, half);
    ctx.fill();
  }
  // Fins and nose in the color of the ship that fired it.
  ctx.fillStyle = color;
  ctx.beginPath();
  ctx.moveTo(-2, 0);
  ctx.lineTo(-12, -9);
  ctx.lineTo(-10, 0);
  ctx.lineTo(-12, 9);
  ctx.fill();
  ctx.fillStyle = '#eef2fb';
  ctx.fillRect(-10, -4, 16, 8);
  ctx.fillStyle = color;
  ctx.beginPath();
  ctx.moveTo(6, -4);
  ctx.quadraticCurveTo(12, -3, 15, 0);
  ctx.quadraticCurveTo(12, 3, 6, 4);
  ctx.fill();
  ctx.restore();
}

/** Draws a shot at (0, 0) of ctx, as a streak of light unless it is a bomb or a missile. */
export function drawShot(ctx: CanvasRenderingContext2D, shot: ShotState): void {
  const color = colorOf(shot.color);
  if (shot.kind === 3 || shot.kind === 4) drawSplit(ctx, shot.age);
  if (shot.kind === 2 || shot.kind === 4) return drawBomb(ctx, color, shot.age, SHOT_SIZE[shot.kind]!);
  if (shot.kind === 5) return drawMissile(ctx, color, shot);
  if (shot.kind === 1) return drawHeavyShot(ctx, color, shot);
  const size = SHOT_SIZE[shot.kind] ?? 1;
  ctx.save();
  ctx.rotate(Math.atan2(shot.vy, shot.vx));
  ctx.scale(size, size);
  ctx.globalCompositeOperation = 'lighter';
  ctx.lineCap = 'round';
  for (const [width, alpha, line] of [[10, 0.18, color], [5, 0.6, color], [2, 1, '#ffffff']] as const) {
    ctx.globalAlpha = alpha;
    ctx.strokeStyle = line;
    ctx.lineWidth = width;
    ctx.beginPath();
    ctx.moveTo(-9, 0);
    ctx.lineTo(4, 0);
    ctx.stroke();
  }
  ctx.restore();
}

/** Seconds and world units, as in HeroClass in server/Game/Hero.cs. */
const HOLE_SECONDS = 3;
const HOLE_RANGE = 480;
const UMBRELLA_RADIUS = 170;

/** Magda's black hole at (0, 0) of ctx: a dark middle, with light that spirals into it. */
export function drawHole(ctx: CanvasRenderingContext2D, age: number, now: number): void {
  const size = Math.min(1, age / 0.25, Math.max(0, HOLE_SECONDS - age) / 0.3);
  const glow = ctx.createRadialGradient(0, 0, 0, 0, 0, HOLE_RANGE * size + 1);
  glow.addColorStop(0, 'rgba(150, 70, 255, 0.45)');
  glow.addColorStop(0.25, 'rgba(110, 50, 220, 0.2)');
  glow.addColorStop(1, 'rgba(80, 30, 180, 0)');
  ctx.fillStyle = glow;
  ctx.beginPath();
  ctx.arc(0, 0, HOLE_RANGE * size + 1, 0, 2 * Math.PI);
  ctx.fill();
  ctx.lineCap = 'round';
  ctx.globalCompositeOperation = 'lighter';
  for (let i = 0; i < 42; i++) {
    // Each streak starts far out, and is faster and closer to the middle as it goes.
    const t = (now / 1100 + i * 0.381966) % 1;
    const far = size * (46 + (HOLE_RANGE - 60) * (1 - t) ** 1.7);
    const angle = i * 2.4 + 5 * t * t;
    ctx.globalAlpha = 0.75 * Math.sin(Math.PI * t) * size;
    ctx.strokeStyle = i % 3 === 0 ? '#ffffff' : '#c58cff';
    ctx.lineWidth = 1.5 + 2 * t;
    ctx.beginPath();
    ctx.arc(0, 0, far, angle, angle + 0.12 + 0.35 * t);
    ctx.stroke();
  }
  ctx.globalAlpha = 1;
  ctx.globalCompositeOperation = 'source-over';
  ctx.shadowColor = '#c58cff';
  ctx.shadowBlur = 30;
  ctx.fillStyle = '#05020c';
  ctx.strokeStyle = '#e4c8ff';
  ctx.lineWidth = 3;
  ctx.beginPath();
  ctx.arc(0, 0, 40 * size, 0, 2 * Math.PI);
  ctx.fill();
  ctx.stroke();
}

/** Bulk's umbrella around (0, 0) of ctx, seen from above: eight panels between ribs, with a scalloped edge. */
export function drawUmbrella(ctx: CanvasRenderingContext2D, now: number): void {
  const panels = 8;
  const step = (2 * Math.PI) / panels;
  ctx.rotate(now / 2600);
  for (let i = 0; i < panels; i++) {
    ctx.fillStyle = i % 2 === 0 ? 'rgba(255, 212, 94, 0.17)' : 'rgba(255, 255, 255, 0.09)';
    ctx.strokeStyle = 'rgba(255, 224, 140, 0.9)';
    ctx.lineWidth = 3;
    const [a, b] = [i * step, (i + 1) * step];
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.lineTo(Math.cos(a) * UMBRELLA_RADIUS, Math.sin(a) * UMBRELLA_RADIUS);
    ctx.quadraticCurveTo(Math.cos(a + step / 2) * UMBRELLA_RADIUS * 0.94, Math.sin(a + step / 2) * UMBRELLA_RADIUS * 0.94, Math.cos(b) * UMBRELLA_RADIUS, Math.sin(b) * UMBRELLA_RADIUS);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
  }
}

const SMOKE_MS = 1300;

/** How long the cone of the magnet shows. */
const CONE_MS = 1200;

/** Magda's magnet at (0, 0) of ctx, pulling from the right. t goes from 0 to 1. */
export function drawPull(ctx: CanvasRenderingContext2D, t: number, reach: number, cone: number, color: string): void {
  const strength = Math.min(1, t * 8) * (1 - t);
  const light = ctx.createRadialGradient(0, 0, 20, 0, 0, reach);
  light.addColorStop(0, 'rgba(197, 140, 255, 0.3)');
  light.addColorStop(1, 'rgba(197, 140, 255, 0.04)');
  ctx.globalAlpha = strength;
  ctx.fillStyle = light;
  ctx.beginPath();
  ctx.moveTo(0, 0);
  ctx.arc(0, 0, reach, -cone, cone);
  ctx.fill();
  ctx.strokeStyle = color;
  ctx.lineWidth = 3;
  // Arcs that run towards the ship.
  for (let i = 0; i < 5; i++) {
    const far = 1 - ((t * 1.6 + i / 5) % 1);
    ctx.globalAlpha = 0.8 * strength * Math.min(1, (1 - far) * 5);
    ctx.beginPath();
    ctx.arc(0, 0, Math.max(24, reach * far), -cone, cone);
    ctx.stroke();
  }
}

/** What a skill looks like when it is used, for each hero: how far the ring reaches and its color. Magda's closes in. */
const SKILL_RINGS: { reach: number; color: string; inward: boolean; /** Half its width in radians, if it only works forward. */ cone?: number }[] = [
  { reach: 110, color: '#78f0ff', inward: false }, { reach: 450, color: '#ffd45e', inward: false },
  { reach: 800, color: '#c58cff', inward: true, cone: (50 * Math.PI) / 180 }, { reach: 120, color: '#ffc531', inward: false },
  { reach: 350, color: '#4fe8d8', inward: false },
];
/** For the big skill of Wilma. */
const CHARM_RING = SKILL_RINGS.push({ reach: 500, color: '#ff8fc0', inward: true }) - 1;
const RING_MS = 650;
const SPARK_MS = 480;
const SHAKE_MS = 320;
const NOTE_MS = 1300;
const GLOW_MS = 1500;
const LEVEL_NEWS_MS = 3200;

/** Notices when a ship or a rock is destroyed and plays an explosion there. */
export class Explosions {
  private readonly alive = new Map<number, boolean>();
  private rocks = new Map<number, RockState>();
  private monsters = new Map<number, MonsterState>();
  private playing: Explosion[] = [];
  private readonly waits = new Map<number, number>();
  private rings: { x: number; y: number; angle: number; ship: number; start: number; hero: number }[] = [];

  /** Notices when a ship uses its skill. */
  watchSkill(ship: ShipState, now: number): void {
    if (ship.health > 0 && ship.skillReadyIn > (this.waits.get(ship.id) ?? Infinity) + 1) this.rings.push({ x: ship.x, y: ship.y, angle: ship.angle, ship: ship.id, start: now, hero: ship.hero });
    // The cone of the magnet follows its ship.
    for (const ring of this.rings) if (ring.ship === ship.id && SKILL_RINGS[ring.hero]!.cone) [ring.x, ring.y, ring.angle] = [ship.x, ship.y, ship.angle];
    this.waits.set(ship.id, ship.skillReadyIn);
  }

  private readonly bigWaits = new Map<number, number>();

  /** The same for the big skill, for heroes where little else shows it. */
  watchBigSkill(ship: ShipState, now: number): void {
    if (ship.health > 0 && ship.bigReadyIn > (this.bigWaits.get(ship.id) ?? Infinity) + 1) this.rings.push({ x: ship.x, y: ship.y, angle: ship.angle, ship: ship.id, start: now, hero: ship.hero === 4 ? CHARM_RING : ship.hero });
    this.bigWaits.set(ship.id, ship.bigReadyIn);
  }

  private drawRings(ctx: CanvasRenderingContext2D, now: number, place: (x: number, y: number) => [number, number]): void {
    this.rings = this.rings.filter((ring) => now - ring.start < (SKILL_RINGS[ring.hero]!.cone ? CONE_MS : RING_MS));
    for (const ring of this.rings) {
      const { reach, color, inward, cone } = SKILL_RINGS[ring.hero]!;
      if (cone) {
        ctx.save();
        ctx.translate(...place(ring.x, ring.y));
        ctx.rotate(ring.angle);
        drawPull(ctx, (now - ring.start) / CONE_MS, reach, cone, color);
        ctx.restore();
        continue;
      }
      const t = (now - ring.start) / RING_MS;
      ctx.globalAlpha = 0.75 * (1 - t);
      ctx.strokeStyle = color;
      ctx.lineWidth = 7 * (1 - t) + 1;
      ctx.beginPath();
      ctx.arc(...place(ring.x, ring.y), Math.max(1, reach * (inward ? (1 - t) ** 2 : 1 - (1 - t) ** 2)), 0, 2 * Math.PI);
      ctx.stroke();
    }
  }

  private readonly levels = new Map<number, number>();
  private readonly glows = new Map<number, { x: number; y: number; start: number }>();
  private news: { level: number; what: string; start: number } | null = null;

  /** Notices when a ship reaches a new level. Everyone sees it glow, and its own player reads what it brings. */
  watchLevel(ship: ShipState, own: boolean, now: number): void {
    if (ship.heroLevel > (this.levels.get(ship.id) ?? Infinity)) {
      this.glows.set(ship.id, { x: ship.x, y: ship.y, start: now });
      if (own) this.news = { level: ship.heroLevel, what: levelGain(ship), start: now };
    }
    this.levels.set(ship.id, ship.heroLevel);
    const glow = this.glows.get(ship.id);
    if (glow) [glow.x, glow.y] = [ship.x, ship.y];
  }

  private drawGlows(ctx: CanvasRenderingContext2D, now: number, place: (x: number, y: number) => [number, number]): void {
    for (const [ship, { x, y, start }] of this.glows) {
      const t = (now - start) / GLOW_MS;
      if (t >= 1) {
        this.glows.delete(ship);
        continue;
      }
      ctx.save();
      ctx.translate(...place(x, y));
      const light = ctx.createRadialGradient(0, 0, 0, 0, 0, 95);
      light.addColorStop(0, `rgba(255, 224, 120, ${0.65 * (1 - t)})`);
      light.addColorStop(1, 'rgba(255, 200, 60, 0)');
      ctx.fillStyle = light;
      ctx.fillRect(-95, -95, 190, 190);
      // Small stars that rise around it.
      ctx.fillStyle = '#ffe58a';
      for (let i = 0; i < 10; i++) {
        const rise = Math.min(1, t * 1.5 + (i % 3) * 0.12);
        ctx.globalAlpha = 1 - rise;
        ctx.save();
        ctx.translate(48 * Math.cos(i * 2.4), 40 - 105 * rise + 14 * Math.sin(i * 5));
        ctx.rotate(Math.PI / 4);
        ctx.fillRect(-3.5, -3.5, 7, 7);
        ctx.restore();
      }
      ctx.restore();
    }
  }

  /** The message about our own new level, above the ship in the middle. */
  drawNews(ctx: CanvasRenderingContext2D, now: number): void {
    if (!this.news) return;
    const t = (now - this.news.start) / LEVEL_NEWS_MS;
    if (t >= 1) {
      this.news = null;
      return;
    }
    const grow = Math.min(1, t * 14);
    ctx.save();
    ctx.globalAlpha = Math.min(1, 5 * (1 - t));
    ctx.translate(0, -172);
    ctx.scale(0.6 + 0.4 * grow, 0.6 + 0.4 * grow);
    ctx.textAlign = 'center';
    ctx.strokeStyle = '#050812';
    ctx.lineJoin = 'round';
    for (const [text, y, size, color] of [['Level up!', 0, 46, '#ffd45e'], [`Level ${this.news.level}: ${this.news.what}`, 32, 21, '#ffffff']] as const) {
      ctx.font = `800 ${size}px system-ui, sans-serif`;
      ctx.lineWidth = size / 6;
      ctx.strokeText(text, 0, y);
      ctx.fillStyle = color;
      ctx.fillText(text, 0, y);
    }
    ctx.restore();
  }

  private lastCrash = -1;
  private sparks: { x: number; y: number; start: number; strength: number; rays: { angle: number; reach: number }[] }[] = [];
  private shakes: { start: number; strength: number }[] = [];

  /** Shows new crashes. The screen shakes when our own ship is in one. */
  watchCrashes(crashes: CrashState[], ownId: number, now: number): void {
    for (const { id, x, y, strength, ships } of crashes) {
      if (id <= this.lastCrash) continue;
      this.lastCrash = id;
      const rays = Array.from({ length: 9 + Math.round(22 * strength) }, () => ({ angle: Math.random() * 2 * Math.PI, reach: (35 + Math.random() * 90) * (0.55 + strength) }));
      this.sparks.push({ x, y, start: now, strength, rays });
      if (ships.includes(ownId)) this.shakes.push({ start: now, strength });
    }
  }

  private notes: { x: number; y: number; start: number; text: string; color: string }[] = [];

  /** Says, where something hits a base, how much it lost. lost is null while bases are safe. */
  watchBaseHit(base: { x: number; y: number }, lost: number | null, dx: number, dy: number, now: number): void {
    if (lost !== null && lost < 0.05) return;
    const far = Math.hypot(dx, dy) || 1;
    const text = lost === null ? 'Safe' : `−${lost < 1 ? lost.toFixed(1) : Math.round(lost * 10) / 10}%`;
    this.notes.push({ x: base.x + dx * (1 + 34 / far), y: base.y + dy * (1 + 34 / far), start: now, text, color: lost === null ? '#9ff0d0' : '#ff8f7a' });
  }

  private drawNotes(ctx: CanvasRenderingContext2D, now: number, place: (x: number, y: number) => [number, number]): void {
    this.notes = this.notes.filter((n) => now - n.start < NOTE_MS);
    ctx.font = '700 20px system-ui, sans-serif';
    ctx.textAlign = 'center';
    for (const { x, y, start, text, color } of this.notes) {
      const t = (now - start) / NOTE_MS;
      const [px, py] = place(x, y);
      ctx.globalAlpha = Math.min(1, 2 * (1 - t));
      ctx.lineWidth = 4;
      ctx.strokeStyle = '#050812';
      ctx.strokeText(text, px, py - 26 * t);
      ctx.fillStyle = color;
      ctx.fillText(text, px, py - 26 * t);
    }
  }

  /** How far to move the picture now, in world units. */
  shake(now: number): [number, number] {
    this.shakes = this.shakes.filter((s) => now - s.start < SHAKE_MS);
    const force = Math.min(9, this.shakes.reduce((sum, s) => sum + 9 * s.strength * (1 - (now - s.start) / SHAKE_MS) ** 2, 0));
    return [force * Math.sin(now / 11), force * Math.sin(now / 8.3 + 1)];
  }

  private drawSparks(ctx: CanvasRenderingContext2D, now: number, place: (x: number, y: number) => [number, number]): void {
    this.sparks = this.sparks.filter((s) => now - s.start < SPARK_MS);
    ctx.lineCap = 'round';
    for (const { x, y, start, strength, rays } of this.sparks) {
      const t = (now - start) / SPARK_MS;
      const [px, py] = place(x, y);
      const radius = (28 + 60 * strength) * (0.6 + 0.4 * t);
      const flash = ctx.createRadialGradient(px, py, 0, px, py, radius);
      flash.addColorStop(0, `rgba(255, 255, 255, ${(1 - t) ** 3})`);
      flash.addColorStop(0.35, `rgba(255, 214, 120, ${0.7 * (1 - t) ** 3})`);
      flash.addColorStop(1, 'rgba(255, 150, 40, 0)');
      ctx.globalAlpha = 1;
      ctx.fillStyle = flash;
      ctx.fillRect(px - radius, py - radius, radius * 2, radius * 2);
      ctx.globalAlpha = (1 - t) ** 1.3;
      ctx.strokeStyle = t < 0.35 ? '#fff6d8' : '#ffb347';
      ctx.lineWidth = 1.4 + 1.6 * strength;
      ctx.beginPath();
      const out = 1 - (1 - t) ** 2.5;
      for (const { angle, reach } of rays) {
        const [far, near] = [reach * out, reach * Math.max(0, out - 0.22 * (1 - t))];
        ctx.moveTo(px + Math.cos(angle) * near, py + Math.sin(angle) * near);
        ctx.lineTo(px + Math.cos(angle) * far, py + Math.sin(angle) * far);
      }
      ctx.stroke();
    }
  }

  private smoke: { x: number; y: number; start: number; wear: number; drift: number }[] = [];
  private readonly smokedAt = new Map<number, number>();

  /** A damaged ship leaves smoke behind, and more of it the worse it is. */
  watchWear(ship: ShipState, now: number): void {
    const wear = ship.health > 0 && !ship.ghost ? wearOf(ship) : 0;
    if (wear === 0 || now - (this.smokedAt.get(ship.id) ?? -Infinity) < [0, 130, 75, 55][wear]!) return;
    this.smokedAt.set(ship.id, now);
    this.smoke.push({ x: ship.x + (Math.random() - 0.5) * 14, y: ship.y + (Math.random() - 0.5) * 14, start: now, wear, drift: (Math.random() - 0.5) * 24 });
  }

  /** Drawn before the ships, so that it lies under them. */
  drawSmoke(ctx: CanvasRenderingContext2D, now: number, place: (x: number, y: number) => [number, number]): void {
    this.smoke = this.smoke.filter((s) => now - s.start < SMOKE_MS);
    for (const { x, y, start, wear, drift } of this.smoke) {
      const t = (now - start) / SMOKE_MS;
      const [px, py] = place(x, y);
      const radius = 9 + (13 + 7 * wear) * t;
      const [cx, cy] = [px + drift * t, py - 34 * t];
      const tone = wear === 1 ? '176, 182, 196' : '134, 132, 144';
      const puff = ctx.createRadialGradient(cx, cy, 0, cx, cy, radius);
      puff.addColorStop(0, `rgba(${tone}, ${(0.26 + 0.12 * wear) * (1 - t) * Math.min(1, t * 6)})`);
      puff.addColorStop(1, `rgba(${tone}, 0)`);
      ctx.fillStyle = puff;
      ctx.beginPath();
      ctx.arc(cx, cy, radius, 0, 2 * Math.PI);
      ctx.fill();
    }
  }

  watch(ship: ShipState, now: number): void {
    const alive = ship.health > 0;
    if (!alive && this.alive.get(ship.id)) {
      const colors = ['#ffffff', '#ffd27a', '#ff8a3c', COLORS[ship.color % COLORS.length]!.value];
      this.start(ship.x, ship.y, now, { count: 46, size: 1, glow: 1, colors });
    }
    this.alive.set(ship.id, alive);
  }

  watchRocks(rocks: RockState[], now: number): void {
    const present = new Map(rocks.map((r) => [r.id, r]));
    for (const [id, rock] of this.rocks) {
      if (present.has(id)) continue;
      const size = ROCK_RADIUS[rock.size]! / 60;
      this.start(rock.x, rock.y, now, { count: 8 + Math.round(24 * size), size: 0.35 + size * 0.6, glow: 0.35, colors: ['#d8cbb8', '#9a8f80', '#6d6a72', '#ffcf9a'] });
    }
    this.rocks = present;
  }

  /** Each part of a monster bursts when it is destroyed. */
  watchMonsters(monsters: MonsterState[], now: number): void {
    const present = new Map(monsters.map((m) => [m.id, m]));
    for (const [id, monster] of this.monsters) {
      if (present.has(id)) continue;
      const colors = [['#ffe08a', '#ff7a1e', '#a98a80', '#5c4a52'], ['#d8fff2', '#6effd6', '#ffe27a'], ['#fff3c0', '#ffd34d', '#ff8a3c'], ['#ffffff', '#c79bff', '#ff7ab0', '#ffdf6b'], ['#ffffff', '#ff8aa0', '#d8496a', '#8c93a8', '#fbf1d6']][monster.kind]!;
      const { x, y } = monster;
      if (monster.kind === 0) for (let i = 0; i < monster.body.length; i += 2)
        this.start(monster.body[i]!, monster.body[i + 1]!, now + i * 35, { count: i === 0 ? 40 : 14, size: i === 0 ? 1 : 0.6, glow: 0.9, colors });
      else if (monster.kind >= 3) for (let i = 0; i < 8; i++)
        this.start(x + (i && (Math.random() - 0.5) * 160), y + (i && (Math.random() - 0.5) * 160), now + i * 150, { count: i === 0 ? 90 : 34, size: i === 0 ? 3 : 1.4, glow: 1, colors });
      else this.start(x, y, now, { count: monster.kind === 1 ? 14 : 50, size: monster.kind === 1 ? 0.45 : 1.1, glow: 1, colors });
    }
    this.monsters = present;
  }

  private station: StationState | null = null;

  /** The neutral station and its Stingers burst when they are destroyed. The Stingers go with the station. */
  watchStation(station: StationState | null, now: number): void {
    const lost: FighterState[] = this.station?.stingers.filter((a) => !station?.stingers.some((b) => b.id === a.id)) ?? [];
    for (const { x, y } of lost) this.start(x, y, now, { count: 20, size: 0.6, glow: 1, colors: ['#ffffff', STATION_COLOR, '#ff8a3c', '#8f7a5c'] });
    if (this.station && !station) this.destroyBase(this.station.x, this.station.y, now, STATION_COLOR);
    this.station = station;
  }

  private drones: Drone[] = [];

  watchDrones(drones: Drone[], now: number): void {
    for (const { id, x, y, side } of this.drones) if (!drones.some((d) => d.id === id)) this.start(x, y, now, { count: 20, size: 0.6, glow: 1, colors: ['#ffffff', TEAMS[side]!.color, '#ff8a3c', '#aab7cf'] });
    this.drones = drones;
  }

  /** A home base blows up, in several bursts. */
  destroyBase(x: number, y: number, now: number, color: string): void {
    for (let i = 0; i < 7; i++) {
      const [dx, dy] = i === 0 ? [0, 0] : [(Math.random() - 0.5) * 190, (Math.random() - 0.5) * 190];
      this.start(x + dx, y + dy, now + i * 170, { count: i === 0 ? 90 : 34, size: i === 0 ? 3.2 : 1.5, glow: 1, colors: ['#ffffff', '#ffd27a', '#ff8a3c', color] });
    }
  }

  private start(x: number, y: number, now: number, look: { count: number; size: number; glow: number; colors: string[] }): void {
    const { count, size, glow, colors } = look;
    this.playing.push({
      x, y, start: now, size, glow,
      pieces: Array.from({ length: count }, (_, i) => ({
        angle: Math.random() * 2 * Math.PI,
        speed: (30 + Math.random() * 190) * size,
        size: 1.5 + Math.random() * 3.5,
        color: colors[i % colors.length]!,
      })),
    });
  }

  /** place turns a position in the world into a position on the screen. */
  draw(ctx: CanvasRenderingContext2D, now: number, place: (x: number, y: number) => [number, number]): void {
    this.playing = this.playing.filter((e) => now - e.start < EXPLOSION_MS);
    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    this.drawRings(ctx, now, place);
    this.drawSparks(ctx, now, place);
    for (const explosion of this.playing) {
      if (explosion.start > now) continue;
      const t = (now - explosion.start) / EXPLOSION_MS;
      const eased = 1 - (1 - t) ** 3;
      const [x, y] = place(explosion.x, explosion.y);

      const radius = (30 + 90 * eased) * explosion.size;
      const flash = ctx.createRadialGradient(x, y, 0, x, y, radius);
      flash.addColorStop(0, `rgba(255, 240, 210, ${0.9 * explosion.glow * (1 - t) ** 3})`);
      flash.addColorStop(0.4, `rgba(255, 140, 50, ${0.45 * explosion.glow * (1 - t) ** 2})`);
      flash.addColorStop(1, 'rgba(255, 80, 20, 0)');
      ctx.globalAlpha = 1;
      ctx.fillStyle = flash;
      ctx.fillRect(x - radius, y - radius, radius * 2, radius * 2);

      ctx.globalAlpha = (1 - t) ** 1.5;
      for (const piece of explosion.pieces) {
        const distance = piece.speed * eased;
        ctx.fillStyle = piece.color;
        ctx.beginPath();
        ctx.arc(x + Math.cos(piece.angle) * distance, y + Math.sin(piece.angle) * distance, piece.size * (1 - t * 0.6), 0, 2 * Math.PI);
        ctx.fill();
      }
    }
    ctx.globalCompositeOperation = 'source-over';
    this.drawNotes(ctx, now, place);
    this.drawGlows(ctx, now, place);
    ctx.restore();
  }
}
