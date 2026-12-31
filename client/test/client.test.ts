// The wrap examples are shared with server.tests/WrapMathTests.cs.
import { missingFrom, readBrowser, readReturn, writeBrowser } from '../src/account.ts';
import { adviceFor } from '../src/full-screen.ts';
import { sizeFor } from '../src/screen.ts';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { levelGain, whyNoSkill } from '../src/heroes.ts';
import { droneNews, dronesOf } from '../src/drones.ts';
import { StateBuffer } from '../src/interpolation.ts';
import { fly, type Flight } from '../src/flight.ts';
import { OwnShip } from '../src/own-ship.ts';
import { damageOf } from '../src/base.ts';
import { gulperNews, isPulled, krakenNews } from '../src/monsters.ts';
import { wearOf } from '../src/ships.ts';
import { barsFor, relationTo } from '../src/marks.ts';
import { whyNot } from '../src/panel.ts';
import { Arrivals, ITEMS, priceOf, refusal } from '../src/shop.ts';
import { news, workNotice } from '../src/panel.ts';
import { isOwnerPage, problemFor } from '../src/owner.ts';
import { compare, describeStatistics, favorite, playedFor } from '../src/statistics.ts';
import { firstLevel, placeOf, scoresOn } from '../src/scores.ts';
import { describeGame, readChoice } from '../src/start.ts';
import { nameOf } from '../src/ships.ts';
import { clock, noteFor } from '../src/render.ts';
import type { MonsterState, ShipState, State } from '../src/protocol.ts';
import { placesOf } from '../src/room.ts';
import { helpNote, mostHelpFor } from '../src/help.ts';
import { placeIn } from '../src/join.ts';
import { stationNews } from '../src/station.ts';
import { outcome } from '../src/results.ts';
import { listen } from '../src/sound.ts';
import { stickAt } from '../src/touch.ts';
import { viewFor } from '../src/view.ts';
import { delta, wrap } from '../src/wrap.ts';

const cases = JSON.parse(readFileSync(new URL('../../testcases/wrap.json', import.meta.url), 'utf8'));
const close = (actual: number, expected: number) => assert.ok(Math.abs(actual - expected) < 1e-9, `${actual} is not ${expected}`);

const NO_DRONES = { installed: false, waiting: 0, nextIn: 0, most: 5, price: 15, flying: [] };

test('wrap matches the shared examples', () => {
  for (const c of cases.wrap) close(wrap(c.value, c.size), c.expected);
});

test('delta matches the shared examples', () => {
  for (const c of cases.delta) close(delta(c.a, c.b, c.size), c.expected);
});

test('our own ship flies like on the server', () => {
  // server.tests/FlightTests.cs made these.
  const examples = JSON.parse(readFileSync(new URL('../../testcases/flight.json', import.meta.url), 'utf8'));
  for (const { flight, bases, end, startTopSpeed, startDashFor } of examples) {
    let ship: Flight = { ...flight, side: 0, solid: true, topSpeed: startTopSpeed, dashFor: startDashFor, inBase: Math.hypot(flight.x - bases[0].x, flight.y - bases[0].y) < bases[0].radius };
    let ticks = 0;
    for (const leg of flight.legs) for (let i = 0; i < leg.ticks; i++) ship = fly(ship, { ...leg, fire: false }, 1 / 60, { width: 4800, height: 2700, bases, rocks: flight.rocks, opening: false }, ticks++ / 60);
    const off = Math.hypot(delta(ship.x, end.x, 4800), delta(ship.y, end.y, 2700)) + Math.hypot(ship.vx - end.vx, ship.vy - end.vy) + Math.abs(delta(ship.angle, end.angle, 2 * Math.PI));
    assert.ok(off < 1e-6, `${flight.name}: ${off} off`);
  }
});

/** Flies with some keys against a server that is trip milliseconds away and back. Returns where our ship is drawn, every 5 ms. */
function flyFrom(trip: number, jitter = 0): { x: number; y: number }[] {
  const world = { width: 4800, height: 2700, tickRate: 60, bases: [] };
  const buffer = new StateBuffer(world);
  const own = new OwnShip(1, world, buffer);
  const keys = [[300, 'thrust', true], [700, 'right', true], [1000, 'right', false], [1400, 'thrust', false], [1500, 'brake', true], [1800, 'brake', false]] as const;
  let input = { left: false, right: false, thrust: false, brake: false, fire: false };
  let pressed = input;
  let ship: Flight = { x: 4700, y: 1000, angle: 0, vx: 100, vy: 0, topSpeed: 520, dashFor: 0, slow: false, inBase: false, level: 0, hero: 2, side: 0, solid: true };
  const toServer: { at: number; input: typeof input }[] = [];
  const toPage: { at: number; state: State }[] = [];
  const drawn: { x: number; y: number }[] = [];
  let tick = 0;
  let late = 0;
  own.press(input, 0);
  if (trip > 0) own.measured(trip, 0);
  for (let now = 0; now < 2500; now += 5) {
    for (const [at, key, down] of keys) if (at === now) {
      pressed = { ...pressed, [key]: down };
      own.press(pressed, now);
      toServer.push({ at: now + trip / 2, input: pressed });
    }
    while ((tick + 1) * (1000 / 60) <= now) {
      while (toServer[0] && toServer[0].at <= (tick + 1) * (1000 / 60)) input = toServer.shift()!.input;
      ship = fly(ship, input, 1 / 60, { ...world, rocks: [], opening: false }, 0);
      tick++;
      if (tick % 3 === 0) toPage.push({ at: now + trip / 2 + (late++ % 4 === 1 ? jitter : 0), state: { tick, room: { startsIn: null }, match: { phase: 1 }, bases: [], shots: [], beams: [], rocks: [], pickups: [], monsters: [],
        ships: [{ ...ship, id: 1, health: 100, protectedFor: 0, ghost: false, color: 0 }] } as unknown as State });
    }
    while (toPage[0] && toPage[0].at <= now) own.add(toPage.shift()!.state, now);
    const seen = own.at(now).ships[0];
    drawn.push(seen ?? { x: NaN, y: NaN });
  }
  return drawn;
}

test('our own ship answers the keys as fast from far away as at home', () => {
  const home = flyFrom(0);
  for (const [trip, jitter, most] of [[40, 0, 8], [120, 0, 8], [200, 0, 12], [200, 40, 12], [400, 0, 60]] as const) {
    const far = flyFrom(trip, jitter);
    let worst = 0;
    let jump = 0;
    for (let i = 100; i < far.length; i++) {
      worst = Math.max(worst, Math.hypot(delta(home[i]!.x, far[i]!.x, 4800), delta(home[i]!.y, far[i]!.y, 2700)));
      jump = Math.max(jump, Math.hypot(delta(far[i - 1]!.x, far[i]!.x, 4800), delta(far[i - 1]!.y, far[i]!.y, 2700)));
    }
    assert.ok(worst < most, `${trip} ms: ${worst} pixels from where it is at home`);
    // At top speed 5 ms are 2.6 pixels.
    assert.ok(jump < 5, `${trip} ms: a jump of ${jump} pixels`);
  }
});

test('movement is smooth again right after the server has paused', () => {
  const buffer = new StateBuffer({ width: 3200, height: 1800, tickRate: 60 });
  const state = (tick: number) => ({ tick, bases: [], ships: [{ id: 1, health: 100, side: 0, x: tick, y: 0, angle: 0 }], shots: [], beams: [], pickups: [], monsters: [], rocks: [] }) as unknown as State;
  for (let i = 0; i < 20; i++) buffer.add(state(60 + i * 3), 1000 + i * 50);
  // The server stood still for two seconds.
  for (let i = 20; i < 24; i++) buffer.add(state(60 + i * 3), 3000 + i * 50);
  close(buffer.at(4160).ships[0]!.x - buffer.at(4150).ships[0]!.x, 0.6);
});

test('the gun of a base is drawn as late as its shots, and turns the short way', () => {
  const buffer = new StateBuffer({ width: 3200, height: 1800, tickRate: 60 });
  const state = (tick: number, angle: number) => ({ tick, bases: [{ gun: { angle }, drones: NO_DRONES }], ships: [], shots: [], beams: [], pickups: [], monsters: [], rocks: [] }) as unknown as State;
  buffer.add(state(60, 3.1), 1000);
  buffer.add(state(63, -3.1), 1050);
  close(delta(buffer.at(1100).guns[0]!, Math.PI, 2 * Math.PI), 0);
  close(buffer.at(1200).guns[0]!, -3.1);
});

test('our shots leave the ship that is drawn ahead, and are soon where they really are', () => {
  const buffer = new StateBuffer({ width: 3200, height: 1800, tickRate: 60 });
  const shot = { kind: 0, color: 2, y: 900, vx: 1000, vy: 0 };
  const state = (tick: number, shots: object[]) => ({ tick, bases: [], ships: [], shots, beams: [], pickups: [], monsters: [], rocks: [] }) as unknown as State;
  buffer.add(state(60, []), 1000);
  // Fired at 1040 ms on the server from x = 100.
  buffer.add(state(63, [{ ...shot, x: 110, age: 0.01 }]), 1050);
  assert.equal(buffer.at(1060).shots.length, 0);
  assert.equal(buffer.shotsAt(1010, 2, 100).length, 0);
  const [first] = buffer.shotsAt(1016, 2, 100);
  assert.ok(first!.x >= 100 && first!.x < 102);
  assert.equal(buffer.shotsAt(1016, 3, 100).length, 0);
  // 600 ms later it is not ahead any more.
  buffer.add(state(100, [{ ...shot, x: 726.667, age: 0.626667 }]), 1666.667);
  close(buffer.shotsAt(1740, 2, 100)[0]!.x, buffer.at(1740).shots[0]!.x);
});

test('a ship crossing an edge moves the short way between two states', () => {
  const buffer = new StateBuffer({ width: 3200, height: 1800, tickRate: 60 });
  const ship = { id: 1, name: '', color: 0, level: 0, maxHealth: 100, y: 900, angle: 0, thrust: false, brake: false, health: 100, shield: 0, respawnIn: 0, protectedFor: 0, score: 0, coins: 0, weapon: 0, ammunition: [0, 0, 0, 0, 0], side: 0, inBase: false, canShop: false, upgradePrice: 150, upgrading: 0, shieldComing: 0, computer: false };
  buffer.add({ type: 'state', bases: [], room: { startsIn: null, host: 1, teamSize: 4, level: 1, computers: false }, tick: 60, ships: [{ ...ship, x: 3190 }], shots: [], beams: [], pickups: [], crashes: [], holes: [], monsters: [], rocks: [], wave: 0 }, 1000);
  buffer.add({ type: 'state', bases: [], room: { startsIn: null, host: 1, teamSize: 4, level: 1, computers: false }, tick: 63, ships: [{ ...ship, x: 20 }], shots: [], beams: [], pickups: [], crashes: [], holes: [], monsters: [], rocks: [], wave: 0 }, 1050);
  // Drawn 75 ms late: at 1100 ms we are halfway between the two.
  close(buffer.at(1100).ships[0]!.x, 5);
});

test('a shot is drawn along its path, and not before it was fired', () => {
  const buffer = new StateBuffer({ width: 3200, height: 1800, tickRate: 60 });
  const shot = { kind: 0, color: 0, y: 900, vx: 1000, vy: 0 };
  buffer.add({ type: 'state', bases: [], room: { startsIn: null, host: 1, teamSize: 4, level: 1, computers: false }, tick: 60, ships: [], shots: [], beams: [], pickups: [], crashes: [], holes: [], monsters: [], rocks: [], wave: 0 }, 1000);
  buffer.add({ type: 'state', bases: [], room: { startsIn: null, host: 1, teamSize: 4, level: 1, computers: false }, tick: 63, ships: [], shots: [{ ...shot, x: 10, age: 0.04 }, { ...shot, x: 500, age: 0.01 }], beams: [], pickups: [], crashes: [], holes: [], monsters: [], rocks: [], wave: 0 }, 1050);
  // Halfway between the states is 25 ms before the second one. Only the first shot existed then.
  const { shots } = buffer.at(1100);
  assert.equal(shots.length, 1);
  close(shots[0]!.x, 3185);
});

test('collecting something is announced, but losing it is not', () => {
  const ship = { id: 1, name: '', color: 0, level: 0, x: 0, y: 0, maxHealth: 100, angle: 0, thrust: false, brake: false, health: 100, shield: 0, respawnIn: 0, protectedFor: 0, score: 0, coins: 3, weapon: 0, ammunition: [0, 0, 0, 0, 0], savedHealth: [], savedShield: [], side: 0, inBase: false, canShop: false, upgradePrice: 150, upgrading: 0, shieldComing: 0, computer: false };
  assert.equal(news(ship, ship), null);
  assert.equal(news(ship, { ...ship, coins: 28 }), '+25 coins');
  assert.equal(news(ship, { ...ship, coins: 4 }), '+1 coin');
  assert.equal(news(ship, { ...ship, ammunition: [0, 0, 10, 0, 0] }), 'Laser. Press 3 to use it');
  assert.equal(news({ ...ship, shield: 50, ammunition: [0, 9, 0, 0, 0] }, { ...ship, coins: 1 }), null);
  assert.equal(news({ ...ship, health: 0 }, ship), null);
  assert.equal(news({ ...ship, repairing: 0, health: 50 }, { ...ship, repairing: 0, health: 50.1 }), null); // Slow healing from help.
  assert.equal(news({ ...ship, repairing: 0, health: 50 }, { ...ship, repairing: 0, health: 75.1 }), '+25 health');
  assert.equal(workNotice(ship), null);
  assert.equal(workNotice({ upgrading: 1, shieldComing: 41 }), 'Upgrading ship… 1\nLoading shield… 5');
  assert.equal(news({ ...ship, shieldComing: 30 }, { ...ship, shield: 1, shieldComing: 29 }), null);
  assert.equal(news({ ...ship, shieldComing: 1, shield: 49, inBase: true }, { ...ship, shield: 50, inBase: true }), 'Your shield is loaded');
  assert.equal(news({ ...ship, shieldComing: 25 }, { ...ship, coins: 23 }), 'Left before the shield was loaded. 20 coins back');
  assert.equal(workNotice({ upgrading: 3.2, shieldComing: 0 }), 'Upgrading ship… 4');
  assert.equal(news({ ...ship, upgrading: 0.1 }, { ...ship, level: 1 }), 'Your ship is now a Fighter');
  assert.equal(news({ ...ship, upgrading: 2 }, { ...ship, coins: 153 }), 'Left before the upgrade was done. 150 coins back');
});

test('the shop says why something cannot be bought', () => {
  const ship = { id: 1, name: '', color: 0, level: 0, x: 0, y: 0, maxHealth: 100, angle: 0, thrust: false, brake: false, health: 100, shield: 0, respawnIn: 0, protectedFor: 0, score: 0, coins: 60, weapon: 0, ammunition: [0, 0, 0, 0, 0], side: 0, inBase: true, canShop: true, upgradePrice: 150, upgrading: 0, shieldComing: 0, computer: false };
  assert.equal(refusal(0, ship, 30), null);
  assert.equal(refusal(0, ship, 61), 'Too few coins');
  assert.equal(refusal(4, ship, 25), 'Not damaged');
  assert.equal(refusal(4, { ...ship, health: 40 }, 25), null);
  assert.equal(refusal(5, { ...ship, shield: 100 }, 40), 'Full');
  assert.equal(refusal(5, { ...ship, shield: 60, shieldComing: 40 }, 40), 'Ready in 4 s');
  assert.equal(refusal(5, { ...ship, shield: 10, shieldComing: 40 }, 40), null);
  const prices = [30, 100, 40, 80, 1, 40, 150];
  assert.equal(priceOf(4, { ...ship, health: 10, maxHealth: 100, coins: 60 }, prices), 23);
  assert.equal(priceOf(4, { ...ship, health: 10, maxHealth: 100, coins: 10 }, prices), 10);
  assert.equal(priceOf(5, ship, prices), 40);
  // Homing missiles: at most 10, and you pay for those that fit.
  const missiles = (count: number) => ({ ...ship, ammunition: [0, 0, 0, count, 0] });
  assert.deepEqual([0, 5, 8].map((count) => priceOf(2, missiles(count), prices)), [40, 40, 16]);
  assert.equal(refusal(2, missiles(10), 40), 'Full');
  assert.equal(priceOf(6, { ...ship, level: 1, upgradePrice: 250 }, prices), 250);
  assert.equal(refusal(6, ship, 150), 'Too few coins');
  assert.equal(refusal(6, { ...ship, coins: 150 }, 150), null);
  assert.equal(refusal(6, { ...ship, coins: 500, upgrading: 3.2 }, 150), 'Ready in 4 s');
  assert.equal(refusal(6, { ...ship, coins: 500, level: 2, upgradePrice: null }, 150), 'Best ship');
});

test('the shop has the same order as the server, with repairs before shields', () => {
  const order = readFileSync(new URL('../../server/Game/Shop.cs', import.meta.url), 'utf8').match(/enum ShopItem \{ (.+) \}/)![1]!.split(', ');
  assert.equal(order.length, ITEMS.length);
  const at = (item: string) => ITEMS[order.indexOf(item)]!;
  assert.deepEqual(['Repair', 'Shield', 'ShipUpgrade', 'BaseHealing', 'BaseShield', 'BaseGun'].map((item) => at(item).name), ['Repair', 'Shield', 'Upgrade ship', 'Repair base', 'Base shield', 'Better gun']);
  assert.deepEqual(['BaseHealing', 'BaseShield', 'BaseGun'].map((item) => at(item).key), ['Q', 'W', 'E']);
  assert.ok(order.indexOf('Repair') < order.indexOf('Shield'));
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

test('missing drones cost less than the system, and as many are bought as the coins are enough for', () => {
  const own = { coins: 200 } as unknown as Parameters<typeof refusal>[1];
  const home = (drones: object) => ({ drones: { ...NO_DRONES, ...drones } }) as unknown as NonNullable<Parameters<typeof refusal>[3]>;
  const item = ITEMS.findIndex((i) => i.name === 'Drone defense');
  const prices = ITEMS.map(() => 150);
  const flying = (count: number) => Array.from({ length: count }, (_, id) => ({ id, x: 0, y: 0, angle: 0, health: 30, maxHealth: 30 }));
  assert.equal(priceOf(item, own, prices, home({})), 150);
  assert.equal(refusal(item, own, 150, null), 'Too late');
  const lost = home({ installed: true, flying: flying(2) });
  assert.equal(priceOf(item, own, prices, lost), 45);
  assert.equal(priceOf(item, { ...own, coins: 35 }, prices, lost), 30);
  assert.equal(priceOf(item, { ...own, coins: 5 }, prices, lost), 15);
  assert.equal(refusal(item, { ...own, coins: 5 }, 15, lost), 'Too few coins');
  assert.equal(refusal(item, own, 15, home({ installed: true, waiting: 2, nextIn: 6.3, flying: flying(3) })), 'Next in 7 s');
  assert.equal(refusal(item, own, 15, home({ installed: true, flying: flying(5) })), 'All flying');
});

test('drones are told about when they are bought and when all are lost', () => {
  const state = (own: object, other: object = {}) => ({ match: { number: 1, phase: 1, baseSales: true }, bases: [{ drones: { ...NO_DRONES, ...own } }, { drones: { ...NO_DRONES, ...other } }] }) as unknown as State;
  assert.match(droneNews(state({}), state({ installed: true, waiting: 5 }), 0)!, /^Your base has drone defense/);
  assert.match(droneNews(state({}), state({ installed: true, waiting: 5 }), 1)!, /^The Comets have drones/);
  const one = { installed: true, flying: [{ id: 1 }] };
  assert.match(droneNews(state(one), state({ installed: true }), 0)!, /lost/);
  assert.equal(droneNews(state(one), state(one), 0), null);
  assert.deepEqual(dronesOf(state(one, one).bases).map((d) => [d.id, d.side]), [[2, 0], [3, 1]]);
});

test('sounds follow from what changed between two states', () => {
  const world = { width: 3200, height: 1800, tickRate: 60 };
  const own = { id: 1, color: 0, level: 0, x: 100, y: 0, maxHealth: 100, angle: 0, thrust: false, brake: false, health: 100, shield: 0, respawnIn: 0, protectedFor: 0, score: 0, coins: 60, weapon: 0, ammunition: [0, 0, 0, 0, 0], side: 0, inBase: false, canShop: false, upgradePrice: 150, upgrading: 0, shieldComing: 0, computer: false, damage: 0, kills: 0, deaths: 0, canBuyStarters: false, ready: false, savedHealth: [], savedShield: [], hero: 0, skillReadyIn: 0, dashing: false, experience: 0, heroLevel: 1, bigReadyIn: 0, ghost: false, umbrella: false, repairing: 0, canPickHero: false };
  const base = { health: 3000, maxHealth: 3000, shield: 1000, maxShield: 1000, healing: 0, shieldComing: 0, underAttack: false, gun: { level: 1, angle: 0, range: 600, nextPrice: 100 }, drones: NO_DRONES };
  const match = { number: 1, phase: 1, left: 100, baseSafeFor: 0, baseSales: true, winner: null, onlySide: null };
  const state = { type: 'state' as const, tick: 60, wave: 1, nextWaveIn: 60, match, bases: [base, base], room: { startsIn: null, host: 1, teamSize: 4, level: 1, computers: false }, ships: [own], shots: [], beams: [], rocks: [], pickups: [], crashes: [], holes: [], monsters: [] };
  const names = (before: object, now: object) => listen({ ...state, ...before }, { ...state, tick: 63, ...now }, 1, world).map((h) => h.name).join();
  const shot = { kind: 0, color: 0, x: 3100, y: 0, vx: 0, vy: 0, age: 0 };
  const rock = { id: 7, size: 3, x: 0, y: 0, vx: 0, vy: 0, age: 0, health: 1 };

  assert.equal(names({}, {}), '');
  assert.equal(names({}, { shots: [shot, { ...shot, age: 0.05 }] }), 'shoot');
  assert.equal(names({}, { shots: Array(12).fill({ ...shot, kind: 3 }) }), 'clusterBomb');
  assert.equal(names({ rocks: [rock] }, {}), 'rockBreak');
  assert.equal(names({}, { ships: [{ ...own, coins: 65 }] }), 'coin');
  assert.equal(names({}, { ships: [{ ...own, coins: 30, ammunition: [0, 40, 0, 0, 0] }] }), 'buy');
  assert.equal(names({}, { ships: [{ ...own, ammunition: [0, 40, 0, 0, 0] }] }), 'powerUp');
  assert.equal(names({ ships: [{ ...own, shield: 10 }] }, { ships: [{ ...own, health: 90 }] }), 'shieldDown,hit');
  assert.equal(names({}, { ships: [{ ...own, health: 0 }] }), 'shipExplode');
  assert.equal(names({ ships: [{ ...own, shieldComing: 30 }] }, { ships: [{ ...own, shield: 1, shieldComing: 29 }] }), '');
  assert.equal(names({ ships: [{ ...own, shield: 49, shieldComing: 1 }] }, { ships: [{ ...own, shield: 50 }] }), 'shieldUp');
  assert.equal(names({ ships: [{ ...own, health: 0 }] }, { ships: [{ ...own, inBase: true }] }), '');
  assert.equal(names({}, { ships: [{ ...own, savedHealth: [50] }] }), 'powerUp');
  const hurt = { ...own, repairing: 0, health: 50 };
  assert.equal(names({ ships: [hurt] }, { ships: [{ ...hurt, health: 50.1 }] }), ''); // Slow healing from help.
  assert.equal(names({ ships: [hurt] }, { ships: [{ ...hurt, health: 75 }] }), 'powerUp');
  // A warning when health gets low, but not again for each hit after that.
  const of = (health: number) => ({ ships: [{ ...hurt, maxHealth: 100, health }] });
  assert.equal(names(of(50), of(26)), 'hit');
  assert.equal(names(of(50), of(25)), 'hit,lowHealth');
  assert.equal(names(of(25), of(10)), 'hit');
  assert.equal(names(of(10), of(0)), 'shipExplode');
  assert.equal(names({}, { ships: [{ ...own, heroLevel: 2 }] }), 'levelUp');
  assert.equal(names({ ships: [{ ...own, upgrading: 0.1 }] }, { ships: [{ ...own, level: 1, health: 150, maxHealth: 150 }] }), 'powerUp');
  assert.equal(names({}, { bases: [{ ...base, shield: 990, underAttack: true }, base] }), 'baseHit');
  assert.equal(names({}, { bases: [{ ...base, shield: 990 }, base] }), ''); // Only a rock, and that is a crash.
  const crash = { id: 4, x: 100, y: 0, strength: 0.5, ships: [1] };
  assert.equal(names({}, { crashes: [crash] }), 'crash');
  assert.equal(names({ crashes: [crash] }, { crashes: [crash] }), '');
  assert.equal(names({}, { crashes: [crash], ships: [{ ...own, health: 60 }] }), 'crash');
  assert.equal(names({}, { bases: [base, { ...base, shield: 990 }] }), '');
  assert.equal(names({}, { bases: [base, { ...base, health: 0 }], match: { ...match, phase: 2, winner: 0 } }), 'baseExplode,matchWon');
  assert.equal(names({ rocks: [rock], wave: 3 }, { match: { ...match, number: 2, phase: 0 } }), '');
  assert.equal(names({ match: { ...match, phase: 0, left: 2.02 } }, { match: { ...match, phase: 0, left: 1.97 } }), 'countdown');
  // Heard from the short way around, across the edge of the world.
  close(listen(state, { ...state, tick: 63, shots: [shot] }, 1, world)[0]!.dx!, -200);
});

test('a match is described from the side of the player', () => {
  const match = { number: 1, phase: 2, left: 9, baseSafeFor: 0, baseSales: false, winner: 1, onlySide: null };
  assert.equal(outcome(match, 1, 3).title, 'The Meteors win!');
  assert.match(outcome(match, 0, 3).text, /lost/);
  assert.equal(outcome({ ...match, winner: null }, 0, 3).title, 'A draw');
  assert.equal(outcome({ ...match, onlySide: 0 }, 0, 6).title, 'Your base is destroyed');
  assert.equal(clock(64.2), '1:05');
  assert.match(noteFor({ ...match, phase: 1, baseSafeFor: 90 }, 0), /1:30/);
  assert.match(noteFor({ ...match, phase: 1, onlySide: 0 }, 1), /nobody/);
  assert.equal(noteFor({ ...match, phase: 1 }, 1), '');
});

test('things for the base are refused when they are no use or not for sale', () => {
  const own = { upgradePrice: 150, upgrading: 0, shieldComing: 0, level: 0, coins: 100, shield: 0, health: 100, maxHealth: 100, canBuyStarters: false } as unknown as Parameters<typeof refusal>[1];
  const home = { health: 2000, maxHealth: 3000, shield: 1000, maxShield: 1000, healing: 0, shieldComing: 0, underAttack: false, gun: { level: 1, angle: 0, range: 600, nextPrice: 100 }, drones: NO_DRONES };
  assert.equal(refusal(8, own, 60, home), 'Full');
  assert.equal(refusal(8, own, 60, { ...home, shield: 400, shieldComing: 500 }), null);
  assert.equal(refusal(8, own, 60, { ...home, shield: 500, shieldComing: 500 }), 'Full');
  assert.equal(refusal(7, own, 75, home), null);
  assert.equal(refusal(7, own, 75, { ...home, healing: 200 }), 'Repairing');
  assert.equal(refusal(7, own, 75, null), 'Too late');
  assert.equal(refusal(9, own, 10, home), 'Too late');
  assert.equal(priceOf(12, own, [], { ...home, gun: { ...home.gun, level: 2, nextPrice: 200 } }), 200);
  assert.equal(refusal(12, own, 100, { ...home, gun: { ...home.gun, level: 4, nextPrice: null } }), 'Best gun');
  assert.equal(refusal(9, { ...own, canBuyStarters: true }, 10, home), null);
});

test('saved pickups say what to press, and why they cannot be used', () => {
  const own = { health: 100, maxHealth: 100, shield: 0, coins: 0, ammunition: [0, 0, 0, 0, 0], savedHealth: [25], savedShield: [] } as unknown as Parameters<typeof whyNot>[1];
  assert.equal(news(own, { ...own, savedHealth: [25, 50] }), 'Saved 50 health. Press Q to use it');
  assert.equal(news(own, { ...own, savedShield: [100] }), 'Saved 100 shield. Press E to use it');
  assert.equal(whyNot('health', own), 'Your health is already full');
  assert.equal(whyNot('health', { ...own, health: 90 }), null);
  assert.equal(whyNot('shield', own), 'You have no shield saved');
});

test('every other ship is marked as a teammate or an opponent, whichever team we are on', () => {
  assert.equal(relationTo(0, 0), 'teammate');
  assert.equal(relationTo(1, 0), 'opponent');
  assert.equal(relationTo(1, 1), 'teammate');
  assert.equal(relationTo(0, 1), 'opponent');
});

test('the last choices for a new game come back, but never nonsense', () => {
  const usual = { size: 0, teamSize: 2, level: 1, computers: 1, listed: 0 };
  assert.deepEqual(readChoice(null), usual);
  assert.deepEqual(readChoice('oops'), usual);
  assert.deepEqual(readChoice('{"size":2,"teamSize":0,"level":4,"computers":0,"listed":1}'), { size: 2, teamSize: 2, level: 4, computers: 0, listed: 1 });
  assert.deepEqual(readChoice('{"level":6,"computers":3}'), usual);
  // From when computers was none, easy, moderate or hard.
  assert.deepEqual([0, 1, 2, 3].map((computers) => readChoice(JSON.stringify({ computers }))).map((c) => [c.computers, c.level]), [[0, 1], [1, 1], [1, 3], [1, 5]]);
  assert.deepEqual(readChoice('{"size":1,"difficulty":2,"opponents":5}'), { ...usual, size: 1 }); // From an older version.
});

test('a game in the list says who started it and what it is like', () => {
  const game = { code: 'BCDF', host: 'Ann', size: 1, level: 4, computers: true, players: 1, maxPlayers: 4, startsIn: 23 };
  assert.deepEqual(describeGame(game), { title: "Ann's game", details: 'Medium world · 2 against 2 · level 4 · computer ships · 1 of 4 players', action: 'Join, starts in 23' });
  assert.deepEqual(describeGame({ ...game, host: '', computers: false, startsIn: null }), { title: 'Game BCDF', details: 'Medium world · 2 against 2 · level 4 · no computer ships · 1 of 4 players', action: 'Join, already started' });
  assert.equal(describeGame({ ...game, players: 4 }).action, 'Full');
});

test('the waiting room shows players first, then computer ships and free places', () => {
  const ships = [{ id: 1, side: 0, computer: true }, { id: 2, side: 1, computer: false }, { id: 3, side: 0, computer: false }] as ShipState[];
  assert.deepEqual(placesOf(0, ships, 3).map((s) => s?.id ?? null), [3, 1, null]);
  assert.deepEqual(placesOf(1, ships, 1).map((s) => s?.id ?? null), [2]);
});

test('players are called by their nickname, or else by their color', () => {
  const ship = { id: 1, name: '', color: 0, computer: false };
  assert.equal(nameOf(ship, 1), 'Blue (you)');
  assert.equal(nameOf({ ...ship, name: 'Ann' }, 2), 'Ann');
  assert.equal(nameOf({ ...ship, computer: true }, 2), 'Blue (computer)');
});

test('the run that just ended finds its place among the high scores', () => {
  const score = { name: '', color: 0, score: 9, kills: 0, size: 0, difficulty: 0, when: '2026-12-29T00:00:00Z', game: 'BCDF', match: 1, ship: 3 };
  const scores = [{ ...score, match: 2 }, { ...score, ship: 1 }, score];
  assert.equal(placeOf({ game: 'BCDF', match: 1, ship: 3 }, scores), 3);
  assert.equal(placeOf({ game: 'BCDF', match: 3, ship: 3 }, scores), null);
});

test('each level has its own scores, and old ones keep their difficulty', () => {
  const scores = [[0, 90], [2, 80], [null, 70], [3, 60]].map(([difficulty, score]) => ({ difficulty, score })) as unknown as Parameters<typeof scoresOn>[1];
  assert.deepEqual([1, 2, 3, 4, 5].map((level) => scoresOn(level, scores).map((s) => s.score)), [[90, 70], [60], [], [], [80]]);
  assert.equal(firstLevel(5, scores), 5);
  assert.equal(firstLevel(3, scores), 1); // Empty, so one with scores.
  assert.equal(firstLevel(3, []), 3);
});

test('a skill that does nothing now says why', () => {
  const own = { id: 1, side: 0, x: 100, y: 100, angle: Math.PI, health: 100, shield: 100, inBase: false, skillReadyIn: 0, bigReadyIn: 0, heroLevel: 1, hero: 0 } as unknown as ShipState;
  const state = { match: { phase: 1 }, ships: [own], pickups: [], crashes: [], rocks: [], monsters: [] } as unknown as Parameters<typeof whyNoSkill>[1];
  const world = { width: 3200, height: 1800 };
  const why = (change: object, more: object = {}) => whyNoSkill({ ...own, ...change }, { ...state, ...more }, world);
  assert.equal(why({}), null);
  assert.equal(why({ skillReadyIn: 2.2 }), 'Dash is ready in 3');
  assert.match(why({ inBase: true })!, /outside your base/);
  assert.match(why({ hero: 1 })!, /full shield/);
  assert.match(why({ hero: 2 })!, /nothing to collect/);
  assert.match(why({ hero: 3 })!, /no rock/);
  assert.match(why({ hero: 4 })!, /near enough to hear/);
  assert.equal(why({ hero: 4 }, { monsters: [{ side: null, wakesIn: 0, body: [900, 100, 3000, 100] }] }), null); // Any part of a worm.
  assert.match(why({ hero: 4 }, { monsters: [{ side: 0, wakesIn: 0, body: [200, 100] }] })!, /near enough to hear/); // Already a friend.
  // Across the edge of the world is near too.
  assert.equal(why({ hero: 2 }, { pickups: [{ x: 3100, y: 100, age: 1 }] }), null);
  assert.match(why({ hero: 2 }, { pickups: [{ x: 300, y: 100, age: 1 }] })!, /in front of you/); // Behind the ship.
  assert.equal(why({ hero: 3 }, { rocks: [{ x: 3100, y: 100, size: 0, thrown: false }] }), null);
});

test('the big skill comes at level 3, and news tells what a level brings', () => {
  const own = { id: 1, side: 0, x: 100, y: 100, health: 100, shield: 0, inBase: false, skillReadyIn: 5, bigReadyIn: 0, heroLevel: 2, hero: 1 } as unknown as ShipState;
  const state = { match: { phase: 1 }, ships: [own], pickups: [], rocks: [], monsters: [] } as unknown as Parameters<typeof whyNoSkill>[1];
  const why = (change: Partial<ShipState>) => whyNoSkill({ ...own, ...change }, state, { width: 3200, height: 1800 }, true);
  assert.equal(why({}), 'Umbrella comes at level 3');
  assert.equal(why({ heroLevel: 3 }), null);
  assert.equal(why({ heroLevel: 3, bigReadyIn: 41.5 }), 'Umbrella is ready in 42');
  assert.equal(why({ heroLevel: 3, inBase: true }), 'Skills only work outside your base');
  assert.equal(levelGain({ heroLevel: 3, hero: 2 }), 'Press F for Black hole');
  assert.equal(levelGain({ heroLevel: 4, hero: 2 }), 'More health and damage');
});

test('ships show bars when they are damaged or have a shield, as shares of their own maximum', () => {
  assert.equal(barsFor({ health: 200, maxHealth: 200, shield: 0 }), null);
  assert.deepEqual(barsFor({ health: 100, maxHealth: 200, shield: 0 }), { shield: 0, health: 0.5 });
  assert.deepEqual(barsFor({ health: 100, maxHealth: 100, shield: 25 }), { shield: 0.25, health: 1 });
});

test('a ship smokes when it is damaged and burns when little health is left', () => {
  assert.deepEqual([200, 150, 149, 99, 60, 59, 1].map((health) => wearOf({ health, maxHealth: 200 })), [0, 0, 1, 2, 2, 3, 3]);
});

test('Q, W and E buy for the base', () => {
  assert.deepEqual(['Q', 'W', 'E'].map((key) => ITEMS.find((item) => item.key === key)?.name), ['Repair base', 'Base shield', 'Better gun']);
});

test('every part of a worm crosses an edge the short way, and new parts just appear', () => {
  const buffer = new StateBuffer({ width: 3200, height: 1800, tickRate: 60 });
  const worm = { id: 1, kind: 0, y: 10, angle: 0, health: 300, maxHealth: 300, age: 5, wakesIn: 0, trail: [], strikes: [] };
  const rest = { type: 'state' as const, room: { startsIn: null, host: 1, teamSize: 4, level: 1, computers: false }, ships: [], shots: [], beams: [], pickups: [], crashes: [], holes: [], rocks: [], wave: 0 } as unknown as State;
  buffer.add({ ...rest, tick: 60, bases: [], monsters: [{ ...worm, x: 3190, body: [3190, 1790] }] }, 1000);
  buffer.add({ ...rest, tick: 63, bases: [], monsters: [{ ...worm, x: 20, body: [20, 10, 5, 6] }] }, 1050);
  const [moved] = buffer.at(1100).monsters;
  close(moved!.x, 5);
  assert.deepEqual(moved!.body.map(Math.round), [5, 0, 5, 6]);
});

test('the kraken is announced, and both teams hear who beat it', () => {
  const kraken = (wakesIn: number) => ({ kind: 3, wakesIn });
  const state = (monsters: object[], weakFor = [0, 0]) => ({ monsters, bases: weakFor.map((w) => ({ weakFor: w })) }) as unknown as State;
  assert.match(krakenNews(state([]), state([kraken(30)]), 0)!, /wakes in 30/);
  assert.match(krakenNews(state([kraken(0.05)]), state([kraken(0)]), 0)!, /awake/);
  assert.equal(krakenNews(state([kraken(0)]), state([kraken(0)]), 0), null);
  assert.match(krakenNews(state([kraken(0)]), state([], [0, 90]), 0)!, /^Your team/);
  assert.match(krakenNews(state([kraken(0)]), state([], [0, 90]), 1)!, /^The other team/);
});

test('the gulper is announced, and its end only when it was beaten in the match', () => {
  const state = (monsters: object[], phase = 1) => ({ monsters, match: { phase } }) as unknown as State;
  const gulper = (wakesIn: number) => ({ kind: 4, wakesIn });
  assert.match(gulperNews(state([]), state([gulper(30)]))!, /wakes in 30/);
  assert.match(gulperNews(state([gulper(0.05)]), state([gulper(0)]))!, /awake/);
  assert.match(gulperNews(state([gulper(0)]), state([]))!, /beaten/);
  assert.equal(gulperNews(state([gulper(0)]), state([], 2)), null);
});

test('a ship is warned inside the pull, also across the edge of the world, but not in its base', () => {
  const world = { width: 3200, height: 1800 };
  const gulper = { kind: 4, x: 0, y: 0, wakesIn: 0, reach: 480, frozen: false } as MonsterState;
  const ship = { x: 3000, y: 1700, health: 100, inBase: false, ghost: false, protectedFor: 0 };
  assert.equal(isPulled(ship, [gulper], world), true);
  assert.equal(isPulled({ ...ship, x: 2700 }, [gulper], world), false);
  assert.equal(isPulled({ ...ship, inBase: true }, [gulper], world), false);
  assert.equal(isPulled(ship, [{ ...gulper, wakesIn: 3 }], world), false);
});

test('a base burns more below 75, 50 and 25 percent, and not when it has healed', () => {
  const fires = (health: number) => damageOf({ health, maxHealth: 3000 }).fires;
  assert.deepEqual([3000, 2250, 2249, 1500, 1499, 750, 749, 1].map(fires), [0, 0, 1, 1, 3, 3, 6, 6]);
});

test('the station is announced, and its end only when it was destroyed in the match', () => {
  const state = (station: object | null, phase = 1) => ({ station, match: { phase } }) as unknown as State;
  assert.match(stationNews(state(null), state({ arrivesIn: 30, shield: 900 }))!, /arrives in 30/);
  assert.match(stationNews(state({ arrivesIn: 0.05, shield: 900 }), state({ arrivesIn: 0, shield: 900 }))!, /is here/);
  assert.match(stationNews(state({ arrivesIn: 0, shield: 5 }), state({ arrivesIn: 0, shield: 0 }))!, /shield .* is down/);
  assert.equal(stationNews(state({ arrivesIn: 0, shield: 0 }), state({ arrivesIn: 0, shield: 60 })), null);
  assert.match(stationNews(state({ arrivesIn: 0, shield: 0 }), state(null))!, /destroyed/);
  assert.equal(stationNews(state({ arrivesIn: 0, shield: 0 }), state(null, 0)), null);
});

test('Stingers glide between two states, also across the edge of the world', () => {
  const buffer = new StateBuffer({ width: 3200, height: 1800, tickRate: 60 });
  const state = (tick: number, x: number) => ({ tick, bases: [], ships: [], shots: [], beams: [], rocks: [], pickups: [], monsters: [], station: { x: 1600, y: 0, guns: [0], stingers: [{ id: 1, x, y: 1790, angle: 0 }] } }) as unknown as State;
  buffer.add(state(60, 3190), 1000);
  buffer.add(state(63, 10), 1050);
  const drawn = buffer.at(1100).station!.stingers[0]!;
  close(drawn.x, 0);
});

test('only the address with ?owner shows the buttons that delete scores', () => {
  assert.equal(isOwnerPage('?owner'), true);
  assert.equal(isOwnerPage(''), false);
  assert.equal(isOwnerPage('?game=BCDF'), false);
});

test('a wrong password is only called wrong when one was typed', () => {
  assert.equal(problemFor(401, false), 'Type the owner password.');
  assert.equal(problemFor(401, true), 'That password is wrong.');
});

test('a joystick turns the ship, and pushing it further makes the ship faster', () => {
  assert.deepEqual(stickAt(3, -4), { thrust: false });
  assert.deepEqual(stickAt(12, 0), { thrust: false, aim: 0 });
  const slow = stickAt(0, 25);
  const quick = stickAt(0, 40);
  close(quick.aim!, 1.58);
  assert.ok(slow.thrust && slow.push! >= 0.25 && slow.push! < quick.push! && quick.push! < 1);
  // Further out than the ring is as fast as it gets.
  assert.deepEqual(stickAt(-300, 0), { thrust: true, aim: 3.14, push: 1 });
  assert.deepEqual(stickAt(0, -49), { thrust: true, aim: -1.58, push: 1 });
});

test('the page is as large as what the browser shows, but a keyboard only covers it', () => {
  const sideways = { wide: 844, high: 290 };
  assert.deepEqual(sizeFor(sideways, { wide: 390, high: 700 }, false), sideways);
  assert.deepEqual(sizeFor({ wide: 844, high: 120 }, sideways, true), sideways);
  assert.deepEqual(sizeFor({ wide: 844, high: 340 }, sideways, true), { wide: 844, high: 340 });
  assert.deepEqual(sizeFor({ wide: 390, high: 400 }, sideways, true), { wide: 390, high: 400 });
});

test('an iPhone is told about the home screen, and others about another browser', () => {
  assert.match(adviceFor('Mozilla/5.0 (iPhone; CPU iPhone OS 18_7 like Mac OS X)').steps.join(' '), /Add to Home Screen/);
  assert.match(adviceFor('Mozilla/5.0 (Linux; Android 16)').steps.join(' '), /usual browser/);
});

function store(saved: Record<string, string> = {}) {
  const items = new Map(Object.entries(saved));
  return { getItem: (key: string) => items.get(key) ?? null, setItem: (key: string, value: string) => void items.set(key, value), removeItem: (key: string) => void items.delete(key) };
}

test('an account gets what the browser remembers, and keeps what it already has', () => {
  const local = store({ 'asteroids.name': 'Ann', 'asteroids.settings': '{"color":5}', 'asteroids.sound': '{"music":0.2,"effects":1,"track":1,"muted":true}', 'asteroids.newGame': 'nonsense' });
  const browser = readBrowser(local, store({ 'asteroids.name': 'Bo', 'asteroids.hero': '0', 'asteroids.settings': '{"color":3,"help":2}' }));
  assert.deepEqual(browser, { name: 'Bo', hero: 0, color: 3, help: 2, newGame: {}, sound: { music: 0.2, effects: 1, track: 1 } });
  assert.deepEqual(missingFrom({ name: 'Cia', color: 0, hero: null, newGame: null, sound: null }, { name: 'Bo', color: 3, hero: 0 }), { hero: 0 });
  assert.deepEqual(readBrowser(store(), store()), {});
});

test('the settings of an account replace those in the browser, but not whether the sound is off', () => {
  const local = store({ 'asteroids.name': 'Ann', 'asteroids.sound': '{"music":0.2,"muted":true}' });
  const tab = store({ 'asteroids.name': 'Bo', 'asteroids.hero': '1', 'asteroids.settings': '{"color":6,"help":1}' });
  const account = { name: 'Cia', color: 0, hero: 4, newGame: null, sound: { music: 1, effects: 0.5, track: 0 } };
  writeBrowser(account, local, tab, false);
  assert.equal(readBrowser(local, tab).name, 'Bo'); // Another window keeps its own.
  writeBrowser(account, local, tab, true);
  assert.deepEqual(readBrowser(local, tab), { name: 'Cia', hero: 4, color: 0, help: 1, sound: { music: 1, effects: 0.5, track: 0 } });
  assert.equal(JSON.parse(local.getItem('asteroids.sound')!).muted, true);
  assert.equal(local.getItem('asteroids.newGame'), null);
});

test('statistics leave out what never happened, and matches left early do not count against you', () => {
  const played = { matches: 5, won: 3, lost: 1, drawn: 0, score: 900, kills: 7, deaths: 4, damage: 650, seconds: 12000, best: [400, 0], heroes: [1, 4], byHero: null, recent: null };
  const shown = new Map(describeStatistics(played));
  assert.equal(shown.get('Won'), '3 (75%)');
  assert.equal(shown.get('Left early'), '1');
  assert.equal(shown.has('Draws'), false);
  assert.deepEqual([1, 2, 3, 4, 5].map((level) => shown.get(`Best on level ${level}`)), ['400', '–', '–', '–', '–']);
  assert.equal(new Map(describeStatistics({ ...played, matches: 1, won: 0, lost: 0 })).get('Won'), '0');
  assert.deepEqual([playedFor(89), playedFor(3599), playedFor(12000)], ['1 min', '1 h 0 min', '3 h 20 min']);
  assert.deepEqual([favorite(played.heroes), favorite([0]), favorite(null)], [1, null, null]);
});

test('heroes are compared by averages over all difficulties, the best first', () => {
  const none = { computer: false, drawn: 0, best: 0, kills: 0, deaths: 0, damage: 0, baseDamage: 0, rocks: 0, monsters: 0, coins: 0, seconds: 0 };
  const rows = compare([
    { ...none, hero: 1, difficulty: 0, matches: 1, won: 1, lost: 0, score: 100, best: 100 },
    { ...none, hero: 2, difficulty: 0, matches: 2, won: 0, lost: 0, score: 900, best: 700 },
    { ...none, hero: 1, difficulty: 2, matches: 3, won: 0, lost: 3, score: 500, best: 300, kills: 6 },
  ]);
  assert.deepEqual(rows.map((r) => [r.hero, r.matches, r.score, r.best, r.won]), [[2, 2, 450, 700, null], [1, 4, 150, 300, 0.25]]);
  assert.equal(rows[1]!.kills, 1.5);
});

test('the address after logging in keeps only the game', () => {
  assert.deepEqual(readReturn('?login=done&game=BCDFGHJ'), { result: 'done', search: '?game=BCDFGHJ' });
  assert.deepEqual(readReturn('?login=failed'), { result: 'failed', search: '' });
  assert.deepEqual(readReturn('?owner'), { result: null, search: '?owner=' });
});

test('a team can be joined while it has a free place or a computer ship', () => {
  const ship = { name: '', color: 0, hero: 0 };
  const about = { code: 'BCDF', host: 'Ann', size: 0, level: 1, computers: true, players: 2, maxPlayers: 4, startsIn: null };
  const ships = [{ ...ship, id: 1, side: 0, computer: false }, { ...ship, id: 2, side: 0, computer: false }, { ...ship, id: 3, side: 1, computer: true }];
  assert.equal(placeIn(0, { about, ships }), null);
  assert.equal(placeIn(1, { about, ships }), 'free');
  assert.equal(placeIn(1, { about, ships: [...ships, { ...ship, id: 4, side: 1, computer: true }] }), 'computer');
});

test('a new game allows any help on level 1 and 2, some on 3 and 4 and none on 5', () => {
  assert.deepEqual([1, 2, 3, 4, 5].map(mostHelpFor), [2, 2, 1, 1, 0]);
});

test('each choice of help has its own explanation, which says when the difficulty allows no more', () => {
  assert.equal(new Set([0, 1, 2].map((help) => helpNote(help, 2))).size, 3);
  assert.equal(helpNote(2, 1), `${helpNote(1, 2)} Levels 3 and 4 allow only some help.`);
  assert.equal(helpNote(2, 0), `${helpNote(0, 2)} Level 5 is the same for everyone, without help.`);
});

test('the shop opens by itself once for each visit to the base, when the ship has slowed down', () => {
  const arrivals = new Arrivals();
  const [away, fast, slow] = [[false, false], [true, false], [true, true]].map(([inBase, canShop]) => ({ inBase: inBase!, canShop: canShop! }));
  assert.deepEqual([away!, fast!, slow!, slow!, fast!, slow!, away!, fast!, away!, slow!].map((own) => arrivals.notice(own)),
    [false, false, true, false, false, false, false, false, false, true]);
});

test('the tutorial points at what a new player needs next', async () => {
  const { advise } = await import('../src/tutorial.ts');
  const outside = { health: 100, inBase: false, canShop: false, weapon: 0, ammunition: [0, 0, 0, 5, 0], repairing: 0, skillReadyIn: 0 };
  const home = { ...outside, inBase: true, canShop: true };
  assert.deepEqual(advise(0, home, false, false), { say: 'gold', point: '#stick' });
  assert.equal(advise(3, outside, false, false).say, 'goHome');
  assert.deepEqual(advise(3, home, false, false), { say: 'openShop', point: '#touch-fire' });
  assert.equal(advise(3, home, true, false).say, 'buy');
  assert.equal(advise(4, home, false, false).say, 'goOut');
  assert.equal(advise(4, outside, false, false).point, '#touch-weapon');
  assert.equal(advise(4, outside, false, true).point, '#touch-weapons button:nth-child(4)');
  assert.deepEqual(advise(4, { ...outside, weapon: 3 }, false, false), { say: 'missiles', point: '#touch-fire' });
  assert.equal(advise(7, outside, false, false).say, 'damaged');
  assert.equal(advise(7, home, true, false).say, 'repair');
  assert.equal(advise(9, outside, false, false, false).say, 'closer');
  assert.equal(advise(9, outside, false, false, true).point, '#touch-skill');
  assert.equal(advise(9, outside, false, false, true, true).say, 'skillUsed');
  assert.equal(advise(10, outside, false, false).say, 'base');
});

test('the heroes in the tutorial are chosen with the arrows, space and the numbers', async () => {
  const { heroKey } = await import('../src/tutorial.ts');
  assert.deepEqual(heroKey('ArrowRight', 4), { hero: 0, pick: false });
  assert.deepEqual(heroKey('ArrowLeft', 0), { hero: 4, pick: false });
  assert.deepEqual(heroKey('Space', 2), { hero: 2, pick: true });
  assert.deepEqual(heroKey('Digit5', 0), { hero: 4, pick: true });
  assert.equal(heroKey('Digit6', 0), null);
  assert.equal(heroKey('KeyH', 0), 'close');
  assert.equal(heroKey('KeyR', 0), null);
});
