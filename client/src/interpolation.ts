import type { ShipState, State } from './protocol.ts';
import { delta, wrap } from './wrap.ts';

/** How far behind the server we draw, so that there is normally a newer state to move towards. */
const DELAY_MS = 75;

/** Turns 20 state messages a second into smooth movement. */
export class StateBuffer {
  private states: { time: number; ships: ShipState[] }[] = [];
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
    this.states.push({ time, ships: state.ships });
    if (this.states.length > 20) this.states.shift();
  }

  /** The ships as they should be drawn now. */
  at(now: number): ShipState[] {
    const time = now + (this.clockOffset ?? 0) - DELAY_MS;
    const next = this.states.findIndex((s) => s.time > time);
    if (next === -1) return this.states.at(-1)?.ships ?? [];
    const to = this.states[next]!;
    const from = this.states[next - 1];
    if (!from) return to.ships;

    const t = (time - from.time) / (to.time - from.time);
    const { width, height } = this.world;
    return to.ships.map((b) => {
      const a = from.ships.find((s) => s.id === b.id);
      // A ship that was just destroyed or came back jumps there instead of gliding.
      if (!a || a.health > 0 !== b.health > 0) return b;
      return {
        ...b,
        x: wrap(a.x + delta(a.x, b.x, width) * t, width),
        y: wrap(a.y + delta(a.y, b.y, height) * t, height),
        angle: a.angle + delta(a.angle, b.angle, 2 * Math.PI) * t,
      };
    });
  }
}
