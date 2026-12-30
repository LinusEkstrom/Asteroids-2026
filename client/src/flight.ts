// How a ship flies, for our own ship when the server is far away. server/Game/Ship.cs decides, and this follows the same rules.
// testcases/flight.json checks both.

import type { Input, RockState } from './protocol.ts';
import { ROCK_RADIUS } from './rocks.ts';
import { delta, wrap } from './wrap.ts';

export interface Flight {
  x: number; y: number; angle: number; vx: number; vy: number;
  /** Goes down slowly after a dash. */
  topSpeed: number;
  /** Seconds. */
  dashFor: number;
  slow: boolean; inBase: boolean; level: number; hero: number; side: number;
  /** Rocks can't hit a protected ship or a ghost. */
  solid: boolean;
}

export interface Surroundings {
  width: number; height: number;
  bases: { side: number; x: number; y: number; radius: number }[];
  /** Where they are when the flight starts. */
  rocks: Pick<RockState, 'x' | 'y' | 'vx' | 'vy' | 'size' | 'thrown'>[];
  /** Ships can't leave their base yet. */
  opening: boolean;
}

const SHIPS = [{ radius: 18, acceleration: 420, braking: 420 }, { radius: 22, acceleration: 350, braking: 340 }, { radius: 27, acceleration: 290, braking: 270 }];
/** Only the first two heroes fly differently. */
const HEROES = [{ acceleration: 1.15, topSpeed: 1.1 }, { acceleration: 0.85, topSpeed: 1 }];
const OTHERS = { acceleration: 1, topSpeed: 1 };
const TURN_SPEED = 4;
const DRAG = 0.35;
const BASE_DRAG = 1.75;
const BASE_BRAKING = 15;
const MAX_SPEED = 520;
const DASH_SPEED = 950;
const DASH_PUSH = 2200;
const SLOW = 0.5;
const BOUNCINESS = 0.9;
const BASE_BOUNCINESS = 0.6;
/** With a joystick a ship first turns roughly the right way, and thrusts then. In radians. */
const FACING = 1;

/** The ship a moment later. since is how long ago the flight started, for the rocks. */
export function fly(ship: Flight, input: Input, seconds: number, around: Surroundings, since: number): Flight {
  const { width, height } = around;
  const kind = SHIPS[ship.level]!;
  const hero = HEROES[ship.hero] ?? OTHERS;
  // Aim is where a joystick points, and push how far out it is.
  const stick = input.aim != null;
  const off = stick ? delta(ship.angle, input.aim!, 2 * Math.PI) : 0;
  const most = TURN_SPEED * seconds;
  const angle = ship.angle + (stick ? Math.max(-most, Math.min(most, off)) : (Number(input.right) - Number(input.left)) * most);
  const thrusts = input.thrust && Math.abs(off) < FACING;
  const share = input.push ?? 1;
  const wanted = stick && share < 1 ? share * MAX_SPEED * hero.topSpeed : Infinity;
  let { vx, vy } = ship;
  const push = (force: number) => { vx += Math.cos(angle) * force * seconds; vy += Math.sin(angle) * force * seconds; };
  if (thrusts) {
    const forward = vx * Math.cos(angle) + vy * Math.sin(angle);
    push(Math.max(0, Math.min(kind.acceleration * hero.acceleration, (wanted - forward) / seconds)));
  }
  const dashFor = ship.inBase ? 0 : Math.max(0, ship.dashFor - seconds);
  if (dashFor > 0) push(DASH_PUSH);
  const topSpeed = dashFor > 0 ? DASH_SPEED : Math.max(MAX_SPEED * hero.topSpeed * (ship.slow ? SLOW : 1), ship.topSpeed - 900 * seconds);

  let scale = Math.exp(-DRAG * seconds);
  const speed = Math.hypot(vx, vy) * scale;
  if (speed > topSpeed) scale *= topSpeed / speed;
  if (input.brake && speed > 0) scale *= Math.max(0, 1 - (kind.braking * seconds) / Math.min(speed, topSpeed));
  else if (thrusts && dashFor <= 0 && speed > wanted) scale *= 1 - Math.min(kind.braking * seconds, speed - wanted) / speed;
  if (ship.inBase && !input.thrust && speed > 0) scale *= Math.max(0, Math.exp(-BASE_DRAG * seconds) - (BASE_BRAKING * seconds) / Math.min(speed, topSpeed));
  vx *= scale;
  vy *= scale;
  let x = ship.x + vx * seconds;
  let y = ship.y + vy * seconds;

  /** Puts the ship at a distance from something that it touches, and turns its speed around. weight is the share of the bounce that the ship takes. */
  const bounce = (other: { x: number; y: number; vx: number; vy: number }, least: number, weight: number, bounciness = BOUNCINESS) => {
    const dx = delta(other.x, x, width);
    const dy = delta(other.y, y, height);
    const distance = Math.hypot(dx, dy);
    if (distance >= least || distance === 0) return;
    const [nx, ny] = [dx / distance, dy / distance];
    x = other.x + nx * least;
    y = other.y + ny * least;
    const inwards = (other.vx - vx) * nx + (other.vy - vy) * ny;
    if (inwards <= 0) return;
    vx += inwards * (1 + bounciness) * weight * nx;
    vy += inwards * (1 + bounciness) * weight * ny;
  };
  let inBase = false;
  for (const base of around.bases) {
    if (base.side !== ship.side) {
      bounce({ ...base, vx: 0, vy: 0 }, base.radius + kind.radius, 1, BASE_BOUNCINESS);
      continue;
    }
    const [dx, dy] = [delta(base.x, x, width), delta(base.y, y, height)];
    const distance = Math.hypot(dx, dy);
    const most = base.radius - kind.radius;
    if (around.opening && distance > most) [x, y, vx, vy] = [base.x + (dx / distance) * most, base.y + (dy / distance) * most, 0, 0];
    inBase = distance < base.radius || around.opening;
  }
  if (ship.solid && !inBase) for (const rock of around.rocks) {
    if (rock.thrown) continue;
    const radius = ROCK_RADIUS[rock.size]!;
    const at = since + seconds;
    bounce({ x: rock.x + rock.vx * at, y: rock.y + rock.vy * at, vx: rock.vx, vy: rock.vy }, radius + kind.radius, radius ** 2 / (radius ** 2 + kind.radius ** 2));
  }
  return { ...ship, x: wrap(x, width), y: wrap(y, height), angle, vx, vy, topSpeed, dashFor, inBase };
}
