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
function picture(level: number, color: string): HTMLCanvasElement {
  const key = `${level} ${color}`;
  let image = pictures.get(key);
  if (!image) {
    image = paintShip(DESIGNS[level] ?? DESIGNS[0]!, color);
    pictures.set(key, image);
  }
  return image;
}

export interface ShipLook { level: number; color: number; thrust: boolean; brake: boolean; shield: number; hit: boolean; ghost: boolean; protectedFor: number }

/** Seconds, as in server/Game/Ship.cs. */
const PROTECTED_SECONDS = 3;

/** Draws a ship at (0, 0) of ctx, pointing right. */
export function drawShip(ctx: CanvasRenderingContext2D, look: ShipLook, now: number): void {
  const design = DESIGNS[look.level] ?? DESIGNS[0]!;
  const color = COLORS[look.color % COLORS.length]!.value;
  ctx.save();
  ctx.scale(design.scale, design.scale);
  ctx.imageSmoothingQuality = 'high';
  if (look.ghost) {
    // Pale and see-through: this ship isn't here yet.
    ctx.globalAlpha = 0.55 + 0.15 * Math.sin(now / 130);
    ctx.drawImage(picture(look.level, '#b9dcff'), -REACH, -REACH, REACH * 2, REACH * 2);
    ctx.globalAlpha = 0.6;
    ctx.strokeStyle = '#b9dcff';
    ctx.lineWidth = 1.5;
    ctx.setLineDash([5, 6]);
    ctx.beginPath();
    ctx.arc(0, 0, 37, now / 700, now / 700 + 2 * Math.PI);
    ctx.stroke();
    ctx.restore();
    return;
  }
  if (look.protectedFor > 0) {
    // A ring that runs out together with the protection.
    ctx.strokeStyle = color;
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(0, 0, 37, 0, (2 * Math.PI * Math.min(look.protectedFor, PROTECTED_SECONDS)) / PROTECTED_SECONDS);
    ctx.stroke();
    ctx.globalAlpha = 0.75 + 0.25 * Math.sin(now / 90);
  }

  ctx.globalCompositeOperation = 'lighter';
  if (look.thrust) {
    for (const [x, y] of design.engines) flame(ctx, x, y, -1, 24 + 7 * Math.sin(now / 28 + y), 5);
  }
  if (look.brake) {
    const [x, y] = [15, 9 + look.level * 2];
    for (const side of [-1, 1]) flame(ctx, x, y * side, 1, 13 + 4 * Math.sin(now / 24 + side), 2.6);
  }
  ctx.globalCompositeOperation = 'source-over';

  ctx.drawImage(picture(look.level, look.hit ? '#ffffff' : color), -REACH, -REACH, REACH * 2, REACH * 2);

  if (look.shield > 0) {
    const bubble = ctx.createRadialGradient(0, 0, 20, 0, 0, 36);
    bubble.addColorStop(0, 'rgba(120, 200, 255, 0)');
    bubble.addColorStop(1, 'rgba(120, 200, 255, 0.4)');
    ctx.fillStyle = bubble;
    ctx.beginPath();
    ctx.arc(0, 0, 36, 0, 2 * Math.PI);
    ctx.fill();
  }
  ctx.restore();
}

function flame(ctx: CanvasRenderingContext2D, x: number, y: number, direction: 1 | -1, length: number, width: number): void {
  const heat = ctx.createLinearGradient(x, 0, x + direction * length, 0);
  heat.addColorStop(0, 'rgba(235, 248, 255, 0.95)');
  heat.addColorStop(0.25, 'rgba(110, 190, 255, 0.8)');
  heat.addColorStop(0.65, 'rgba(255, 130, 60, 0.4)');
  heat.addColorStop(1, 'rgba(255, 90, 30, 0)');
  ctx.fillStyle = heat;
  ctx.beginPath();
  ctx.moveTo(x, y - width);
  ctx.quadraticCurveTo(x + direction * length * 0.5, y - width * 0.9, x + direction * length, y);
  ctx.quadraticCurveTo(x + direction * length * 0.5, y + width * 0.9, x, y + width);
  ctx.fill();
}

function paintShip(design: Design, color: string): HTMLCanvasElement {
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

    const metal = ctx.createLinearGradient(0, -24, 0, 24);
    metal.addColorStop(0, '#8b98b3');
    metal.addColorStop(0.5, '#4b566d');
    metal.addColorStop(1, '#2b3347');
    ctx.shadowColor = color;
    ctx.shadowBlur = 5 * DETAIL;
    both(design.wings, metal, color, 1.1);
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
    ctx.strokeStyle = color;
    ctx.lineWidth = 1.1;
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
  });
}
