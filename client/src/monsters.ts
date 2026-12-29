import type { MonsterState } from './protocol.ts';

/** What is needed to draw a monster. The body is relative to its head. */
export type MonsterLook = Pick<MonsterState, 'angle' | 'age'> & { body: [number, number][]; hit: boolean };

/** Radius from the middle of the head to where a health bar fits. */
export const WORM_REACH = 30;

/** Draws a rock worm with its head at (0, 0) of ctx. It is drawn from the tail so that each ring lies over the one behind it. */
export function drawWorm(ctx: CanvasRenderingContext2D, { angle, age, body, hit }: MonsterLook, now: number): void {
  const emerging = Math.min(1, 0.4 + age);
  for (let i = body.length - 1; i > 0; i--) {
    const [x, y] = body[i]!;
    const [aheadX, aheadY] = body[i - 1]!;
    const taper = 1 - Math.max(0, i - body.length + 4) * 0.17;
    const radius = 17 * taper * emerging;
    ctx.save();
    ctx.translate(x, y);
    ctx.rotate(Math.atan2(aheadY - y, aheadX - x));
    // Light from inside shows between the plates, and runs along the body.
    const pulse = 0.55 + 0.45 * Math.sin(now / 160 + i * 0.9);
    ctx.fillStyle = `rgba(255, 140, 40, ${0.35 + 0.5 * pulse})`;
    ctx.beginPath();
    ctx.ellipse(0, 0, radius * 0.85, radius * 0.92, 0, 0, 2 * Math.PI);
    ctx.fill();
    const shell = ctx.createLinearGradient(0, -radius, 0, radius);
    shell.addColorStop(0, hit ? '#ffe9d0' : '#5c4a52');
    shell.addColorStop(0.45, hit ? '#ffffff' : '#a98a80');
    shell.addColorStop(1, hit ? '#ffd9b0' : '#33262f');
    ctx.fillStyle = shell;
    ctx.strokeStyle = 'rgba(20, 10, 14, 0.9)';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.ellipse(-radius * 0.12, 0, radius * 0.62, radius, 0, 0, 2 * Math.PI);
    ctx.fill();
    ctx.stroke();
    // A spike on each side.
    ctx.fillStyle = hit ? '#ffffff' : '#d9c3a5';
    for (const side of [-1, 1]) {
      ctx.beginPath();
      ctx.moveTo(4 * taper, side * radius * 0.86);
      ctx.lineTo(-9 * taper, side * (radius + 8 * taper));
      ctx.lineTo(-6 * taper, side * radius * 0.8);
      ctx.fill();
    }
    ctx.restore();
  }

  ctx.save();
  ctx.rotate(angle);
  ctx.scale(emerging, emerging);
  const jaw = 0.32 + 0.24 * Math.sin(now / 130);
  const glow = ctx.createRadialGradient(10, 0, 2, 10, 0, 44);
  glow.addColorStop(0, 'rgba(255, 150, 50, 0.55)');
  glow.addColorStop(1, 'rgba(255, 110, 20, 0)');
  ctx.fillStyle = glow;
  ctx.fillRect(-36, -46, 92, 92);
  // Pincers that open and close.
  ctx.fillStyle = hit ? '#ffffff' : '#e8d5b5';
  ctx.strokeStyle = 'rgba(20, 10, 14, 0.9)';
  ctx.lineWidth = 1.5;
  for (const side of [-1, 1]) {
    ctx.save();
    ctx.translate(12, side * 11);
    ctx.rotate(side * jaw);
    ctx.beginPath();
    ctx.moveTo(-2, side * -5);
    ctx.quadraticCurveTo(18, side * 6, 25, side * -9);
    ctx.quadraticCurveTo(12, side * -5, 4, side * -7);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
    ctx.restore();
  }
  const head = ctx.createRadialGradient(-5, -8, 3, 0, 0, 24);
  head.addColorStop(0, hit ? '#ffffff' : '#c7a596');
  head.addColorStop(0.6, hit ? '#ffe9d0' : '#7c5f60');
  head.addColorStop(1, hit ? '#ffd9b0' : '#3a2a33');
  ctx.fillStyle = head;
  ctx.beginPath();
  ctx.ellipse(0, 0, 21, 19, 0, 0, 2 * Math.PI);
  ctx.fill();
  ctx.stroke();
  // The mouth is a furnace.
  ctx.fillStyle = '#ff7a1e';
  ctx.beginPath();
  ctx.ellipse(14, 0, 5, 9 + jaw * 5, 0, 0, 2 * Math.PI);
  ctx.fill();
  ctx.fillStyle = '#ffe08a';
  ctx.beginPath();
  ctx.ellipse(15, 0, 2.5, 5 + jaw * 4, 0, 0, 2 * Math.PI);
  ctx.fill();
  for (const [x, y, size] of [[4, 10, 3.4], [4, -10, 3.4], [-4, 11, 2.2], [-4, -11, 2.2]] as const) {
    ctx.fillStyle = '#170a10';
    ctx.beginPath();
    ctx.arc(x, y, size + 1, 0, 2 * Math.PI);
    ctx.fill();
    ctx.fillStyle = '#ffd34d';
    ctx.beginPath();
    ctx.arc(x + 0.6, y, size * 0.7, 0, 2 * Math.PI);
    ctx.fill();
  }
  ctx.restore();
}
