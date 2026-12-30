import { fly, type Flight } from './flight.ts';
import type { Scene, StateBuffer } from './interpolation.ts';
import type { Input, ShipState, State } from './protocol.ts';
import { HULL, SHIELD_RADIUS } from './station.ts';
import { delta, wrap } from './wrap.ts';

const TICK = 1 / 60; // seconds
/** Nearer than this the server answers so fast that there is nothing to win. In milliseconds. */
const NEAR_MS = 15;
/** Further ahead than this, guesses are more often wrong than right. */
const MOST_MS = 250;
/** How quickly a wrong guess is put right. */
const EASE_MS = 100;
/** Farther off than this, the ship jumps to its right place. */
const JUMP = 300;

const NOTHING: Input = { left: false, right: false, thrust: false, brake: false, fire: false };

interface World { width: number; height: number; bases: { side: number; x: number; y: number; radius: number }[] }

/**
 * Draws our own ship ahead of everything else by the time that messages travel, so that it answers the keys
 * as fast as with a server on the same computer. The server still decides: each state corrects the guess.
 */
export class OwnShip {
  /** Milliseconds. 0 leaves our ship as the server tells it. */
  lead = 0;
  /** How long a message to the server and back takes, in milliseconds. */
  private trip = 0;
  private trips: number[] = [];
  /** What was pressed, and when it reaches the server, on this page's clock but without the lead. */
  private inputs: { at: number; input: Input }[] = [{ at: -Infinity, input: NOTHING }];
  private wrong = { x: 0, y: 0, angle: 0, at: 0 };
  private newest: State | null = null;
  private readonly id: number;
  private readonly world: World;
  private buffer: StateBuffer;

  constructor(id: number, world: World, buffer: StateBuffer) {
    this.id = id;
    this.world = world;
    this.buffer = buffer;
  }

  press(input: Input, now: number): void {
    this.inputs.push({ at: now, input });
    if (this.inputs.length > 200) this.inputs.shift();
  }

  /** Takes in how long a message to the server and back took. */
  measured(trip: number, now: number): void {
    this.trips.push(trip);
    if (this.trips.length > 10) this.trips.shift();
    // Some answers get stuck on the way, so go by the faster ones.
    const typical = [...this.trips].sort((a, b) => a - b)[Math.floor(this.trips.length / 4)]!;
    this.keepPlace(now, () => {
      this.trip = typical;
      this.lead = typical < NEAR_MS ? 0 : Math.min(typical, MOST_MS);
    });
  }

  add(state: State, now: number): void {
    const before = this.find(this.newest);
    this.keepPlace(now, () => {
      this.buffer.add(state, now);
      this.newest = state;
    });
    const after = this.find(state);
    if (before && after && (before.side !== after.side || before.health <= 0 && after.health > 0)) this.wrong = { x: 0, y: 0, angle: 0, at: now };
  }

  /** Starts again with a new match. */
  restart(buffer: StateBuffer): void {
    this.buffer = buffer;
    this.newest = null;
    this.wrong = { x: 0, y: 0, angle: 0, at: 0 };
  }

  /** The game as it should be drawn now. */
  at(now: number): Scene {
    const scene = this.buffer.at(now);
    if (this.lead === 0 && this.wrong.x === 0 && this.wrong.y === 0 && this.wrong.angle === 0) return scene;
    const there = scene.ships.find((s) => s.id === this.id);
    const guess = this.guess(now);
    if (!there || !guess) return scene;
    const off = this.wrongAt(now);
    const { width, height } = this.world;
    const own = { ...guess, x: wrap(guess.x + off.x, width), y: wrap(guess.y + off.y, height), angle: guess.angle + off.angle };
    const [dx, dy] = [delta(there.x, own.x, width), delta(there.y, own.y, height)];
    return {
      ...scene,
      ships: scene.ships.map((s) => (s === there ? own : s)),
      shots: this.lead === 0 ? scene.shots : this.buffer.shotsAt(now, own.color, this.lead),
      // Our beams start at our ship and end where they really did.
      beams: scene.beams.map((b) => {
        if (b.color !== own.color) return b;
        const [x, y] = [Math.cos(b.angle) * b.length - dx, Math.sin(b.angle) * b.length - dy];
        return { ...b, x: wrap(b.x + dx, width), y: wrap(b.y + dy, height), angle: Math.atan2(y, x), length: Math.hypot(x, y) };
      }),
    };
  }

  private find(state: State | null): ShipState | undefined {
    return state?.ships.find((s) => s.id === this.id);
  }

  private guess(now: number): ShipState | undefined {
    const state = this.newest;
    const own = this.find(state);
    if (!state || !own) return undefined;
    const flying = own.health > 0 && state.match.phase !== 2 && state.room.startsIn === null;
    const time = this.buffer.timeAt(now) + (flying ? this.lead : 0);
    const from = this.buffer.newestTime;
    if (!flying || time <= from) return this.buffer.at(now + (flying ? this.lead : 0)).ships.find((s) => s.id === this.id);

    const sent = (moment: number) => now + (moment - time);
    let ship: Flight = { ...own, solid: own.protectedFor <= 0 && !own.ghost };
    let input = NOTHING;
    const { station } = state;
    // Ships bounce off the neutral station just like off the base of another team.
    const bases = station && station.arrivesIn <= 0 ? [...this.world.bases, { side: -1, x: station.x, y: station.y, radius: station.shield > 0 ? SHIELD_RADIUS : HULL }] : this.world.bases;
    const around = { ...this.world, bases, rocks: state.rocks, opening: state.match.phase === 0 };
    const total = Math.min(time - from, 2 * MOST_MS) / 1000;
    for (let done = 0; done < total; done += TICK) {
      const step = Math.min(TICK, total - done);
      // Our ship is drawn a little late, as at home, so what counts is what was pressed that much earlier.
      const pressedAt = sent(from + (done + step) * 1000) - this.buffer.delay - (this.trip - this.lead);
      input = [...this.inputs].reverse().find((i) => i.at <= pressedAt)?.input ?? NOTHING;
      ship = fly(ship, input, step, around, done);
    }
    return { ...own, x: ship.x, y: ship.y, angle: ship.angle, inBase: ship.inBase, thrust: input.thrust, brake: input.brake };
  }

  /** What is left of the last correction. */
  private wrongAt(now: number): { x: number; y: number; angle: number } {
    const left = Math.exp(-Math.max(0, now - this.wrong.at) / EASE_MS);
    if (left < 0.005) this.wrong = { x: 0, y: 0, angle: 0, at: now };
    return { x: this.wrong.x * left, y: this.wrong.y * left, angle: this.wrong.angle * left };
  }

  /** Lets something change without a visible jump. */
  private keepPlace(now: number, change: () => void): void {
    const led = this.lead > 0;
    const old = this.guess(now);
    const off = this.wrongAt(now);
    change();
    if (!led && this.lead === 0) return;
    const next = this.guess(now);
    if (!old || !next) return;
    const x = delta(next.x, old.x, this.world.width) + off.x;
    const y = delta(next.y, old.y, this.world.height) + off.y;
    this.wrong = Math.hypot(x, y) > JUMP ? { x: 0, y: 0, angle: 0, at: now } : { x, y, angle: delta(next.angle, old.angle, 2 * Math.PI) + off.angle, at: now };
  }
}
