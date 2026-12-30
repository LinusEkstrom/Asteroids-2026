import type { BaseCondition, BaseState } from './protocol.ts';
import { TEAMS } from './teams.ts';

export interface BaseLook {
  own: boolean;
  condition: BaseCondition;
  /** Lost shield or health just now. */
  hit: boolean;
  /** Under its name. */
  note: string;
}

/** Two bars above a base: shield and health. */
function drawBars(ctx: CanvasRenderingContext2D, y: number, { shield, startShield, health, maxHealth, healing, shieldComing }: BaseCondition): void {
  const width = 130;
  ctx.font = '600 11px system-ui, sans-serif';
  ctx.textBaseline = 'middle';
  for (const [i, [value, full, color]] of ([[shield, startShield, '#58c8ff'], [health, maxHealth, health < maxHealth * 0.3 ? '#ff7f7f' : '#5fe08a']] as const).entries()) {
    const top = y + i * 13;
    ctx.fillStyle = '#0a1020cc';
    ctx.fillRect(-width / 2, top, width, 8);
    ctx.fillStyle = color;
    ctx.fillRect(-width / 2, top, width * Math.min(1, value / full), 8);
    ctx.textAlign = 'left';
    ctx.fillText(`${percent(value, full)}${(i === 1 ? healing : shieldComing) > 0 ? ' +' : ''}`, width / 2 + 7, top + 4.5);
  }
  ctx.textBaseline = 'alphabetic';
}

/** Never says 0% while there is something left. */
export function percent(value: number, full: number): string {
  return `${Math.ceil((value / full) * 100)}%`;
}

function drawWreck(ctx: CanvasRenderingContext2D, now: number): void {
  ctx.save();
  ctx.rotate(now / 30000);
  ctx.lineWidth = 11;
  for (const [from, to, away] of [[0.2, 1.3, 6], [1.9, 2.7, 14], [3.3, 4.6, 9], [5.0, 5.7, 18]] as const) {
    const middle = (from + to) / 2;
    ctx.strokeStyle = '#3d455a';
    ctx.beginPath();
    ctx.arc(Math.cos(middle) * away, Math.sin(middle) * away, 72, from, to);
    ctx.stroke();
  }
  ctx.fillStyle = '#2b3143';
  circle(ctx, 5, -3, 20);
  ctx.fill();
  ctx.globalAlpha = 0.5 + 0.3 * Math.sin(now / 160);
  ctx.fillStyle = '#ff8a3c';
  circle(ctx, 9, 2, 6);
  ctx.fill();
  ctx.restore();
}

/**
 * Draws a home base at (0, 0) of ctx: a station with a turning ring under a see-through dome.
 * The dome's edge is the shield. It fades as the shield weakens, and is only a dotted line when it is gone.
 */
export function drawBase(ctx: CanvasRenderingContext2D, base: BaseState, { own, condition, hit, note }: BaseLook, now: number): void {
  const color = TEAMS[base.side]!.color;
  const { radius } = base;
  if (condition.health <= 0) return drawWreck(ctx, now);
  const shield = Math.min(1, condition.shield / condition.startShield);
  const { step, fires } = damageOf(condition);

  const dome = ctx.createRadialGradient(0, 0, radius * 0.3, 0, 0, radius);
  dome.addColorStop(0, `${color}08`);
  dome.addColorStop(0.85, `${color}18`);
  dome.addColorStop(1, `${color}55`);
  ctx.save();
  ctx.globalAlpha = shield > 0 ? 0.35 + 0.65 * shield : 0.25;
  ctx.fillStyle = dome;
  ctx.strokeStyle = `${color}cc`;
  ctx.lineWidth = 2 + 4 * shield;
  if (shield <= 0) ctx.setLineDash([3, 14]);
  circle(ctx, 0, 0, radius);
  ctx.fill();
  ctx.stroke();
  ctx.restore();

  ctx.save();
  ctx.rotate(ringTurn(now));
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
    // The lights fail now and then when it is about to fall apart.
    ctx.globalAlpha = step === 3 && Math.sin(now / 90 + i * 5) + Math.sin(now / 370 + i) > 0.6 ? 0.08 : lit ? 1 : 0.55;
    circle(ctx, Math.cos(angle) * 72, Math.sin(angle) * 72, lit ? 4 : 2.8);
    ctx.fill();
  }
  ctx.restore();

  if (fires > 0) drawBurns(ctx, step, fires, now);
  drawGun(ctx, condition.gun, color);
  if (condition.shieldComing > 0) drawShieldWork(ctx, radius, condition.workPaused, now);
  if (fires > 0) drawFires(ctx, step, fires, now);
  if (condition.healing > 0) drawWorkers(ctx, fires, condition.workPaused, now);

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

  if (hit) {
    ctx.fillStyle = shield > 0 ? '#58c8ff44' : '#ff5a3c66';
    circle(ctx, 0, 0, shield > 0 ? radius : 80);
    ctx.fill();
  }
  drawBars(ctx, -radius - 36, condition);

  ctx.fillStyle = color;
  ctx.font = '600 15px system-ui, sans-serif';
  ctx.textAlign = 'center';
  ctx.fillText(own ? 'Your base' : `Base of the ${TEAMS[base.side]!.name}`, 0, radius + 22);
  ctx.font = '13px system-ui, sans-serif';
  ctx.fillStyle = '#b8c4d6';
  ctx.fillText(note, 0, radius + 40);
}

/** Lights that run around the edge while bought shield builds up. They stop while the base is under attack. */
function drawShieldWork(ctx: CanvasRenderingContext2D, radius: number, paused: boolean, now: number): void {
  const parts = 14;
  const turn = paused ? 0 : now / 650;
  ctx.save();
  ctx.globalCompositeOperation = 'lighter';
  ctx.strokeStyle = '#7fdcff';
  ctx.lineCap = 'round';
  for (let light = 0; light < 3; light++) {
    for (let i = 0; i < parts; i++) {
      const angle = turn + (light * 2 * Math.PI) / 3 - i * 0.055;
      ctx.globalAlpha = (paused ? 0.25 : 0.95) * (1 - i / parts) ** 1.6;
      ctx.lineWidth = 11 * (1 - i / parts) + 2;
      ctx.beginPath();
      ctx.arc(0, 0, radius, angle - 0.06, angle);
      ctx.stroke();
    }
  }
  if (!paused) {
    // A wave that rises from the station to the edge.
    const t = (now % 1600) / 1600;
    ctx.globalAlpha = 0.45 * Math.sin(Math.PI * t);
    ctx.lineWidth = 3;
    circle(ctx, 0, 0, 80 + (radius - 80) * t);
    ctx.stroke();
  }
  ctx.restore();
}

/** Where it burns, as angles on the ring. The first burns below 75% health, three below 50% and all below 25%. */
const FIRES = [0.5, 2.7, 4.6, 1.6, 3.7, 5.6];

/** How badly a base is damaged, from 0 to 3, and how many fires that means. */
export function damageOf({ health, maxHealth }: { health: number; maxHealth: number }): { step: number; fires: number } {
  const share = health / maxHealth;
  const step = share < 0.25 ? 3 : share < 0.5 ? 2 : share < 0.75 ? 1 : 0;
  return { step, fires: [0, 1, 3, FIRES.length][step]! };
}

/** The ring turns slowly, and everything on it turns along. */
const ringTurn = (now: number) => now / 9000;

/** Burn marks and cracks on the ring, below the flames. */
function drawBurns(ctx: CanvasRenderingContext2D, step: number, fires: number, now: number): void {
  ctx.save();
  ctx.rotate(ringTurn(now));
  for (const angle of FIRES.slice(0, fires)) {
    ctx.save();
    ctx.rotate(angle);
    ctx.translate(72, 0);
    const soot = ctx.createRadialGradient(0, 0, 2, 0, 0, 21);
    soot.addColorStop(0, 'rgba(12, 8, 8, 0.95)');
    soot.addColorStop(1, 'rgba(12, 8, 8, 0)');
    ctx.fillStyle = soot;
    ctx.fillRect(-21, -21, 42, 42);
    if (step >= 2) {
      ctx.strokeStyle = '#0b0a10';
      ctx.lineWidth = 2;
      ctx.beginPath();
      for (const side of [-1, 1]) {
        ctx.moveTo(-8, side * 9);
        ctx.lineTo(-2, side * 15);
        ctx.lineTo(1, side * 12);
        ctx.lineTo(8, side * 21);
      }
      ctx.stroke();
    }
    ctx.restore();
  }
  ctx.restore();
}

/** A flickering flame at (0, 0) of ctx, which points right. */
export function drawFlame(ctx: CanvasRenderingContext2D, now: number, seed: number): void {
  ctx.globalCompositeOperation = 'lighter';
  const flicker = (speed: number, shift: number) => 0.5 + 0.5 * Math.sin(now / speed + shift + seed * 2);
  const light = ctx.createRadialGradient(4, 0, 1, 4, 0, 27);
  light.addColorStop(0, `rgba(255, 150, 50, ${0.4 + 0.15 * flicker(70, 0)})`);
  light.addColorStop(1, 'rgba(255, 80, 0, 0)');
  ctx.fillStyle = light;
  ctx.fillRect(-23, -27, 54, 54);
  ctx.globalCompositeOperation = 'source-over';
  for (const [color, share] of [['#ff5a1c', 1], ['#ff9d2e', 0.68], ['#fff0a0', 0.36]] as const) {
    ctx.fillStyle = color;
    ctx.beginPath();
    ctx.moveTo(-4, -9 * share);
    for (const [n, side] of [-6, 0, 6].entries()) {
      const tip = (11 + 9 * flicker(60 + n * 17, n * 2) + (side === 0 ? 7 : 0)) * share;
      ctx.quadraticCurveTo(tip * 0.4, (side - 4) * share, tip, side * share + 2 * Math.sin(now / 90 + n));
      ctx.quadraticCurveTo(tip * 0.4, (side + 3) * share, 1, (side + 3) * share);
    }
    ctx.lineTo(-4, 9 * share);
    ctx.closePath();
    ctx.fill();
  }
}

/** Flames and smoke, which drift away from the station. */
function drawFires(ctx: CanvasRenderingContext2D, step: number, fires: number, now: number): void {
  const size = [0, 0.8, 1, 1.35][step]!;
  ctx.save();
  ctx.rotate(ringTurn(now));
  FIRES.slice(0, fires).forEach((angle, i) => {
    ctx.save();
    ctx.rotate(angle);
    ctx.translate(74, 0);
    ctx.scale(size, size);
    for (let puff = 0; puff < 2 + step; puff++) {
      const t = (now / 2200 + puff / (2 + step) + i * 0.37) % 1;
      ctx.fillStyle = `rgba(74, 72, 82, ${(0.2 + 0.08 * step) * (1 - t) * Math.min(1, t * 5)})`;
      circle(ctx, 8 + t * 44, Math.sin(t * 5 + i * 2 + puff) * 8, 5 + t * 12);
      ctx.fill();
    }
    drawFlame(ctx, now, i);
    // In the worst case sparks fly too.
    if (step === 3) {
      ctx.fillStyle = '#ffd98a';
      for (let spark = 0; spark < 4; spark++) {
        const t = (now / 700 + spark * 0.27 + i * 0.19) % 1;
        ctx.globalAlpha = 1 - t;
        ctx.fillRect(6 + t * 34, Math.sin(spark * 9 + i) * (6 + t * 20), 2, 2);
      }
    }
    ctx.restore();
  });
  ctx.restore();
}

/**
 * Small workers in space suits. There is one at each fire, who puts it out, and when nothing burns, a single one walks around on the ring and welds.
 * Under attack they hide behind the house in the middle, and only peek out.
 */
function drawWorkers(ctx: CanvasRenderingContext2D, fires: number, hides: boolean, now: number): void {
  for (let i = 0; i < Math.max(1, fires); i++) {
    ctx.save();
    if (hides) {
      ctx.rotate((i * Math.PI) / 3 + 0.8);
      ctx.translate(28 + 1.5 * Math.sin(now / 200 + i * 2), 0);
      ctx.fillStyle = '#e8edf6';
      circle(ctx, 0, 0, 3);
      ctx.fill();
      ctx.fillStyle = '#1b2a44';
      circle(ctx, 0.8, 0, 1.8);
      ctx.fill();
      ctx.restore();
      continue;
    }
    // Welds for a while, and then walks on to the next place.
    const [round, part] = [Math.floor(now / 5000), (now % 5000) / 5000];
    const walk = fires > 0 ? 0 : Math.max(0, (part - 0.7) / 0.3);
    // Next to the fire, with the face towards it.
    ctx.rotate(ringTurn(now) + (fires > 0 ? FIRES[i]! - 0.4 : 0.35 + (round + walk) * 0.5));
    ctx.translate(80, 0);
    ctx.rotate(Math.PI / 2); // Feet on the ring, and up is away from the station.
    ctx.scale(0.75, 0.75);
    drawWorker(ctx, i, walk === 0 ? (fires > 0 ? 'sprays' : 'welds') : 'walks', now);
    ctx.restore();
  }
}

/** Two workers who mend a ship, at (0, 0) of ctx and not turned with the ship. */
export function drawShipWorkers(ctx: CanvasRenderingContext2D, reach: number, now: number): void {
  for (const [i, side] of [-1, 1].entries()) {
    ctx.save();
    ctx.translate(side * (reach - 6), 5);
    ctx.scale(-side * 0.6, 0.6);
    drawWorker(ctx, i, 'welds', now);
    ctx.restore();
  }
}

/** One worker in a plain space suit, standing at (0, 0) of ctx. */
function drawWorker(ctx: CanvasRenderingContext2D, i: number, does: 'walks' | 'welds' | 'sprays', now: number): void {
  const works = does !== 'walks';
  const step = works ? 1.4 : 1.4 + 2 * Math.sin(now / 90 + i);
  ctx.lineCap = 'round';
  // The pack with air, on the back.
  ctx.fillStyle = '#5b6780';
  ctx.fillRect(-5, -12, 3.5, 7);
  ctx.strokeStyle = '#c9d2e2';
  ctx.lineWidth = 2.6;
  ctx.beginPath();
  ctx.moveTo(-step, 0);
  ctx.lineTo(0, -5);
  ctx.lineTo(step, 0);
  ctx.stroke();
  ctx.lineWidth = 4;
  ctx.beginPath();
  ctx.moveTo(0, -5.5);
  ctx.lineTo(0, -10);
  ctx.stroke();
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.moveTo(0.5, -9);
  ctx.lineTo(works ? 6 : 3, works ? -5 : -5.5);
  ctx.stroke();
  ctx.fillStyle = '#e8edf6';
  circle(ctx, 0.4, -14, 3.3);
  ctx.fill();
  ctx.fillStyle = '#1b2a44';
  circle(ctx, 1.5, -14, 2);
  ctx.fill();
  if (does === 'sprays') {
    // Foam that spreads towards the fire.
    for (let puff = 0; puff < 6; puff++) {
      const t = (now / 450 + puff / 6 + i * 0.13) % 1;
      ctx.fillStyle = `rgba(225, 242, 255, ${0.85 * (1 - t)})`;
      circle(ctx, 7 + t * 24, -5 + Math.sin(puff * 4 + i) * 5 * t, 1.2 + t * 3.8);
      ctx.fill();
    }
    return;
  }
  // The torch goes on and off, not in step with the others.
  if (!works || Math.sin(now / 400 + i * 2.1) < -0.4) return;
  const flicker = 0.7 + 0.3 * Math.sin(now / 23 + i);
  const light = ctx.createRadialGradient(8, -3.5, 0, 8, -3.5, 13);
  light.addColorStop(0, `rgba(235, 250, 255, ${flicker})`);
  light.addColorStop(0.25, `rgba(120, 200, 255, ${0.6 * flicker})`);
  light.addColorStop(1, 'rgba(60, 140, 255, 0)');
  ctx.globalCompositeOperation = 'lighter';
  ctx.fillStyle = light;
  ctx.fillRect(-5, -17, 26, 26);
}

/** The gun stands on the ring of the station and turns to whoever it fires at. Each step looks stronger. */
function drawGun(ctx: CanvasRenderingContext2D, { level, angle }: BaseCondition['gun'], color: string): void {
  ctx.save();
  ctx.rotate(angle);
  ctx.translate(96, 0); // So far out that shots start at the end of the barrel.
  const barrels = [[0], [-6, 6], [0], [0]][level - 1]!;
  const [length, width] = [[34, 7], [36, 6], [38, 13], [42, 9]][level - 1]!;
  for (const y of barrels) {
    ctx.fillStyle = '#8d9ab5';
    ctx.strokeStyle = '#1b2233';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.rect(4, y - width! / 2, length! - 4, width!);
    ctx.fill();
    ctx.stroke();
    ctx.fillStyle = color;
    ctx.fillRect(length! - 6, y - width! / 2 - 1.5, 6, width! + 3);
  }
  ctx.fillStyle = '#56627c';
  circle(ctx, 0, 0, 15);
  ctx.fill();
  ctx.stroke();
  ctx.fillStyle = color;
  if (level === 4) {
    ctx.shadowColor = color;
    ctx.shadowBlur = 14;
  }
  circle(ctx, 0, 0, level === 4 ? 8 : 5);
  ctx.fill();
  ctx.restore();
}

/** Where the gun of the other base starts to fire, shown to whoever comes near. */
export function drawGunRange(ctx: CanvasRenderingContext2D, side: number, range: number, distance: number): void {
  const near = Math.min(1, Math.max(0, (range + 300 - distance) / 200));
  if (near === 0) return;
  ctx.save();
  ctx.globalAlpha = near * 0.45;
  ctx.strokeStyle = TEAMS[side]!.color;
  ctx.lineWidth = 2;
  ctx.setLineDash([10, 16]);
  circle(ctx, 0, 0, range);
  ctx.stroke();
  ctx.restore();
}

/** A house at (0, 0) of ctx, to show the way home from the edge of the view. */
export function drawHomePointer(ctx: CanvasRenderingContext2D, direction: number, side: number, hit: boolean, now: number): void {
  // It flashes while the base is under attack.
  const color = hit && Math.sin(now / 60) > 0 ? '#ff4040' : TEAMS[side]!.color;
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
