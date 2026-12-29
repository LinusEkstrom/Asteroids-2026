// Runs the same examples as server.tests/WrapMathTests.cs.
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
  const ship = { id: 1, color: 0, level: 0, maxHealth: 100, y: 900, angle: 0, thrust: false, brake: false, health: 100, shield: 0, respawnIn: 0, protected: false };
  buffer.add({ type: 'state', tick: 60, ships: [{ ...ship, x: 3190 }] }, 1000);
  buffer.add({ type: 'state', tick: 63, ships: [{ ...ship, x: 20 }] }, 1050);
  // Drawn 75 ms late: at 1100 ms we are halfway between the two.
  close(buffer.at(1100)[0]!.x, 5);
});
