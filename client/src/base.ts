import type { BaseState } from './protocol.ts';
import { TEAMS } from './teams.ts';


/** Draws a home base at (0, 0) of ctx: a station with a turning ring under a see-through dome. */
export function drawBase(ctx: CanvasRenderingContext2D, base: BaseState, own: boolean, now: number): void {
  const color = TEAMS[base.side]!.color;
  const { radius } = base;

  const dome = ctx.createRadialGradient(0, 0, radius * 0.3, 0, 0, radius);
  dome.addColorStop(0, `${color}08`);
  dome.addColorStop(0.85, `${color}18`);
  dome.addColorStop(1, `${color}55`);
  ctx.fillStyle = dome;
  ctx.strokeStyle = `${color}cc`;
  ctx.lineWidth = 2;
  circle(ctx, 0, 0, radius);
  ctx.fill();
  ctx.stroke();

  ctx.save();
  ctx.rotate(now / 9000);
  ctx.strokeStyle = '#4a5670';
  ctx.lineWidth = 7;
  for (let i = 0; i < 3; i++) {
    const [x, y] = [Math.cos((i * Math.PI) / 3) * 70, Math.sin((i * Math.PI) / 3) * 70];
    ctx.beginPath();
    ctx.moveTo(-x, -y);
    ctx.lineTo(x, y);
    ctx.stroke();
  }
  for (const [width, line] of [[16, '#2c3448'], [10, '#7c8aa6'], [3, '#b9c5da']] as const) {
    ctx.lineWidth = width;
    ctx.strokeStyle = line;
    circle(ctx, 0, 0, 72);
    ctx.stroke();
  }
  for (let i = 0; i < 12; i++) {
    const angle = (i * Math.PI) / 6;
    const lit = Math.floor(now / 250) % 12 === i;
    ctx.fillStyle = lit ? '#ffffff' : color;
    ctx.globalAlpha = lit ? 1 : 0.55;
    circle(ctx, Math.cos(angle) * 72, Math.sin(angle) * 72, lit ? 4 : 2.8);
    ctx.fill();
  }
  ctx.restore();

  const hub = ctx.createRadialGradient(-8, -9, 2, 0, 0, 27);
  hub.addColorStop(0, '#d5deee');
  hub.addColorStop(1, '#3a445c');
  ctx.fillStyle = hub;
  circle(ctx, 0, 0, 26);
  ctx.fill();
  ctx.strokeStyle = color;
  ctx.lineWidth = 2.5;
  ctx.stroke();
  drawHouse(ctx, '#0e1a24', 0.8);

  ctx.fillStyle = color;
  ctx.font = '600 15px system-ui, sans-serif';
  ctx.textAlign = 'center';
  ctx.fillText(own ? 'Your base' : `Base of the ${TEAMS[base.side]!.name}`, 0, radius + 22);
}

/** A house at (0, 0) of ctx, to show the way home from the edge of the view. */
export function drawHomePointer(ctx: CanvasRenderingContext2D, direction: number, side: number): void {
  const { color } = TEAMS[side]!;
  ctx.fillStyle = '#0e1a24d0';
  ctx.strokeStyle = color;
  ctx.lineWidth = 2;
  circle(ctx, 0, 0, 17);
  ctx.fill();
  ctx.stroke();
  drawHouse(ctx, color, 0.75);
  ctx.rotate(direction);
  ctx.fillStyle = color;
  ctx.beginPath();
  ctx.moveTo(28, 0);
  ctx.lineTo(20, 6);
  ctx.lineTo(20, -6);
  ctx.fill();
}

function drawHouse(ctx: CanvasRenderingContext2D, color: string, scale: number): void {
  ctx.save();
  ctx.scale(scale, scale);
  ctx.fillStyle = color;
  ctx.beginPath();
  ctx.moveTo(0, -13);
  ctx.lineTo(14, 0);
  ctx.lineTo(9, 0);
  ctx.lineTo(9, 11);
  ctx.lineTo(3, 11);
  ctx.lineTo(3, 3);
  ctx.lineTo(-3, 3);
  ctx.lineTo(-3, 11);
  ctx.lineTo(-9, 11);
  ctx.lineTo(-9, 0);
  ctx.lineTo(-14, 0);
  ctx.fill();
  ctx.restore();
}

function circle(ctx: CanvasRenderingContext2D, x: number, y: number, radius: number): void {
  ctx.beginPath();
  ctx.arc(x, y, radius, 0, 2 * Math.PI);
}
