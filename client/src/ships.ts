import { drawFlame } from './base.ts';
import { HEROES } from './heroes.ts';
import { paint } from './space.ts';

/** The server only knows the position in this list. A game has at most this many ships, so each can have its own. */
export const COLORS = [
  { name: 'Blue', value: '#35b8ff' }, { name: 'Orange', value: '#ff9238' }, { name: 'Green', value: '#4fdc62' },
  { name: 'Pink', value: '#ff7ad1' }, { name: 'Purple', value: '#9d6bff' }, { name: 'Yellow', value: '#ffe03d' },
  { name: 'Red', value: '#ff4040' }, { name: 'White', value: '#eef3ff' },
];

type Point = readonly [number, number];
interface Design {
  name: string;
  /** How large it is drawn, to match its collision circle on the server. */
  scale: number;
  /** Half of the outline of each part, from front to back. The other half is its mirror image. */
  wings: Point[];
  hull: Point[];
  trim: Point[][];
  cockpit: { x: number; length: number; width: number };
  engines: Point[];
}

/** One design per level. All point right. ShipClass on the server has their health, size and speed. */
export const DESIGNS: Design[] = [
  {
    name: 'Scout', scale: 0.9,
    wings: [[6, 3], [-8, 17], [-17, 19], [-13, 5]],
    hull: [[27, 0], [14, 4], [-4, 7], [-15, 5], [-15, 0]],
    trim: [[[-7, 14], [-15, 17], [-13, 12]]],
    cockpit: { x: 8, length: 8, width: 3 },
    engines: [[-15, 0]],
  },
  {
    name: 'Fighter', scale: 1.05,
    wings: [[10, 5], [2, 12], [4, 21], [-6, 23], [-18, 17], [-15, 6]],
    hull: [[29, 0], [22, 3], [8, 8], [-8, 9], [-18, 6], [-16, 0]],
    trim: [[[1, 14], [2, 19], [-6, 21], [-8, 16]], [[-6, 7], [-16, 5], [-15, 2], [-7, 3]]],
    cockpit: { x: 9, length: 8, width: 3.6 },
    engines: [[-17, 5], [-17, -5]],
  },
  {
    name: 'Cruiser', scale: 1.25,
    wings: [[17, 6], [13, 15], [21, 19], [19, 23], [-4, 26], [-21, 20], [-18, 8]],
    hull: [[31, 0], [27, 6], [12, 11], [-10, 12], [-21, 8], [-19, 0]],
    trim: [[[11, 17], [16, 20], [-3, 23], [-8, 17]], [[4, 9], [-14, 9], [-16, 5], [2, 6]], [[27, 1], [25, 4], [18, 4], [18, 1]]],
    cockpit: { x: 9, length: 7, width: 4.2 },
    engines: [[-20, 0], [-19, 11], [-19, -11]],
  },
];

/** Half the width of a ship picture in world units, and pixels per unit. */
const REACH = 40;
const DETAIL = 4;
const pictures = new Map<string, HTMLCanvasElement>();

/** A picture of a ship pointing right. White is used for the flash when it is hit. */
function picture(level: number, color: string, hero: number, golden: boolean): HTMLCanvasElement {
  const key = `${level} ${color} ${hero} ${golden}`;
  let image = pictures.get(key);
  if (!image) {
    image = paintShip(DESIGNS[level] ?? DESIGNS[0]!, color, hero, golden);
    pictures.set(key, image);
  }
  return image;
}

export interface ShipLook { level: number; color: number; thrust: boolean; brake: boolean; shield: number; hit: boolean; /** Whether the shield has just lost or gained something. */ shieldHit: boolean; shieldUp: boolean; protectedFor: number; hero: number; dashing: boolean; heroLevel: number; ghost: boolean }

/** How damaged a ship looks: 0 is not at all, 1 a little smoke, 2 thick smoke, and 3 fire and smoke. */
export function wearOf({ health, maxHealth }: { health: number; maxHealth: number }): number {
  const share = health / maxHealth;
  return share < 0.3 ? 3 : share < 0.5 ? 2 : share < 0.75 ? 1 : 0;
}

/** Fires on a ship at (0, 0) of ctx. They burn upwards whichever way it points, so that they don't look like its engine. */
export function drawShipFires(ctx: CanvasRenderingContext2D, level: number, angle: number, now: number): void {
  const { scale } = DESIGNS[level] ?? DESIGNS[0]!;
  for (const [i, [x, y]] of ([[5, -4], [-8, 8], [-10, -8]] as const).entries()) {
    ctx.save();
    ctx.rotate(angle);
    ctx.translate(x * scale, y * scale);
    ctx.rotate(-angle - Math.PI / 2);
    ctx.scale(0.62 * scale, 0.62 * scale);
    drawFlame(ctx, now, i);
    ctx.restore();
  }
}

/** The highest level has golden edges. */
const GOLDEN_LEVEL = 6;
/** Seconds, as in server/Game/Ship.cs. */
const PROTECTED_SECONDS = 3;

/** Draws a ship at (0, 0) of ctx, pointing right. */
export function drawShip(ctx: CanvasRenderingContext2D, look: ShipLook, now: number): void {
  const design = DESIGNS[look.level] ?? DESIGNS[0]!;
  const color = COLORS[look.color % COLORS.length]!.value;
  ctx.save();
  ctx.scale(design.scale, design.scale);
  ctx.imageSmoothingQuality = 'high';
  if (look.protectedFor > 0) {
    // A ring that runs out together with the protection.
    ctx.strokeStyle = color;
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(0, 0, 37, 0, (2 * Math.PI * Math.min(look.protectedFor, PROTECTED_SECONDS)) / PROTECTED_SECONDS);
    ctx.stroke();
    ctx.globalAlpha = Math.sin(now / 80) > 0 ? 1 : 0.35;
  }

  if (look.ghost) ctx.globalAlpha = 0.28 + 0.1 * Math.sin(now / 60);

  ctx.globalCompositeOperation = 'lighter';
  if (look.thrust || look.dashing) {
    // Vega's is the longest and Bulk's the widest.
    const long = look.dashing ? 3.4 : look.hero === 0 ? 1.45 : 1;
    const wide = look.dashing ? 1.7 : look.hero === 1 ? 1.4 : 1;
    for (const [x, y] of design.engines) flame(ctx, x, y, -1, (24 + 7 * Math.sin(now / 28 + y)) * long, 5 * wide, HEROES[look.hero]!.flame);
  }
  if (look.brake) {
    const [x, y] = [15, 9 + look.level * 2];
    for (const side of [-1, 1]) flame(ctx, x, y * side, 1, 13 + 4 * Math.sin(now / 24 + side), 2.6);
  }
  ctx.globalCompositeOperation = 'source-over';

  ctx.drawImage(picture(look.level, look.hit ? '#ffffff' : color, look.hero, look.heroLevel >= GOLDEN_LEVEL), -REACH, -REACH, REACH * 2, REACH * 2);

  if (look.shield > 0 || look.shieldHit) {
    // The more shield there is, the brighter its edge. It lights up when something hits it, and once more when it breaks.
    const strength = Math.min(1, look.shield / 100);
    const lit = look.shieldHit || look.shieldUp;
    const bubble = ctx.createRadialGradient(0, 0, 16, 0, 0, 37);
    bubble.addColorStop(0, lit ? 'rgba(150, 220, 255, 0.15)' : 'rgba(120, 200, 255, 0)');
    bubble.addColorStop(1, `rgba(120, 205, 255, ${lit ? 0.75 : 0.28 + 0.22 * strength})`);
    ctx.fillStyle = bubble;
    ctx.strokeStyle = look.shieldHit ? '#ffffff' : `rgba(150, 225, 255, ${lit ? 1 : 0.5 + 0.5 * strength})`;
    ctx.lineWidth = lit ? 4 : 1.2 + 2 * strength;
    ctx.beginPath();
    ctx.arc(0, 0, 37, 0, 2 * Math.PI);
    ctx.fill();
    ctx.stroke();
  }
  ctx.restore();
}

const BRAKE_FLAME: [string, string] = ['110, 190, 255', '255, 110, 45'];

function flame(ctx: CanvasRenderingContext2D, x: number, y: number, direction: 1 | -1, length: number, width: number, [hot, tip] = BRAKE_FLAME): void {
  const heat = ctx.createLinearGradient(x, 0, x + direction * length, 0);
  heat.addColorStop(0, 'rgba(235, 248, 255, 0.95)');
  heat.addColorStop(0.25, `rgba(${hot}, 0.8)`);
  heat.addColorStop(0.65, `rgba(${tip}, 0.45)`);
  heat.addColorStop(1, `rgba(${tip}, 0)`);
  ctx.fillStyle = heat;
  ctx.beginPath();
  ctx.moveTo(x, y - width);
  ctx.quadraticCurveTo(x + direction * length * 0.5, y - width * 0.9, x + direction * length, y);
  ctx.quadraticCurveTo(x + direction * length * 0.5, y + width * 0.9, x, y + width);
  ctx.fill();
}

function paintShip(design: Design, color: string, hero: number, golden: boolean): HTMLCanvasElement {
  const pixels = REACH * 2 * DETAIL;
  return paint(pixels, pixels, (ctx) => {
    ctx.scale(DETAIL, DETAIL);
    ctx.translate(REACH, REACH);
    ctx.lineJoin = 'round';

    const both = (points: Point[], fill: string | CanvasGradient, line: string, width: number) => {
      for (const side of [1, -1]) {
        ctx.beginPath();
        for (const [x, y] of points) ctx.lineTo(x, y * side);
        ctx.closePath();
        ctx.fillStyle = fill;
        ctx.fill();
        ctx.strokeStyle = line;
        ctx.lineWidth = width;
        ctx.stroke();
      }
    };

    for (const [x, y] of design.engines) {
      ctx.fillStyle = '#2a3142';
      ctx.fillRect(x - 3, y - 4, 7, 8);
      ctx.fillStyle = '#7fd0ff';
      ctx.fillRect(x - 3, y - 2.5, 1.5, 5);
    }

    if (hero === 0) paintFins(ctx, design, color);
    if (hero === 3) paintClaws(ctx, design);

    const metal = ctx.createLinearGradient(0, -24, 0, 24);
    metal.addColorStop(0, '#8b98b3');
    metal.addColorStop(0.5, '#4b566d');
    metal.addColorStop(1, '#2b3347');
    const edge = golden ? '#ffd23d' : color;
    ctx.shadowColor = edge;
    ctx.shadowBlur = 5 * DETAIL;
    both(design.wings, metal, edge, golden ? 1.8 : 1.1);
    ctx.shadowBlur = 0;
    for (const part of design.trim) both(part, color, 'rgba(0, 0, 0, 0.35)', 0.5);

    // The hull is one shape, so that no seam shows down the middle.
    const hull = ctx.createLinearGradient(0, -11, 0, 11);
    hull.addColorStop(0, '#f2f6ff');
    hull.addColorStop(0.45, '#a9b5cc');
    hull.addColorStop(1, '#59657e');
    ctx.beginPath();
    for (const [x, y] of design.hull) ctx.lineTo(x, y);
    for (const [x, y] of [...design.hull].reverse()) ctx.lineTo(x, -y);
    ctx.closePath();
    ctx.fillStyle = hull;
    ctx.fill();
    ctx.strokeStyle = edge;
    ctx.lineWidth = golden ? 1.8 : 1.1;
    ctx.stroke();

    // A stripe in the ship's color along the back.
    ctx.fillStyle = color;
    ctx.fillRect(-13, -1.6, 12, 3.2);

    const { x, length, width } = design.cockpit;
    const glass = ctx.createLinearGradient(x - length, -width, x + length, width);
    glass.addColorStop(0, '#d8f4ff');
    glass.addColorStop(0.4, '#2f78b8');
    glass.addColorStop(1, '#0b1c38');
    ctx.fillStyle = glass;
    ctx.beginPath();
    ctx.ellipse(x, 0, length, width, 0, 0, 2 * Math.PI);
    ctx.fill();
    ctx.strokeStyle = 'rgba(10, 16, 30, 0.7)';
    ctx.lineWidth = 0.7;
    ctx.stroke();

    if (hero === 0) paintStripes(ctx, design);
    if (hero === 1) paintCargo(ctx, design);
    if (hero === 2) paintMagnet(ctx, design);
    if (hero === 4) paintHorn(ctx, design);
  });
}

/** The points of a shape and its mirror image, filled and outlined. */
function mirrored(ctx: CanvasRenderingContext2D, points: Point[], fill: string, line: string): void {
  for (const side of [1, -1]) {
    ctx.beginPath();
    for (const [x, y] of points) ctx.lineTo(x, y * side);
    ctx.closePath();
    ctx.fillStyle = fill;
    ctx.fill();
    ctx.strokeStyle = line;
    ctx.lineWidth = 0.9;
    ctx.stroke();
  }
}

const widthOf = (design: Design) => Math.max(...design.wings.map(([, y]) => y));

/** Vega: long fins that sweep back. */
function paintFins(ctx: CanvasRenderingContext2D, design: Design, color: string): void {
  const y = widthOf(design);
  mirrored(ctx, [[2, y * 0.45], [-14, y * 0.8], [-34, y + 5], [-25, y * 0.62], [-13, y * 0.3]], color, '#ffffff');
}

function paintStripes(ctx: CanvasRenderingContext2D, design: Design): void {
  const y = widthOf(design);
  ctx.strokeStyle = '#ffffff';
  ctx.lineWidth = 1.7;
  for (const side of [1, -1]) {
    ctx.beginPath();
    ctx.moveTo(-1, y * 0.5 * side);
    ctx.lineTo(-13, y * 0.86 * side);
    ctx.moveTo(-4, y * 0.42 * side);
    ctx.lineTo(-14, y * 0.68 * side);
    ctx.stroke();
  }
}

/** Bulk: riveted plates on the sides and a round dome. */
function paintCargo(ctx: CanvasRenderingContext2D, design: Design): void {
  const y = widthOf(design);
  mirrored(ctx, [[5, y * 0.36], [5, y * 0.92], [-14, y * 1.05], [-16, y * 0.36]], '#c98a3c', '#5a3913');
  ctx.fillStyle = '#ffe2a8';
  for (const side of [1, -1]) {
    for (const [px, py] of [[2.5, 0.46], [2.5, 0.83], [-5, 0.46], [-5, 0.88], [-13, 0.46], [-12, 0.93]] as const) {
      ctx.beginPath();
      ctx.arc(px, py * y * side, 1.1, 0, 2 * Math.PI);
      ctx.fill();
    }
  }
  const dome = ctx.createRadialGradient(4, -3, 1, 2, 0, 9);
  dome.addColorStop(0, '#ffffff');
  dome.addColorStop(0.35, '#ffe08a');
  dome.addColorStop(1, '#b06a14');
  ctx.fillStyle = dome;
  ctx.strokeStyle = '#5a3913';
  ctx.lineWidth = 1;
  ctx.beginPath();
  ctx.arc(2, 0, 8, 0, 2 * Math.PI);
  ctx.fill();
  ctx.stroke();
}

/** Magda: a horseshoe magnet that opens forward. */
function paintMagnet(ctx: CanvasRenderingContext2D, design: Design): void {
  const nose = design.hull[0]![0];
  ctx.lineCap = 'butt';
  for (const [width, fill] of [[8.4, '#3b0d12'], [6.8, '#ff3b46']] as const) {
    ctx.strokeStyle = fill;
    ctx.lineWidth = width;
    ctx.beginPath();
    ctx.moveTo(nose + 6, -10);
    ctx.lineTo(nose - 1, -10);
    ctx.arc(nose - 1, 0, 10, -Math.PI / 2, Math.PI / 2, true);
    ctx.lineTo(nose + 6, 10);
    ctx.stroke();
  }
  ctx.fillStyle = '#eef3ff';
  for (const side of [1, -1]) ctx.fillRect(nose + 3, side * 10 - 3.4, 6, 6.8);
}

/** Wilma: a brass horn on the nose, and two feathers. */
function paintHorn(ctx: CanvasRenderingContext2D, design: Design): void {
  const nose = design.hull[0]![0];
  ctx.lineCap = 'round';
  for (const side of [1, -1]) {
    ctx.strokeStyle = '#3fe0d0';
    ctx.lineWidth = 1.6;
    ctx.beginPath();
    ctx.moveTo(nose - 14, 3 * side);
    ctx.quadraticCurveTo(nose - 12, 17 * side, nose - 24, 25 * side);
    ctx.stroke();
    ctx.fillStyle = '#8ff5e8';
    ctx.beginPath();
    ctx.ellipse(nose - 21, 22 * side, 7, 3, side * -0.75 , 0, 2 * Math.PI);
    ctx.fill();
  }
  const brass = ctx.createLinearGradient(0, -9, 0, 9);
  brass.addColorStop(0, '#fff0a8');
  brass.addColorStop(0.5, '#e8a92c');
  brass.addColorStop(1, '#8a5a10');
  ctx.fillStyle = brass;
  ctx.strokeStyle = '#5c3b08';
  ctx.lineWidth = 0.9;
  ctx.beginPath();
  ctx.moveTo(nose - 7, -2.4);
  ctx.quadraticCurveTo(nose + 3, -2.6, nose + 9, -9.5);
  ctx.lineTo(nose + 9, 9.5);
  ctx.quadraticCurveTo(nose + 3, 2.6, nose - 7, 2.4);
  ctx.closePath();
  ctx.fill();
  ctx.stroke();
  ctx.fillStyle = '#5c3b08';
  ctx.beginPath();
  ctx.ellipse(nose + 9, 0, 2.2, 9.5, 0, 0, 2 * Math.PI);
  ctx.fill();
  ctx.stroke();
}

/** Flint: an arm with a claw on each side. */
function paintClaws(ctx: CanvasRenderingContext2D, design: Design): void {
  const y = widthOf(design);
  ctx.lineCap = 'round';
  ctx.lineJoin = 'round';
  for (const side of [1, -1]) {
    for (const [width, line] of [[5.4, '#4d3503'], [3.6, '#ffc531']] as const) {
      ctx.strokeStyle = line;
      ctx.lineWidth = width;
      ctx.beginPath();
      ctx.moveTo(-4, y * 0.6 * side);
      ctx.lineTo(9, (y + 2) * side);
      ctx.lineTo(20, y * 0.85 * side);
      ctx.stroke();
      ctx.lineWidth = width - 1;
      for (const turn of [1, -1]) {
        ctx.beginPath();
        ctx.moveTo(20, y * 0.85 * side);
        ctx.lineTo(27, (y * 0.85 + 6 * turn) * side);
        ctx.lineTo(34, (y * 0.85 + 2.2 * turn) * side);
        ctx.stroke();
      }
    }
  }
}

/** What to call a player in lists: the nickname, or else the color of the ship. */
export function nameOf(ship: { id: number; name: string; color: number; computer: boolean }, ownId: number): string {
  const name = ship.name || COLORS[ship.color % COLORS.length]!.name;
  return name + (ship.id === ownId ? ' (you)' : ship.computer ? ' (computer)' : '');
}
