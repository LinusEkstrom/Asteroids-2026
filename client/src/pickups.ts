import type { PickupState } from './protocol.ts';

/** Seconds until a pickup disappears, as in server/Game/Pickup.cs. */
const LIFETIME = 20;
const COINS: Record<number, string> = { 1: '#d99a5b', 5: '#dfe7f2', 25: '#ffd23d' };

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

/** Draws a coin or power-up at (0, 0) of ctx. Weapons show the number of their key. */
export function drawPickup(ctx: CanvasRenderingContext2D, pickup: PickupState, now: number): void {
  const left = LIFETIME - pickup.age;
  ctx.globalAlpha = left < 4 && Math.sin(now / 70) < 0 ? 0.25 : 1;
  if (pickup.kind === 0) drawCoin(ctx, pickup, now);
  else drawPowerUp(ctx, PICKUPS[pickup.kind] ?? PICKUPS[0]!, now + pickup.id * 300);
}

function glow(ctx: CanvasRenderingContext2D, color: string, radius: number): void {
  const light = ctx.createRadialGradient(0, 0, 0, 0, 0, radius);
  light.addColorStop(0, `${color}88`);
  light.addColorStop(1, `${color}00`);
  ctx.fillStyle = light;
  ctx.fillRect(-radius, -radius, radius * 2, radius * 2);
}

function drawCoin(ctx: CanvasRenderingContext2D, { id, value }: PickupState, now: number): void {
  const color = COINS[value] ?? COINS[25]!;
  const radius = value >= 25 ? 13 : value >= 5 ? 11 : 9;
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

function drawPowerUp(ctx: CanvasRenderingContext2D, { color, sign }: { color: string; sign: string }, now: number): void {
  glow(ctx, color, 38 + 5 * Math.sin(now / 250));
  ctx.fillStyle = '#111830e6';
  ctx.strokeStyle = color;
  ctx.lineWidth = 2.5;
  ctx.beginPath();
  ctx.roundRect(-15, -15, 30, 30, 8);
  ctx.fill();
  ctx.stroke();

  ctx.fillStyle = color;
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
