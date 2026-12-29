// The wrap examples are shared with server.tests/WrapMathTests.cs.
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { StateBuffer } from '../src/interpolation.ts';
import { delta, wrap } from '../src/wrap.ts';

const cases = JSON.parse(readFileSync(new URL('../../testcases/wrap.json', import.meta.url), 'utf8'));
const close = (actual: number, expected: number) => assert.ok(Math.abs(actual - expected) < 1e-9, `${actual} is not ${expected}`);

test('wrap matches the shared examples', () => {
  for (const c of cases.wrap) close(wrap(c.value, c.size), c.expected);
});

test('delta matches the shared examples', () => {
  for (const c of cases.delta) close(delta(c.a, c.b, c.size), c.expected);
});

test('a ship crossing an edge moves the short way between two states', () => {
  const buffer = new StateBuffer({ width: 3200, height: 1800, tickRate: 60 });
  const ship = { id: 1, color: 0, level: 0, maxHealth: 100, y: 900, angle: 0, thrust: false, brake: false, health: 100, shield: 0, respawnIn: 0, ghost: false, protectedFor: 0 };
  buffer.add({ type: 'state', tick: 60, ships: [{ ...ship, x: 3190 }], shots: [], rocks: [], wave: 0 }, 1000);
  buffer.add({ type: 'state', tick: 63, ships: [{ ...ship, x: 20 }], shots: [], rocks: [], wave: 0 }, 1050);
  // Drawn 75 ms late: at 1100 ms we are halfway between the two.
  close(buffer.at(1100).ships[0]!.x, 5);
});

test('a shot is drawn along its path, and not before it was fired', () => {
  const buffer = new StateBuffer({ width: 3200, height: 1800, tickRate: 60 });
  const shot = { color: 0, y: 900, vx: 1000, vy: 0 };
  buffer.add({ type: 'state', tick: 60, ships: [], shots: [], rocks: [], wave: 0 }, 1000);
  buffer.add({ type: 'state', tick: 63, ships: [], shots: [{ ...shot, x: 10, age: 0.04 }, { ...shot, x: 500, age: 0.01 }], rocks: [], wave: 0 }, 1050);
  // Halfway between the states is 25 ms before the second one. Only the first shot existed then.
  const { shots } = buffer.at(1100);
  assert.equal(shots.length, 1);
  close(shots[0]!.x, 3185);
});
