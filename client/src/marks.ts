import { TEAMS } from './teams.ts';

/** What another ship is to us. */
export type Relation = 'teammate' | 'opponent';

export function relationTo(side: number, ownSide: number): Relation {
  return side === ownSide ? 'teammate' : 'opponent';
}

/** A triangle for teammates and a diamond for opponents. */
function drawShape(ctx: CanvasRenderingContext2D, relation: Relation): void {
  ctx.beginPath();
  if (relation === 'teammate') {
    ctx.moveTo(0, 5);
    ctx.lineTo(-7, -5);
    ctx.lineTo(7, -5);
  } else {
    ctx.moveTo(0, 7);
    ctx.lineTo(-6, 0);
    ctx.lineTo(0, -7);
    ctx.lineTo(6, 0);
  }
  ctx.fill();
}

/**
 * Shows whether another ship is on our team, with a small shape and a nickname or word as well as the color of its team:
 * a triangle over teammates and a diamond over opponents. Faint, so that it doesn't draw attention from the ship.
 */
export function drawMark(ctx: CanvasRenderingContext2D, relation: Relation, side: number, reach: number, name = '', level = 1, textSize = 1): void {
  ctx.save();
  ctx.globalAlpha = 0.75;
  ctx.fillStyle = TEAMS[side]!.color;
  ctx.translate(0, -reach - 4);
  drawShape(ctx, relation);
  ctx.font = `500 ${11 * textSize}px system-ui, sans-serif`;
  ctx.textAlign = 'center';
  ctx.shadowColor = '#000';
  ctx.shadowBlur = 4;
  ctx.fillText((name || (relation === 'teammate' ? 'Teammate' : 'Opponent')) + (level > 1 ? ` · level ${level}` : ''), 0, 2 * reach + 8 + 9 * textSize);
  ctx.restore();
}

/** Hearts that rise from a charmed monster at (0, 0) of ctx, with the mark of the team that it helps. They fade in its last seconds. */
export function drawCharmed(ctx: CanvasRenderingContext2D, relation: Relation, side: number, left: number, reach: number, small: boolean, now: number, counts = !small): void {
  ctx.save();
  ctx.fillStyle = '#ff7ab8';
  const strength = left < 3 ? 0.35 + 0.35 * Math.sin(now / 90) : 1;
  const count = small ? 1 : 3;
  for (let i = 0; i < count; i++) {
    const t = (now / 1500 + i / count + (small ? reach * 0.13 : 0)) % 1;
    ctx.save();
    ctx.globalAlpha = strength * Math.sin(Math.PI * t) * 0.95;
    ctx.translate((i - (count - 1) / 2) * 15 + 5 * Math.sin(now / 260 + i * 2), -reach - 12 - 26 * t);
    ctx.scale(small ? 0.75 : 1.15, small ? 0.75 : 1.15);
    ctx.beginPath();
    ctx.moveTo(0, 6);
    ctx.bezierCurveTo(-11, -2, -5, -9, 0, -4);
    ctx.bezierCurveTo(5, -9, 11, -2, 0, 6);
    ctx.fill();
    ctx.restore();
  }
  // The seconds left, once for a swarm.
  if (counts) {
    ctx.save();
    ctx.translate(reach + 24, 0);
    write(ctx, String(Math.ceil(left)), 6, 17, left < 5 ? '#ffd0e4' : '#ff9ccb');
    ctx.restore();
  }
  ctx.globalAlpha = 0.85;
  ctx.fillStyle = TEAMS[side]!.color;
  ctx.translate(0, -reach - 2);
  drawShape(ctx, relation);
  ctx.restore();
}

/** Notes of a whistle that circle whoever it stopped, at (0, 0) of ctx. */
export function drawDizzy(ctx: CanvasRenderingContext2D, reach: number, now: number): void {
  ctx.save();
  ctx.font = '700 17px system-ui, sans-serif';
  ctx.textAlign = 'center';
  ctx.fillStyle = '#8ff5e8';
  ctx.shadowColor = '#0a2a30';
  ctx.shadowBlur = 4;
  for (let i = 0; i < 3; i++) {
    const turn = now / 330 + (i * 2 * Math.PI) / 3;
    ctx.fillText('♪', Math.cos(turn) * reach, 6 + Math.sin(turn) * reach * 0.45 - reach * 0.4);
  }
  ctx.restore();
}

/** The level of a monster, below its health bar. */
export function drawMonsterLevel(ctx: CanvasRenderingContext2D, level: number, reach: number): void {
  write(ctx, `Lv ${level}`, reach + 41, 12, 'rgba(214, 226, 245, 0.85)');
}

/** Says that a skill did nothing to a monster. */
export function drawTooStrong(ctx: CanvasRenderingContext2D, reach: number): void {
  write(ctx, 'Too strong', -reach - 22, 17, '#ffb37a');
}

function write(ctx: CanvasRenderingContext2D, text: string, y: number, size: number, color: string): void {
  ctx.save();
  ctx.font = `700 ${size}px system-ui, sans-serif`;
  ctx.textAlign = 'center';
  ctx.lineWidth = 3;
  ctx.strokeStyle = '#050812';
  ctx.strokeText(text, 0, y);
  ctx.fillStyle = color;
  ctx.fillText(text, 0, y);
  ctx.restore();
}

/** The bars that show how much shield and health another ship has left, as shares of its own maximum. Null for one that has lost nothing and has no shield. */
export function barsFor({ health, maxHealth, shield }: { health: number; maxHealth: number; shield: number }): { shield: number; health: number } | null {
  if (shield <= 0 && health >= maxHealth) return null;
  return { shield: Math.min(1, shield / MAX_SHIELD), health: health / maxHealth };
}
const MAX_SHIELD = 100;

/** Below this share of its health a ship is about to be lost. */
const LOW = 0.25;

/** The bars of our own ship. They always show, are a bit larger, and flash when little health is left. */
export function drawOwnBars(ctx: CanvasRenderingContext2D, { health, maxHealth, shield }: { health: number; maxHealth: number; shield: number }, reach: number, now: number): void {
  const [width, height, top] = [62, 5, reach + 4];
  const share = health / maxHealth;
  const low = share < LOW;
  const flash = low ? 0.5 + 0.5 * Math.sin(now / 110) : 0;
  const rows = [[Math.min(1, shield / MAX_SHIELD), '#5cc4ff'], [share, low ? `rgb(255, ${70 + 130 * flash}, ${60 + 120 * flash})` : share < 0.5 ? '#ffc95c' : '#5fe08a']] as const;
  ctx.save();
  ctx.globalAlpha = 0.95;
  if (low) {
    ctx.shadowColor = '#ff3b30';
    ctx.shadowBlur = 6 + 14 * flash;
  }
  ctx.fillStyle = low ? `rgb(${150 + 105 * flash}, 45, 40)` : 'rgba(8, 12, 24, 0.8)';
  ctx.fillRect(-width / 2 - 1.5, top - 1.5, width + 3, rows.length * (height + 1.5) + 1.5);
  ctx.shadowBlur = 0;
  rows.forEach(([part, color], i) => {
    const y = top + i * (height + 1.5);
    ctx.fillStyle = low ? '#3a1216' : '#3a4152';
    ctx.fillRect(-width / 2, y, width, height);
    if (part <= 0) return;
    ctx.fillStyle = color;
    ctx.fillRect(-width / 2, y, Math.max(1, width * part), height);
  });
  ctx.restore();
}

/** Two thin bars below the name of a ship at (0, 0) of ctx, in the colors of those of a base. */
export function drawBars(ctx: CanvasRenderingContext2D, bars: { shield: number; health: number }, reach: number, width = 46): void {
  const rows = [[bars.shield, '#5cc4ff'], [bars.health, bars.health <= 0.3 ? '#ff7f7f' : '#5fe08a']] as const;
  ctx.globalAlpha = 0.9;
  rows.forEach(([share, color], i) => {
    if (i === 0 && share <= 0) return;
    const y = reach + 19 + i * 5;
    ctx.fillStyle = 'rgba(8, 12, 24, 0.8)';
    ctx.fillRect(-width / 2 - 1, y - 1, width + 2, 5);
    ctx.fillStyle = 'rgba(255, 255, 255, 0.25)';
    ctx.fillRect(-width / 2, y, width, 3);
    ctx.fillStyle = color;
    ctx.fillRect(-width / 2, y, Math.max(1, width * share), 3);
  });
}

/** The same shapes for the stats panel, in the color of the text around them. */
export function markIcon(relation: Relation): SVGElement {
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  const path = document.createElementNS('http://www.w3.org/2000/svg', 'path');
  svg.setAttribute('viewBox', '0 0 14 14');
  svg.setAttribute('aria-hidden', 'true');
  path.setAttribute('d', relation === 'teammate' ? 'M1 2h12L7 12z' : 'M7 0l6 7-6 7-6-7z');
  path.setAttribute('fill', 'currentColor');
  svg.append(path);
  return svg;
}
