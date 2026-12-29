// The wrap examples are shared with server.tests/WrapMathTests.cs.
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { StateBuffer } from '../src/interpolation.ts';
import { refusal } from '../src/shop.ts';
import { news } from '../src/panel.ts';
import { viewFor } from '../src/view.ts';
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
  const ship = { id: 1, color: 0, level: 0, maxHealth: 100, y: 900, angle: 0, thrust: false, brake: false, health: 100, shield: 0, respawnIn: 0, ghost: false, protectedFor: 0, score: 0, coins: 0, weapon: 0, ammunition: [0, 0, 0, 0, 0], side: 0, inBase: false, canShop: false, owned: [0], computer: false };
  buffer.add({ type: 'state', computers: [0, 0], difficulty: 0, tick: 60, ships: [{ ...ship, x: 3190 }], shots: [], beams: [], pickups: [], rocks: [], wave: 0 }, 1000);
  buffer.add({ type: 'state', computers: [0, 0], difficulty: 0, tick: 63, ships: [{ ...ship, x: 20 }], shots: [], beams: [], pickups: [], rocks: [], wave: 0 }, 1050);
  // Drawn 75 ms late: at 1100 ms we are halfway between the two.
  close(buffer.at(1100).ships[0]!.x, 5);
});

test('a shot is drawn along its path, and not before it was fired', () => {
  const buffer = new StateBuffer({ width: 3200, height: 1800, tickRate: 60 });
  const shot = { kind: 0, color: 0, y: 900, vx: 1000, vy: 0 };
  buffer.add({ type: 'state', computers: [0, 0], difficulty: 0, tick: 60, ships: [], shots: [], beams: [], pickups: [], rocks: [], wave: 0 }, 1000);
  buffer.add({ type: 'state', computers: [0, 0], difficulty: 0, tick: 63, ships: [], shots: [{ ...shot, x: 10, age: 0.04 }, { ...shot, x: 500, age: 0.01 }], beams: [], pickups: [], rocks: [], wave: 0 }, 1050);
  // Halfway between the states is 25 ms before the second one. Only the first shot existed then.
  const { shots } = buffer.at(1100);
  assert.equal(shots.length, 1);
  close(shots[0]!.x, 3185);
});

test('collecting something is announced, but losing it is not', () => {
  const ship = { id: 1, color: 0, level: 0, x: 0, y: 0, maxHealth: 100, angle: 0, thrust: false, brake: false, health: 100, shield: 0, respawnIn: 0, ghost: false, protectedFor: 0, score: 0, coins: 3, weapon: 0, ammunition: [0, 0, 0, 0, 0], side: 0, inBase: false, canShop: false, owned: [0], computer: false };
  assert.equal(news(ship, ship), null);
  assert.equal(news(ship, { ...ship, coins: 28 }), '+25 coins');
  assert.equal(news(ship, { ...ship, coins: 4 }), '+1 coin');
  assert.equal(news(ship, { ...ship, ammunition: [0, 0, 15, 0, 0] }), 'Short laser. Press 3 to use it');
  assert.equal(news({ ...ship, shield: 50, ammunition: [0, 9, 0, 0, 0] }, { ...ship, coins: 1 }), null);
  assert.equal(news({ ...ship, health: 0 }, ship), null);
});

test('the shop says why something cannot be bought', () => {
  const ship = { id: 1, color: 0, level: 0, x: 0, y: 0, maxHealth: 100, angle: 0, thrust: false, brake: false, health: 100, shield: 0, respawnIn: 0, ghost: false, protectedFor: 0, score: 0, coins: 60, weapon: 0, ammunition: [0, 0, 0, 0, 0], side: 0, inBase: true, canShop: true, owned: [0], computer: false };
  assert.equal(refusal(0, ship, 30), null);
  assert.equal(refusal(0, ship, 61), 'Too few coins');
  assert.equal(refusal(5, ship, 25), 'Not damaged');
  assert.equal(refusal(5, { ...ship, health: 40 }, 25), null);
  assert.equal(refusal(4, { ...ship, shield: 100 }, 40), 'Full');
  assert.equal(refusal(7, { ...ship, owned: [0, 2] }, 400), null);
  assert.equal(refusal(7, { ...ship, owned: [0, 2], level: 2 }, 400), 'Flying it');
});

test('every window shape is filled and shows equally much of the world', () => {
  for (const [width, height] of [[1600, 900], [1270, 1268], [2560, 1268], [800, 1200]] as const) {
    const view = viewFor(width, height);
    assert.ok(Math.abs(view.width * view.height - 1600 * 900) < 1);
    close(view.width / view.height, width / height);
  }
  // Extreme shapes never show more than there is.
  for (const [width, height] of [[4000, 300], [200, 1500], [0, 0]] as const) {
    const view = viewFor(width, height);
    assert.ok(view.width <= 2600 && view.height <= 1700.001 && view.width > 0);
  }
});
