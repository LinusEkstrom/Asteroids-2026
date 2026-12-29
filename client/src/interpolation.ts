import type { BeamState, PickupState, RockState, ShipState, ShotState, State } from './protocol.ts';
import { delta, wrap } from './wrap.ts';

/** How far behind the server we draw, so that there is normally a newer state to move towards. */
const DELAY_MS = 75;

/** Everything that moves, at one moment. */
export interface Scene { ships: ShipState[]; shots: ShotState[]; beams: BeamState[]; rocks: RockState[]; pickups: PickupState[] }

/** Turns 20 state messages a second into smooth movement. */
export class StateBuffer {
  private states: (Scene & { time: number })[] = [];
  private clockOffset: number | null = null;
  private readonly world: { width: number; height: number; tickRate: number };

  constructor(world: { width: number; height: number; tickRate: number }) {
    this.world = world;
  }

  add(state: State, now: number): void {
    const time = (state.tick * 1000) / this.world.tickRate;
    // Follow the fastest messages at once and drift slowly towards slower ones, so one late message changes little.
    const offset = time - now;
    this.clockOffset = this.clockOffset === null || offset > this.clockOffset
      ? offset
      : this.clockOffset + (offset - this.clockOffset) * 0.02;
    const { ships, shots, beams, rocks, pickups } = state;
    this.states.push({ time, ships, shots, beams, rocks, pickups });
    if (this.states.length > 20) this.states.shift();
  }

  /** The game as it should be drawn now. */
  at(now: number): Scene {
    const time = now + (this.clockOffset ?? 0) - DELAY_MS;
    const next = this.states.findIndex((s) => s.time > time);
    if (next === -1) return this.states.at(-1) ?? { ships: [], shots: [], beams: [], rocks: [], pickups: [] };
    const to = this.states[next]!;
    const from = this.states[next - 1];
    if (!from) return to;

    const t = (time - from.time) / (to.time - from.time);
    const { width, height } = this.world;
    // Shots, rocks and pickups move in straight lines, so go back along their path, but not to before they existed.
    const seconds = (to.time - time) / 1000;
    const rewind = <T extends { x: number; y: number; vx: number; vy: number; age: number }>(things: T[]): T[] =>
      things.filter((o) => o.age >= seconds).map((o) => ({
        ...o,
        x: wrap(o.x - o.vx * seconds, width),
        y: wrap(o.y - o.vy * seconds, height),
      }));
    const ships = to.ships.map((b) => {
      const a = from.ships.find((s) => s.id === b.id);
      // A ship that was just destroyed or came back jumps there instead of gliding.
      if (!a || a.health > 0 !== b.health > 0 || a.ghost !== b.ghost) return b;
      return {
        ...b,
        x: wrap(a.x + delta(a.x, b.x, width) * t, width),
        y: wrap(a.y + delta(a.y, b.y, height) * t, height),
        angle: a.angle + delta(a.angle, b.angle, 2 * Math.PI) * t,
      };
    });
    return {
      ships, shots: rewind(to.shots), rocks: rewind(to.rocks), pickups: rewind(to.pickups),
      beams: to.beams.filter((b) => b.age >= seconds).map((b) => ({ ...b, age: b.age - seconds })),
    };
  }
}
