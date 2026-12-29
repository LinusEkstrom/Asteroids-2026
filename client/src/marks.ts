import { TEAMS } from './teams.ts';

/** What another ship is to us. */
export type Relation = 'teammate' | 'opponent';

export function relationTo(side: number, ownSide: number): Relation {
  return side === ownSide ? 'teammate' : 'opponent';
}

/**
 * Shows whether another ship is on our team, with a shape and a word as well as the color of its team:
 * a triangle over teammates, and the corners of a square around opponents. Shields and protection are round.
 */
export function drawMark(ctx: CanvasRenderingContext2D, relation: Relation, side: number, reach: number): void {
  ctx.save();
  ctx.fillStyle = ctx.strokeStyle = TEAMS[side]!.color;
  if (relation === 'teammate') {
    ctx.beginPath();
    ctx.moveTo(0, -reach + 3);
    ctx.lineTo(-10, -reach - 12);
    ctx.lineTo(10, -reach - 12);
    ctx.fill();
  } else {
    ctx.lineWidth = 3;
    ctx.lineCap = ctx.lineJoin = 'round';
    ctx.beginPath();
    for (const [h, v] of [[-1, -1], [1, -1], [1, 1], [-1, 1]] as const) {
      ctx.moveTo(h * reach, v * (reach - 12));
      ctx.lineTo(h * reach, v * reach);
      ctx.lineTo(h * (reach - 12), v * reach);
    }
    ctx.stroke();
  }
  ctx.font = '600 12px system-ui, sans-serif';
  ctx.textAlign = 'center';
  ctx.shadowColor = '#000';
  ctx.shadowBlur = 4;
  ctx.fillText(relation === 'teammate' ? 'Teammate' : 'Opponent', 0, reach + 17);
  ctx.restore();
}

/** The same shapes for the stats panel, in the color of the text around them. */
export function markIcon(relation: Relation): SVGElement {
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  const path = document.createElementNS('http://www.w3.org/2000/svg', 'path');
  svg.setAttribute('viewBox', '0 0 14 14');
  svg.setAttribute('aria-hidden', 'true');
  path.setAttribute('d', relation === 'teammate' ? 'M1 2h12L7 12z' : 'M1 5V1h4M9 1h4v4M13 9v4H9M5 13H1V9');
  path.setAttribute(relation === 'teammate' ? 'fill' : 'stroke', 'currentColor');
  if (relation === 'opponent') {
    path.setAttribute('fill', 'none');
    path.setAttribute('stroke-width', '2');
  }
  svg.append(path);
  return svg;
}
