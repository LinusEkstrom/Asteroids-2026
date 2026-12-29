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
