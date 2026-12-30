import { type Drone, dronesOf } from './drones.ts';
import type { BeamState, FighterState, MonsterState, PickupState, RockState, ShipState, ShotState, State, StationState } from './protocol.ts';
import { delta, wrap } from './wrap.ts';

/** How far behind the server we draw, so that there is normally a newer state to move towards. */
const DELAY_MS = 75;
/** When messages are this much later than the clock says, the server has paused, so set the clock again instead of drifting. In milliseconds. */
const PAUSED_MS = 250;
/** Seconds. */
const SHOTS_CATCH_UP = 0.5;

/** Everything that moves, at one moment. */
export interface Scene { ships: ShipState[]; shots: ShotState[]; beams: BeamState[]; rocks: RockState[]; pickups: PickupState[]; monsters: MonsterState[]; /** Where the gun of each base points, in the order of teams. */ guns: number[]; station: StationState | null; drones: Drone[] }

/** Turns 20 state messages a second into smooth movement. */
export class StateBuffer {
  private states: (Scene & { time: number })[] = [];
  private clockOffset: number | null = null;
  /** Milliseconds. */
  readonly delay = DELAY_MS;
  private readonly world: { width: number; height: number; tickRate: number };

  constructor(world: { width: number; height: number; tickRate: number }) {
    this.world = world;
  }

  add(state: State, now: number): void {
    const time = (state.tick * 1000) / this.world.tickRate;
    // Follow the fastest messages at once and drift slowly towards slower ones, so one late message changes little.
    const offset = time - now;
    this.clockOffset = this.clockOffset === null || offset > this.clockOffset || offset < this.clockOffset - PAUSED_MS
      ? offset
      : this.clockOffset + (offset - this.clockOffset) * 0.02;
    const { ships, shots, beams, rocks, pickups, monsters, station } = state;
    this.states.push({ time, ships, shots, beams, rocks, pickups, monsters, station, guns: state.bases.map((b) => b.gun.angle), drones: dronesOf(state.bases) });
    if (this.states.length > 20) this.states.shift();
  }

  /** Which moment of the server is drawn now, in milliseconds. */
  timeAt(now: number): number { return now + (this.clockOffset ?? 0) - DELAY_MS; }

  get newestTime(): number { return this.states.at(-1)?.time ?? 0; }

  /**
   * The shots, with those of our own color ahead of the others for a ship that is drawn ahead by lead milliseconds.
   * They leave the ship where we see it, and within half a second they are where they really are, so that they hit what we see.
   */
  shotsAt(now: number, color: number, lead: number): ShotState[] {
    const newest = this.states.at(-1);
    const { width, height } = this.world;
    const time = this.timeAt(now);
    const to = this.states.find((s) => s.time > time) ?? newest;
    if (!to || !newest) return [];
    const fresh = newest.shots.filter((s) => s.color === color && s.age * 1000 < newest.time - to.time);
    const own = [...to.shots.filter((s) => s.color === color).map((shot) => ({ shot, at: to.time })), ...fresh.map((shot) => ({ shot, at: newest.time }))];
    const ahead = lead / 1000;
    return [...this.at(now).shots.filter((s) => s.color !== color), ...own.flatMap(({ shot, at }) => {
      const real = shot.age - Math.max(0, at - time) / 1000;
      if (real < -ahead) return [];
      const age = real + ahead * Math.max(0, 1 - (real + ahead) / SHOTS_CATCH_UP);
      return [{ ...shot, age, x: wrap(shot.x + shot.vx * (age - shot.age), width), y: wrap(shot.y + shot.vy * (age - shot.age), height) }];
    })];
  }

  /** The game as it should be drawn now. */
  at(now: number): Scene {
    const time = this.timeAt(now);
    const next = this.states.findIndex((s) => s.time > time);
    if (next === -1) return this.states.at(-1) ?? { ships: [], shots: [], beams: [], rocks: [], pickups: [], monsters: [], guns: [], station: null, drones: [] };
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
      // A ship that came back or changed team jumps there instead of gliding.
      if (!a || a.health > 0 !== b.health > 0 || a.side !== b.side) return b;
      return {
        ...b,
        x: wrap(a.x + delta(a.x, b.x, width) * t, width),
        y: wrap(a.y + delta(a.y, b.y, height) * t, height),
        angle: a.angle + delta(a.angle, b.angle, 2 * Math.PI) * t,
      };
    });
    const monsters = to.monsters.map((b) => {
      const a = from.monsters.find((m) => m.id === b.id);
      const age = Math.max(0, b.age - seconds);
      const strikes = b.strikes.map((s) => ({ ...s, age: Math.max(0, s.age - seconds) }));
      if (!a) return { ...b, age, strikes };
      const glide = (last: number, next: number, size: number) => wrap(last + delta(last, next, size) * t, size);
      return {
        ...b, age, strikes,
        x: glide(a.x, b.x, width),
        y: glide(a.y, b.y, height),
        angle: a.angle + delta(a.angle, b.angle, 2 * Math.PI) * t,
        body: b.body.map((v, i) => (i < a.body.length ? glide(a.body[i]!, v, i % 2 === 0 ? width : height) : v)),
      };
    });
    const spin = (a: number | undefined, b: number) => (a === undefined ? b : a + delta(a, b, 2 * Math.PI) * t);
    const fly = <T extends FighterState>(last: T[] | undefined, next: T[]): T[] => next.map((b) => {
      const a = last?.find((f) => f.id === b.id);
      return a ? { ...b, x: wrap(a.x + delta(a.x, b.x, width) * t, width), y: wrap(a.y + delta(a.y, b.y, height) * t, height), angle: spin(a.angle, b.angle) } : b;
    });
    const station = to.station && {
      ...to.station,
      guns: to.station.guns.map((angle, i) => spin(from.station?.guns[i], angle)),
      stingers: fly(from.station?.stingers, to.station.stingers),
    };
    return {
      station,
      drones: fly(from.drones, to.drones),
      // Shots are drawn a little late, so their guns must be too.
      guns: to.guns.map((angle, i) => (from.guns[i] ?? angle) + delta(from.guns[i] ?? angle, angle, 2 * Math.PI) * t),
      monsters, ships, shots: rewind(to.shots), rocks: rewind(to.rocks), pickups: rewind(to.pickups),
      beams: to.beams.filter((b) => b.age >= seconds).map((b) => ({ ...b, age: b.age - seconds })),
    };
  }
}
