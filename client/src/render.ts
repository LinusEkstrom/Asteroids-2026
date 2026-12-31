import { drawBase, drawGunRange, drawHomePointer, drawShipWorkers } from './base.ts';
import { drawDrone } from './drones.ts';
import { drawBeam, drawHole, drawShot, drawUmbrella, Explosions } from './effects.ts';
import type { Scene } from './interpolation.ts';
import { barsFor, drawBars, drawCharmed, drawDizzy, drawMark, drawMonsterLevel, drawOwnBars, drawTooStrong, relationTo } from './marks.ts';
import { drawPickup } from './pickups.ts';
import type { BaseState, MatchState, ShipState, State, MonsterState } from './protocol.ts';
import { drawEmber, drawGulper, drawKraken, drawMoth, drawPull, drawRay, drawWorm, GULPER, KRAKEN, MOTH, RAY, REACH, WORM } from './monsters.ts';
import { drawRock, drawThrown, ROCK_RADIUS } from './rocks.ts';
import { COLORS, drawShip, drawShipFires, wearOf } from './ships.ts';
import { Space } from './space.ts';
import { drawStation, drawStationPointer, drawStinger } from './station.ts';
import type { StationState } from './protocol.ts';
import { TEAMS } from './teams.ts';
import { ENEMY_BASE } from './tutorial.ts';
import { viewFor } from './view.ts';
import { delta } from './wrap.ts';

/** What to know before attacking a base. */
export function noteFor(match: MatchState, side: number): string {
  if (match.phase === 2) return '';
  if (match.onlySide !== null && match.onlySide !== side) return 'Safe, because nobody is on this team';
  if (match.baseSafeFor <= 0) return '';
  return `Can't be damaged for ${clock(match.baseSafeFor)}`;
}

/** Seconds as 1:05. */
export function clock(seconds: number): string {
  const whole = Math.ceil(seconds);
  return `${Math.floor(whole / 60)}:${String(whole % 60).padStart(2, '0')}`;
}

/** With this few rocks left, arrows show where they are. */
const LAST_ROCKS = 5;

/** How far from the middle of a ship its mark is, for each level. Outside the shield. */
const WILMA = 4;
const MARK_REACH = [38, 46, 56];

/** In pixels on the screen. */
const SMALLEST_NAME = 8.5;

export class Renderer {
  private readonly canvas: HTMLCanvasElement;
  private readonly world: { width: number; height: number; bases: BaseState[] };
  private readonly ctx: CanvasRenderingContext2D;
  private readonly space: Space;
  /** The size of what we see, in world units. */
  private view = viewFor(16, 9);
  /** Where our base, or the house that points to it, was last drawn. */
  private home: { x: number; y: number; radius: number } | null = null;
  private readonly explosions = new Explosions();
  /** When each ship and rock last lost health or shield, and what it had left. */
  private readonly hits = new Map<string, { left: number; at: number }>();

  /** When each base last lost shield or health, what it had left, and whether it is gone. */
  private readonly baseHits = TEAMS.map(() => ({ left: 0, at: -Infinity, gone: true }));

  /** The newest crash before this picture, and in it. */
  private lastCrash = -1;
  private newestCrash = -1;

  constructor(canvas: HTMLCanvasElement, world: { width: number; height: number; bases: BaseState[] }) {
    this.canvas = canvas;
    this.world = world;
    this.ctx = canvas.getContext('2d')!;
    this.space = new Space(world);
  }

  draw({ ships, shots, beams, rocks, pickups, monsters, guns, station, drones }: Scene, ownId: number, now: number, { match, bases, crashes, holes, tutorial }: Pick<State, 'match' | 'bases' | 'crashes' | 'holes'> & Partial<Pick<State, 'tutorial'>>): void {
    const own = ships.find((s) => s.id === ownId);
    if (!own) return;
    const { ctx, canvas, world } = this;

    const width = Math.round(canvas.clientWidth * devicePixelRatio);
    const height = Math.round(canvas.clientHeight * devicePixelRatio);
    if (canvas.width !== width || canvas.height !== height) {
      canvas.width = width;
      canvas.height = height;
    }
    ctx.save();
    ctx.fillStyle = '#000';
    ctx.fillRect(0, 0, width, height);

    // From here on, (0, 0) is the middle of the screen and one unit is one world unit.
    const view = this.view = viewFor(width, height);
    const scale = width / view.width;
    // On a phone everything is small, but names still have to be readable.
    const textSize = Math.max(1, SMALLEST_NAME / (11 * (canvas.clientWidth / view.width)));
    this.lastCrash = this.newestCrash;
    this.newestCrash = Math.max(this.newestCrash, ...crashes.map((c) => c.id));
    this.explosions.watchCrashes(crashes, ownId, now);
    const [shakeX, shakeY] = this.explosions.shake(now);
    ctx.setTransform(scale, 0, 0, scale, width / 2 + shakeX * scale, height / 2 + shakeY * scale);
    this.space.draw(ctx, own, view, now);

    // Everything is placed by its shortest distance from our own ship. That is the whole wrapping trick.
    const place = (x: number, y: number): [number, number] => [delta(own.x, x, world.width), delta(own.y, y, world.height)];

    for (const base of world.bases) {
      if (tutorial && tutorial.step < ENEMY_BASE && base.side !== own.side) continue; // It isn't there yet.
      const [x, y] = place(base.x, base.y);
      const condition = bases[base.side]!;
      const memory = this.baseHits[base.side]!;
      const left = condition.health + condition.shield;
      // Rocks that have just hit it. The crash and the damage arrive together.
      const hits = crashes.filter((c) => c.id > this.lastCrash && c.ships.length === 0).map((c) => [delta(base.x, c.x, world.width), delta(base.y, c.y, world.height)] as const)
        .filter(([dx, dy]) => Math.hypot(dx, dy) < base.radius + 70);
      const share = 100 / (condition.shield > 0 ? condition.maxShield : condition.maxHealth);
      const safe = match.baseSafeFor > 0 || noteFor(match, base.side) !== '';
      if (match.phase === 1) for (const [dx, dy] of hits) this.explosions.watchBaseHit(base, safe ? null : ((memory.left - left) * share) / hits.length, dx, dy, now);
      if (left < memory.left) memory.at = now;
      memory.left = left;
      if (condition.health <= 0 && !memory.gone) this.explosions.destroyBase(base.x, base.y, now, TEAMS[base.side]!.color);
      memory.gone = condition.health <= 0;
      const fires = base.side !== own.side && condition.health > 0 && match.phase === 1 && (match.onlySide === null || match.onlySide === base.side);
      if (fires) {
        ctx.save();
        ctx.translate(x, y);
        drawGunRange(ctx, base.side, condition.gun.range, Math.hypot(x, y));
        ctx.restore();
      }
      if (Math.abs(x) > view.width / 2 + base.radius || Math.abs(y) > view.height / 2 + base.radius + 50) continue;
      ctx.save();
      ctx.translate(x, y);
      drawBase(ctx, base, { own: base.side === own.side, condition: { ...condition, gun: { ...condition.gun, angle: guns[base.side] ?? condition.gun.angle } }, hit: now - memory.at < 120, note: noteFor(match, base.side) }, now);
      ctx.restore();
    }
    this.explosions.watchStation(match.phase === 1 ? station : null, now);
    if (station) this.drawStation(station, place, now);
    for (const hole of holes) {
      ctx.save();
      ctx.translate(...place(hole.x, hole.y));
      drawHole(ctx, hole.age, now);
      ctx.restore();
    }
    for (const monster of monsters) if (monster.reach > 0 && monster.wakesIn <= 0 && !monster.frozen) {
      const [x, y] = place(monster.x, monster.y);
      if (Math.abs(x) > view.width / 2 + monster.reach || Math.abs(y) > view.height / 2 + monster.reach) continue;
      ctx.save();
      ctx.translate(x, y);
      drawPull(ctx, monster, now);
      ctx.restore();
    }
    this.explosions.watchRocks(rocks, now);
    for (const rock of rocks) {
      const [x, y] = place(rock.x, rock.y);
      const hit = this.wasJustHit(`rock ${rock.id}`, rock.health, now);
      const reach = ROCK_RADIUS[rock.size]! * 1.3;
      if (Math.abs(x) > view.width / 2 + reach || Math.abs(y) > view.height / 2 + reach) {
        if (rocks.length <= LAST_ROCKS && match.phase === 1) this.drawRockPointer(x, y);
        continue;
      }
      ctx.save();
      ctx.translate(x, y);
      if (rock.thrown) drawThrown(ctx, rock);
      drawRock(ctx, rock, now, hit);
      ctx.restore();
    }
    for (const pickup of pickups) {
      ctx.save();
      ctx.translate(...place(pickup.x, pickup.y));
      drawPickup(ctx, pickup, now);
      ctx.restore();
    }
    this.explosions.watchMonsters(match.phase === 1 ? monsters : [], now);
    for (const { trail, side } of monsters) for (let i = 0; i < trail.length; i += 3) {
      ctx.save();
      if (side === own.side) ctx.globalAlpha = 0.35; // It can't burn us.
      ctx.translate(...place(trail[i]!, trail[i + 1]!));
      drawEmber(ctx, trail[i + 2]!, now, trail[i]!);
      ctx.restore();
    }
    // A swarm shows the seconds that it stays charmed at one of its moths.
    const counting = new Set([0, 1].map((side) => monsters.find((m) => m.kind === MOTH && m.side === side)?.id));
    for (const monster of monsters) this.drawMonster(monster, ...place(monster.x, monster.y), now, own, monster.kind !== MOTH || counting.has(monster.id));
    for (const stinger of station?.stingers ?? []) {
      ctx.save();
      ctx.translate(...place(stinger.x, stinger.y));
      drawStinger(ctx, stinger, station!.angry, this.wasJustHit(`stinger ${stinger.id}`, stinger.health, now), now);
      if (stinger.health < stinger.maxHealth) drawBars(ctx, { shield: 0, health: stinger.health / stinger.maxHealth }, 8, 30);
      ctx.restore();
    }
    this.explosions.watchDrones(drones, now);
    for (const drone of drones) {
      ctx.save();
      ctx.translate(...place(drone.x, drone.y));
      drawDrone(ctx, drone, this.wasJustHit(`drone ${drone.id}`, drone.health, now), now);
      if (drone.health < drone.maxHealth) drawBars(ctx, { shield: 0, health: drone.health / drone.maxHealth }, 8, 30);
      ctx.restore();
    }
    for (const beam of beams) {
      ctx.save();
      ctx.translate(...place(beam.x, beam.y));
      drawBeam(ctx, beam);
      ctx.restore();
    }
    for (const shot of shots) {
      ctx.save();
      ctx.translate(...place(shot.x, shot.y));
      drawShot(ctx, shot);
      ctx.restore();
    }
    for (const ship of ships) this.explosions.watchWear(ship, now);
    this.explosions.drawSmoke(ctx, now, place);
    for (const ship of ships) {
      this.explosions.watch(ship, now);
      this.explosions.watchSkill(ship, now);
      this.explosions.watchLevel(ship, ship.id === ownId, now);
      if (ship.hero === 0 || ship.hero >= 3) this.explosions.watchBigSkill(ship, now);
      if (ship.health <= 0) continue;
      const [x, y] = place(ship.x, ship.y);
      if (ship.umbrella) {
        ctx.save();
        ctx.translate(x, y);
        drawUmbrella(ctx, now);
        ctx.restore();
      }
      if (Math.abs(x) > view.width / 2 || Math.abs(y) > view.height / 2) {
        this.drawPointer(x, y, ship, own.side);
        continue;
      }
      ctx.save();
      ctx.translate(x, y);
      ctx.rotate(ship.angle);
      // Compare shares of full health, because changing to another kind of ship changes the number too.
      const hit = this.wasJustHit(`ship ${ship.id}`, ship.health / ship.maxHealth, now);
      const shieldHit = this.wasJustHit(`shield ${ship.id}`, ship.shield, now);
      const shieldUp = this.wasJustHit(`shield up ${ship.id}`, -ship.shield, now);
      drawShip(ctx, { ...ship, hit, shieldHit, shieldUp }, now);
      ctx.restore();
      if (ship.slow) {
        ctx.save();
        ctx.translate(x, y);
        drawDizzy(ctx, 40, now);
        ctx.restore();
      }
      if (wearOf(ship) === 3 && !ship.ghost) {
        ctx.save();
        ctx.translate(x, y);
        drawShipFires(ctx, ship.level, ship.angle, now);
        ctx.restore();
      }
      if (ship.repairing > 0 || ship.upgrading > 0) {
        ctx.save();
        ctx.translate(x, y);
        drawShipWorkers(ctx, (MARK_REACH[ship.level] ?? MARK_REACH[0]!) - 12, now);
        ctx.restore();
      }
      ctx.save();
      ctx.translate(x, y);
      if (ship.id === ownId) {
        drawOwnBars(ctx, ship, MARK_REACH[ship.level] ?? MARK_REACH[0]!, now);
        ctx.restore();
        continue;
      }
      drawMark(ctx, relationTo(ship.side, own.side), ship.side, MARK_REACH[ship.level] ?? MARK_REACH[0]!, ship.name, ship.heroLevel, textSize);
      const bars = barsFor(ship);
      if (bars) drawBars(ctx, bars, (MARK_REACH[ship.level] ?? MARK_REACH[0]!) + 10 * (textSize - 1));
      ctx.restore();
    }
    this.explosions.draw(ctx, now, place);
    this.explosions.drawNews(ctx, now);
    const home = world.bases.find((b) => b.side === own.side);
    if (home) {
      const [x, y] = place(home.x, home.y);
      const fit = Math.min((view.width / 2 - 34) / Math.abs(x), (view.height / 2 - 34) / Math.abs(y));
      this.home = fit < 1 ? { x: x * fit, y: y * fit, radius: 26 } : { x, y, radius: home.radius };
      if (fit < 1) {
        ctx.save();
        ctx.translate(x * fit, y * fit);
        drawHomePointer(ctx, Math.atan2(y, x), own.side, now - this.baseHits[own.side]!.at < 1500, now);
        ctx.restore();
      }
    }
    ctx.restore();
  }

  /** For the tutorial: an arrow beside our ship towards something, and one that bounces above it. */
  drawGuide(own: { x: number; y: number }, target: { x: number; y: number }, big: boolean, now: number): void {
    const { view, world } = this;
    const [x, y] = [delta(own.x, target.x, world.width), delta(own.y, target.y, world.height)];
    const away = Math.hypot(x, y);
    const size = big ? 1.9 : 1.25;
    if (away > 190) this.drawArrow((x / away) * 105, (y / away) * 105, Math.atan2(y, x), size, now);
    if (Math.abs(x) < view.width / 2 && Math.abs(y) < view.height / 2) this.drawArrow(x, y - 78 - 10 * Math.abs(Math.sin(now / 260)), Math.PI / 2, size, now);
  }

  /** A big arrow beside our ship in this direction, of length 1. */
  drawWay({ x, y }: { x: number; y: number }, now: number): void {
    this.drawArrow(x * 125, y * 125, Math.atan2(y, x), 2.4, now);
  }

  /** x and y are from the middle of the screen. */
  private drawArrow(x: number, y: number, angle: number, size: number, now: number): void {
    const { ctx, canvas, view } = this;
    const scale = canvas.width / view.width;
    ctx.save();
    ctx.setTransform(scale, 0, 0, scale, canvas.width / 2, canvas.height / 2);
    ctx.translate(x, y);
    ctx.rotate(angle);
    ctx.scale(size * (1 + 0.08 * Math.sin(now / 160)), size * (1 + 0.08 * Math.sin(now / 160)));
    ctx.fillStyle = '#ffe14d';
    ctx.strokeStyle = '#3a2a00';
    ctx.lineWidth = 3;
    ctx.lineJoin = 'round';
    ctx.beginPath();
    ctx.moveTo(24, 0);
    for (const [px, py] of [[2, -20], [2, -8], [-22, -8], [-22, 8], [2, 8], [2, 20]] as const) ctx.lineTo(px, py);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
    ctx.restore();
  }

  private drawStation(station: StationState, place: (x: number, y: number) => [number, number], now: number): void {
    const { ctx, view } = this;
    const [x, y] = place(station.x, station.y);
    const hit = this.wasJustHit('station', station.health + station.shield, now);
    const fit = Math.min((view.width / 2 - 26) / Math.abs(x), (view.height / 2 - 26) / Math.abs(y));
    ctx.save();
    ctx.translate(x, y);
    if (Math.abs(x) < view.width / 2 + 180 && Math.abs(y) < view.height / 2 + 180) drawStation(ctx, station, hit, now);
    ctx.restore();
    if (fit >= 1) return;
    ctx.save();
    ctx.translate(x * fit, y * fit);
    drawStationPointer(ctx, station, now);
    ctx.restore();
  }

  private drawMonster(monster: MonsterState, x: number, y: number, now: number, own: ShipState, counts: boolean): void {
    const { ctx, view, world } = this;
    const boss = monster.kind === KRAKEN || monster.kind === GULPER;
    const below = monster.kind === GULPER ? (REACH[GULPER]! * monster.size) / 52 : REACH[monster.kind]!;
    const reach = monster.kind === KRAKEN ? 700 : monster.kind === GULPER ? 150 : 40 * (monster.body.length / 2);
    if (Math.abs(x) > view.width / 2 + reach || Math.abs(y) > view.height / 2 + reach) {
      if (boss) this.drawBossPointer(monster.kind, x, y, now);
      return;
    }
    const hit = this.wasJustHit(`monster ${monster.id}`, monster.health, now);
    ctx.save();
    ctx.translate(x, y);
    if (monster.kind === WORM) {
      const body: [number, number][] = [];
      for (let i = 0; i < monster.body.length; i += 2) body.push([delta(monster.x, monster.body[i]!, world.width), delta(monster.y, monster.body[i + 1]!, world.height)]);
      drawWorm(ctx, { ...monster, body, hit }, now);
    } else if (monster.kind === MOTH) drawMoth(ctx, { ...monster, hit }, monster.id, now);
    else if (monster.kind === RAY) drawRay(ctx, { ...monster, hit }, now);
    else if (monster.kind === GULPER) drawGulper(ctx, { ...monster, hit }, now);
    else drawKraken(ctx, { ...monster, hit }, now);
    if (monster.side !== null) drawCharmed(ctx, relationTo(monster.side, own.side), monster.side, monster.charmedFor, REACH[monster.kind]! + (monster.kind === RAY ? 14 : 0), monster.kind === MOTH, now, counts);
    if (monster.frozen) drawDizzy(ctx, below + 6, now);
    if (monster.resisted) drawTooStrong(ctx, below);
    // Wilma wants to know it before she tries, and others when they fight it.
    if (monster.wakesIn <= 0 && (own.hero === WILMA || monster.health < monster.maxHealth)) drawMonsterLevel(ctx, monster.level, below);
    if (monster.health < monster.maxHealth) drawBars(ctx, { shield: 0, health: monster.health / monster.maxHealth }, below, boss ? 130 : 46);
    ctx.restore();
    if (boss && (Math.abs(x) > view.width / 2 || Math.abs(y) > view.height / 2)) this.drawBossPointer(monster.kind, x, y, now);
  }

  /** At the edge of the view, a purple star in the direction of the Star Kraken, or a red mouth in that of the Gravity Gulper. */
  private drawBossPointer(kind: number, x: number, y: number, now: number): void {
    const { ctx, view } = this;
    const fit = Math.min((view.width / 2 - 26) / Math.abs(x), (view.height / 2 - 26) / Math.abs(y));
    ctx.save();
    ctx.translate(x * fit, y * fit);
    if (kind === GULPER) {
      ctx.fillStyle = '#d8496a';
      ctx.strokeStyle = '#2b0614';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.arc(0, 0, 15 + Math.sin(now / 200), 0, 2 * Math.PI);
      ctx.fill();
      ctx.stroke();
      ctx.fillStyle = '#1a0310';
      ctx.beginPath();
      ctx.arc(0, 0, 11, 0, 2 * Math.PI);
      ctx.fill();
      ctx.fillStyle = '#fbf1d6';
      for (let i = 0; i < 7; i++) {
        const turn = (i / 7) * 2 * Math.PI + now / 1800;
        ctx.beginPath();
        ctx.moveTo(Math.cos(turn - 0.32) * 11.5, Math.sin(turn - 0.32) * 11.5);
        ctx.lineTo(Math.cos(turn) * 4.5, Math.sin(turn) * 4.5);
        ctx.lineTo(Math.cos(turn + 0.32) * 11.5, Math.sin(turn + 0.32) * 11.5);
        ctx.fill();
      }
      ctx.restore();
      return;
    }
    ctx.fillStyle = '#c79bff';
    ctx.strokeStyle = '#28104f';
    ctx.lineWidth = 2;
    ctx.beginPath();
    for (let i = 0; i < 10; i++) {
      const turn = (i / 10) * 2 * Math.PI - Math.PI / 2;
      const out = i % 2 === 0 ? 15 + 2 * Math.sin(now / 200) : 6.5;
      ctx.lineTo(Math.cos(turn) * out, Math.sin(turn) * out);
    }
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
    ctx.restore();
  }

  /** Whether a point in the window is on our own base, or on the house that points to it. */
  isHome(clientX: number, clientY: number): boolean {
    if (!this.home) return false;
    const scale = this.canvas.clientWidth / this.view.width;
    const x = (clientX - this.canvas.clientWidth / 2) / scale;
    const y = (clientY - this.canvas.clientHeight / 2) / scale;
    return Math.hypot(x - this.home.x, y - this.home.y) < this.home.radius;
  }

  private wasJustHit(key: string, left: number, now: number): boolean {
    const before = this.hits.get(key);
    const hit = before !== undefined && left < before.left - 0.005;
    const at = hit ? now : (before?.at ?? -Infinity);
    this.hits.set(key, { left, at });
    return now - at < 180;
  }

  /** A small rock-colored arrow at the edge of the view. */
  private drawRockPointer(x: number, y: number): void {
    const { ctx } = this;
    const fit = Math.min((this.view.width / 2 - 22) / Math.abs(x), (this.view.height / 2 - 22) / Math.abs(y));
    ctx.save();
    ctx.translate(x * fit, y * fit);
    ctx.rotate(Math.atan2(y, x));
    ctx.strokeStyle = '#d8cbb8';
    ctx.lineWidth = 3;
    ctx.lineCap = 'round';
    ctx.beginPath();
    ctx.moveTo(-5, -8);
    ctx.lineTo(4, 0);
    ctx.lineTo(-5, 8);
    ctx.stroke();
    ctx.restore();
  }

  /** An arrow at the edge of the view, pointing at a ship too far away to see. Solid for opponents and hollow for teammates. */
  private drawPointer(x: number, y: number, ship: ShipState, ownSide: number): void {
    const { ctx } = this;
    const fit = Math.min((this.view.width / 2 - 30) / Math.abs(x), (this.view.height / 2 - 30) / Math.abs(y));
    ctx.save();
    ctx.translate(x * fit, y * fit);
    ctx.rotate(Math.atan2(y, x));
    ctx.fillStyle = ctx.strokeStyle = TEAMS[ship.side]!.color;
    ctx.lineWidth = 2.5;
    ctx.lineJoin = 'round';
    ctx.beginPath();
    ctx.moveTo(16, 0);
    ctx.lineTo(-10, 12);
    ctx.lineTo(-10, -12);
    ctx.closePath();
    if (relationTo(ship.side, ownSide) === 'opponent') ctx.fill();
    ctx.stroke();
    ctx.fillStyle = COLORS[ship.color % COLORS.length]!.value;
    ctx.beginPath();
    ctx.arc(-2, 0, 4, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  }
}
