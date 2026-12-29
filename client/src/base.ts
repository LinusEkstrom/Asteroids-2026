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

  drawGun(ctx, condition.gun, color);
  if (condition.shieldComing > 0) drawShieldWork(ctx, radius, condition.workPaused, now);
  if (condition.healing > 0) drawWorkers(ctx, condition.workPaused, now);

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

/** Small workers in space suits, who walk around on the ring and mend it. Under attack they hide behind the house in the middle, and only peek out. */
function drawWorkers(ctx: CanvasRenderingContext2D, hides: boolean, now: number): void {
  const suits = ['#ff9238', '#ffe03d', '#f4f6fb', '#ff9238'];
  suits.forEach((suit, i) => {
    // Each works for a while, and then walks on to the next place.
    const time = now / 1000 + i * 1.7;
    const [round, part] = [Math.floor(time / 5), (time % 5) / 5];
    const walk = Math.max(0, (part - 0.7) / 0.3);
    const angle = (i * Math.PI) / 2 + 0.35 + (round + walk) * 0.5;
    const works = walk === 0;
    ctx.save();
    if (hides) {
      ctx.rotate((i * Math.PI) / 2 + 0.8);
      ctx.translate(30 + 2 * Math.sin(now / 200 + i * 2), 0);
      ctx.fillStyle = suit;
      circle(ctx, 0, 0, 6);
      ctx.fill();
      ctx.fillStyle = '#123055';
      circle(ctx, 1.6, 0, 3.6);
      ctx.fill();
      ctx.restore();
      return;
    }
    ctx.rotate(angle);
    ctx.translate(80, 0);
    ctx.rotate(Math.PI / 2); // Feet on the ring, and up is away from the station.
    ctx.scale(1.5, 1.5);
    drawWorker(ctx, suit, i, works, now);
    ctx.restore();
  });
}

/** Two workers who mend a ship, at (0, 0) of ctx and not turned with the ship. */
export function drawShipWorkers(ctx: CanvasRenderingContext2D, reach: number, now: number): void {
  for (const [i, side] of [-1, 1].entries()) {
    ctx.save();
    ctx.translate(side * reach, 9);
    ctx.scale(-side * 1.15, 1.15);
    drawWorker(ctx, i === 0 ? '#ff9238' : '#ffe03d', i, true, now);
    ctx.restore();
  }
}

/** One worker, standing at (0, 0) of ctx. Even ones hammer and odd ones weld. */
function drawWorker(ctx: CanvasRenderingContext2D, suit: string, i: number, works: boolean, now: number): void {
  ctx.lineCap = 'round';
  const step = works ? 1.8 : 1.8 + 2.2 * Math.sin(now / 70);
  ctx.strokeStyle = '#20283c';
  ctx.lineWidth = 6;
  const body = () => {
    ctx.beginPath();
    ctx.moveTo(-step, 0);
    ctx.lineTo(0, -5);
    ctx.lineTo(step, 0);
    ctx.moveTo(0, -5);
    ctx.lineTo(0, -10);
    ctx.stroke();
  };
  body();
  ctx.strokeStyle = suit;
  ctx.lineWidth = 3.6;
  body();
  ctx.fillStyle = suit;
  circle(ctx, 0, -14.5, 4.8);
  ctx.fill();
  ctx.fillStyle = '#123055';
  circle(ctx, 1.3, -14.5, 3);
  ctx.fill();
  // The arm swings a hammer, or welds.
  const welds = i % 2 === 1;
  const swing = works && !welds ? Math.abs(Math.sin(now / 110 + i)) * 1.5 : 0.2;
  ctx.translate(0, -9);
  ctx.rotate(works ? 0.9 - swing : 0.9);
  ctx.strokeStyle = suit;
  ctx.lineWidth = 2.6;
  ctx.beginPath();
  ctx.moveTo(0, 0);
  ctx.lineTo(7, 0);
  ctx.stroke();
  ctx.fillStyle = '#c7d0e2';
  ctx.fillRect(6.5, -4, 2.8, welds ? 5 : 8);
  if (works && (welds ? Math.sin(now / 37 + i) > -0.3 : swing < 0.25)) {
    ctx.globalCompositeOperation = 'lighter';
    ctx.strokeStyle = welds ? '#bff0ff' : '#ffd27a';
    ctx.lineWidth = 1.2;
    ctx.beginPath();
    for (let ray = 0; ray < 6; ray++) {
      const way = ray + now / 45;
      ctx.moveTo(9, 3);
      ctx.lineTo(9 + Math.cos(way) * (5 + (ray % 3) * 2), 3 + Math.sin(way) * (5 + (ray % 2) * 3));
    }
    ctx.stroke();
  }
}

/** The gun stands on the ring of the station and turns to whoever it fires at. Each step looks stronger. */
function drawGun(ctx: CanvasRenderingContext2D, { level, angle }: BaseCondition['gun'], color: string): void {
  ctx.save();
  ctx.rotate(angle);
  ctx.translate(76, 0);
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
