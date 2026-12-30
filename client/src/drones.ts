import type { BaseCondition, FighterState, State } from './protocol.ts';
import { TEAMS } from './teams.ts';

/** A drone, and the team whose base it defends. */
export interface Drone extends FighterState { side: number }

/** All that fly, with numbers that are never the same for both teams. */
export function dronesOf(bases: BaseCondition[]): Drone[] {
  return bases.flatMap(({ drones }, side) => drones.flying.map((drone) => ({ ...drone, id: drone.id * 2 + side, side })));
}

/** Makes the drawing as large as what shots hit, a radius of 13 as in server/Game/Fighter.cs. */
const SCALE = 0.7;

/** Draws a drone at (0, 0) of ctx, turned the way it flies: a round body between four humming rotors, with a lamp in the color of its team. */
export function drawDrone(ctx: CanvasRenderingContext2D, { id, side, angle }: Drone, hit: boolean, now: number): void {
  const { color } = TEAMS[side]!;
  ctx.save();
  ctx.rotate(angle);
  ctx.scale(SCALE, SCALE);
  ctx.lineCap = 'round';
  for (const [x, y] of [[8, 9], [8, -9], [-8, 9], [-8, -9]] as const) {
    ctx.strokeStyle = hit ? '#ffffff' : '#7c8aa6';
    ctx.lineWidth = 3;
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.lineTo(x, y);
    ctx.stroke();
    ctx.fillStyle = `${color}40`;
    ctx.strokeStyle = color;
    ctx.lineWidth = 1.3;
    circle(ctx, x, y, 6);
    ctx.fill();
    ctx.stroke();
    // The blades.
    const turn = now / 28 + id + x * y;
    ctx.strokeStyle = 'rgba(255, 255, 255, 0.75)';
    ctx.beginPath();
    ctx.moveTo(x - Math.cos(turn) * 5, y - Math.sin(turn) * 5);
    ctx.lineTo(x + Math.cos(turn) * 5, y + Math.sin(turn) * 5);
    ctx.stroke();
  }
  // The barrel shows where the front is.
  ctx.strokeStyle = '#1b2233';
  ctx.lineWidth = 5;
  ctx.beginPath();
  ctx.moveTo(4, 0);
  ctx.lineTo(14, 0);
  ctx.stroke();
  ctx.strokeStyle = hit ? '#ffffff' : '#d5deee';
  ctx.lineWidth = 2.5;
  ctx.stroke();
  ctx.fillStyle = hit ? '#ffffff' : '#aab7cf';
  ctx.strokeStyle = '#1b2233';
  ctx.lineWidth = 1.5;
  circle(ctx, 0, 0, 7);
  ctx.fill();
  ctx.stroke();
  ctx.fillStyle = color;
  circle(ctx, 0, 0, 3.2);
  ctx.fill();
  ctx.restore();
}

/** What to say when something happens with the drones of either base, or null. */
export function droneNews(before: Pick<State, 'bases' | 'match'>, now: Pick<State, 'bases' | 'match'>, side: number): string | null {
  if (now.match.phase === 2 || before.match.number !== now.match.number) return null;
  const [was, is] = [before.bases, now.bases].map((bases) => bases.map((b) => b.drones)) as [BaseCondition['drones'][], BaseCondition['drones'][]];
  if (!was[side]!.installed && is[side]!.installed) return `Your base has drone defense now. ${is[side]!.most} drones launch, one every 10 seconds`;
  if (!was[1 - side]!.installed && is[1 - side]!.installed) return `The ${TEAMS[1 - side]!.name} have drones around their base now`;
  const left = (drones: BaseCondition['drones']) => drones.flying.length + drones.waiting;
  if (left(was[side]!) > 0 && left(is[side]!) === 0) return `All drones of your base are lost${now.match.baseSales ? '. Buy new ones in the shop' : ''}`;
  return null;
}

function circle(ctx: CanvasRenderingContext2D, x: number, y: number, radius: number): void {
  ctx.beginPath();
  ctx.arc(x, y, radius, 0, 2 * Math.PI);
}
