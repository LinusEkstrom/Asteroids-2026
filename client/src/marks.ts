import { TEAMS } from './teams.ts';

/** What another ship is to us. */
export type Relation = 'teammate' | 'opponent';

export function relationTo(side: number, ownSide: number): Relation {
  return side === ownSide ? 'teammate' : 'opponent';
}

/**
 * Shows whether another ship is on our team, with a small shape and a nickname or word as well as the color of its team:
 * a triangle over teammates and a diamond over opponents. Faint, so that it doesn't draw attention from the ship.
 */
export function drawMark(ctx: CanvasRenderingContext2D, relation: Relation, side: number, reach: number, name = '', level = 1): void {
  ctx.save();
  ctx.globalAlpha = 0.75;
  ctx.fillStyle = TEAMS[side]!.color;
  ctx.translate(0, -reach - 4);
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
  ctx.font = '500 11px system-ui, sans-serif';
  ctx.textAlign = 'center';
  ctx.shadowColor = '#000';
  ctx.shadowBlur = 4;
  ctx.fillText((name || (relation === 'teammate' ? 'Teammate' : 'Opponent')) + (level > 1 ? ` · level ${level}` : ''), 0, 2 * reach + 17);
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
