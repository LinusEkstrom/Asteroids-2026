import type { PickupState } from './protocol.ts';

/** Seconds until a pickup disappears, as in server/Game/Pickup.cs. */
const LIFETIME = 20;

/** In the order of PickupKind in server/Game/Pickup.cs. The first one, a coin, is drawn differently. */
const PICKUPS = [
  { color: '#ffd23d', sign: '' },
  { color: '#ff9b4a', sign: '2' },
  { color: '#ff5d7d', sign: '3' },
  { color: '#c77dff', sign: '4' },
  { color: '#ffe03d', sign: '5' },
  { color: '#58c8ff', sign: 'shield' },
  { color: '#5fe08a', sign: 'repair' },
];

/** Draws a coin or power-up at (0, 0) of ctx. Weapons show the number of their key, and shields and repairs how much they give. */
export function drawPickup(ctx: CanvasRenderingContext2D, pickup: PickupState, now: number): void {
  const left = LIFETIME - pickup.age;
  ctx.globalAlpha = left < 4 && Math.sin(now / 70) < 0 ? 0.25 : 1;
  if (pickup.kind === 0) drawCoin(ctx, pickup, now);
  else drawLevel(ctx, pickup.level, now + pickup.id * 300);
  if (pickup.kind !== 0) drawPowerUp(ctx, PICKUPS[pickup.kind] ?? PICKUPS[0]!, pickup.value, now + pickup.id * 300);
}

/** What lies behind a power-up: nothing for a common one, a blue ring for a good one, and turning golden rays for a rare one. */
function drawLevel(ctx: CanvasRenderingContext2D, level: number, now: number): void {
  if (level === 0) return;
  ctx.save();
  if (level === 2) {
    glow(ctx, '#ffd65c', 86 + 8 * Math.sin(now / 300));
    ctx.rotate(now / 1600);
    for (let i = 0; i < 10; i++) {
      const long = i % 2 === 0 ? 66 : 48;
      const ray = ctx.createLinearGradient(18, 0, long, 0);
      ray.addColorStop(0, 'rgba(255, 226, 130, 0.75)');
      ray.addColorStop(1, 'rgba(255, 200, 60, 0)');
      ctx.fillStyle = ray;
      ctx.beginPath();
      ctx.moveTo(16, -5);
      ctx.lineTo(long, 0);
      ctx.lineTo(16, 5);
      ctx.fill();
      ctx.rotate(Math.PI / 5);
    }
  } else glow(ctx, '#9fd4ff', 58 + 5 * Math.sin(now / 300));
  ctx.strokeStyle = level === 2 ? '#ffe49a' : '#b9e0ff';
  ctx.lineWidth = level === 2 ? 2.5 : 2;
  ctx.beginPath();
  ctx.arc(0, 0, 32 + 1.5 * Math.sin(now / 200), 0, 2 * Math.PI);
  ctx.stroke();
  ctx.restore();
}

function glow(ctx: CanvasRenderingContext2D, color: string, radius: number): void {
  const light = ctx.createRadialGradient(0, 0, 0, 0, 0, radius);
  light.addColorStop(0, `${color}88`);
  light.addColorStop(1, `${color}00`);
  ctx.fillStyle = light;
  ctx.fillRect(-radius, -radius, radius * 2, radius * 2);
}

function drawCoin(ctx: CanvasRenderingContext2D, { id, value }: PickupState, now: number): void {
  const color = value >= 25 ? '#ffd23d' : value >= 10 ? '#dfe7f2' : '#d99a5b';
  const radius = value >= 25 ? 13 : value >= 10 ? 11 : 9;
  glow(ctx, color, radius * 2.2);
  // Squeezed sideways, it looks as if it turns.
  ctx.scale(0.25 + 0.75 * Math.abs(Math.cos(now / 450 + id)), 1);
  ctx.fillStyle = color;
  ctx.strokeStyle = '#ffffffcc';
  ctx.lineWidth = 1.5;
  ctx.beginPath();
  ctx.arc(0, 0, radius, 0, 2 * Math.PI);
  ctx.fill();
  ctx.stroke();
  ctx.strokeStyle = '#00000055';
  ctx.beginPath();
  ctx.arc(0, 0, radius * 0.65, 0, 2 * Math.PI);
  ctx.stroke();
}

function drawPowerUp(ctx: CanvasRenderingContext2D, { color, sign }: { color: string; sign: string }, value: number, now: number): void {
  const size = value >= 100 ? 1.3 : value >= 50 ? 1.15 : value > 0 ? 0.95 : 1;
  ctx.scale(size, size);
  glow(ctx, color, (value >= 100 ? 46 : 38) + 5 * Math.sin(now / 250));
  ctx.fillStyle = '#111830e6';
  ctx.strokeStyle = color;
  ctx.lineWidth = 2.5;
  ctx.beginPath();
  ctx.roundRect(-15, -15, 30, 30, 8);
  ctx.fill();
  ctx.stroke();

  ctx.fillStyle = color;
  if (value > 0) {
    ctx.font = '800 11px system-ui, sans-serif';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(String(value), 0, 9);
    ctx.translate(0, -4);
    ctx.scale(0.72, 0.72);
  }
  ctx.beginPath();
  if (sign === 'shield') {
    ctx.moveTo(0, -9);
    ctx.lineTo(8, -6);
    ctx.quadraticCurveTo(8, 5, 0, 10);
    ctx.quadraticCurveTo(-8, 5, -8, -6);
    ctx.fill();
  } else if (sign === 'repair') {
    ctx.rect(-3, -9, 6, 18);
    ctx.rect(-9, -3, 18, 6);
    ctx.fill();
  } else {
    ctx.font = '700 20px system-ui, sans-serif';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(sign, 0, 1);
  }
}
