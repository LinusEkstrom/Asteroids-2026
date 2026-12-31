import { KEYS, remember, soundOf } from './account.ts';
import { dronesOf } from './drones.ts';
import type { MonsterState, ShipState, State, StationState } from './protocol.ts';
import { delta } from './wrap.ts';

/** One file for each thing that is heard, with a gain that evens out how loud they are. CREDITS.md says where they come from. */
const FILES = {
  shoot: ['laserRetro_000', 0.35], strongShot: ['laser4', 0.6], laser: ['laserLarge_000', 0.55], clusterBomb: ['explosionCrunch_004', 0.9], boom: ['lowFrequency_explosion_000', 0.9],
  hit: ['impactMetal_003', 0.8], crash: ['impactMetal_000', 1], shieldHit: ['forceField_000', 0.7], shieldDown: ['phaserDown1', 0.8], shieldUp: ['phaserUp3', 0.7],
  rockBreak: ['explosionCrunch_000', 0.6], shipExplode: ['explosionCrunch_003', 1], coin: ['handleCoins2', 0.9], chime: ['coin', 0.4], powerUp: ['powerUp3', 0.6], levelUp: ['levelUp', 0.7], lowHealth: ['lowHealth', 0.6],
  buy: ['handleCoins', 1], refused: ['error_006', 0.6], enterBase: ['doorOpen_000', 1], click: ['click_001', 0.5],
  wave: ['jingles_NES12', 0.6], baseHit: ['zapThreeToneDown', 0.6], baseExplode: ['explosionCrunch_004', 1],
  matchWon: ['jingles_NES03', 0.8], matchLost: ['jingles_NES11', 0.8], countdown: ['confirmation_001', 0.6], matchStart: ['confirmation_002', 0.8], computerJoins: ['zapTwoTone', 0.35], engine: ['spaceEngineSmall_000', 0.3],
} as const;
export type SoundName = keyof typeof FILES;

export const TRACKS = [{ name: 'Synthwave', file: 'synthwave' }, { name: 'Arcade', file: 'arcade' }];
/** The music files are much louder than the effects, so this brings them down to the background. */
const MUSIC_GAIN = 0.45;
/** Seconds between two copies of the same sound, so that many at once don't become noise. */
const APART = 0.045;
/** Longer for warnings. They would otherwise sound without a pause during an attack, or when health goes up and down around the limit. */
const WARNINGS_APART: Partial<Record<SoundName, number>> = { baseHit: 3, lowHealth: 10 };
/** The share of full health at which a ship's own player is warned, once. */
const LOW_HEALTH = 0.25;
/** World units until something can't be heard. */
const HEARING = 1500;

/** One for each hero. */
const SKILL_SOUNDS: { name: SoundName; rate: number }[] = [{ name: 'laser', rate: 0.55 }, { name: 'shieldUp', rate: 0.75 }, { name: 'shieldDown', rate: 1.5 }, { name: 'strongShot', rate: 0.5 }, { name: 'powerUp', rate: 1.9 }];

const BIG_SKILL_SOUNDS: { name: SoundName; rate: number }[] = [{ name: 'shieldDown', rate: 0.6 }, { name: 'shieldUp', rate: 0.5 }, { name: 'boom', rate: 0.5 }, { name: 'strongShot', rate: 0.38 }, { name: 'powerUp', rate: 0.6 }];

/** Something to play. Things that happen to other ships and rocks have a distance, from your own ship. */
export interface Heard { name: SoundName; rate?: number; /** From 0 to 1. */ volume?: number; dx?: number; dy?: number }

/** Works out what there is to hear by comparing two states that follow each other. */
export function listen(before: State, now: State, ownId: number, world: { width: number; height: number; tickRate: number }): Heard[] {
  const heard: Heard[] = [];
  const own = now.ships.find((s) => s.id === ownId);
  const ownBefore = before.ships.find((s) => s.id === ownId);
  if (!own) return heard;
  heard.push(...listenToMatch(before, now, own.side));
  // Everything is new in a new match, and that makes no sound of its own.
  if (now.match.number !== before.match.number) return heard;
  const at = (thing: { x: number; y: number }) => ({ dx: delta(own.x, thing.x, world.width), dy: delta(own.y, thing.y, world.height) });

  // Shots and beams have no id, but their age tells which ones are new.
  const since = (now.tick - before.tick - 0.5) / world.tickRate;
  let burst = false;
  for (const shot of now.shots) {
    if (shot.age > since) continue;
    if (shot.kind === 0) heard.push({ name: 'shoot', ...at(shot) });
    else if (shot.kind === 1) heard.push({ name: 'strongShot', ...at(shot) });
    else if (shot.kind === 2) heard.push({ name: 'strongShot', rate: 0.6, ...at(shot) });
    else if (shot.kind === 5) heard.push({ name: 'boom', rate: 1.8, volume: 0.5, ...at(shot) });
    else if (!burst) {
      burst = true;
      heard.push({ name: 'clusterBomb', rate: shot.kind === 4 ? 1.35 : 1, ...at(shot) });
    }
  }
  for (const beam of now.beams) if (beam.age <= since) heard.push({ name: 'laser', rate: 0.9, ...at(beam) });

  const rocks = new Set(now.rocks.map((r) => r.id));
  for (const rock of before.rocks) if (!rocks.has(rock.id)) heard.push({ name: 'rockBreak', rate: [0.65, 0.85, 1.15, 1.45][rock.size]!, ...at(rock) });
  for (const monster of now.monsters) if (!before.monsters.some((m) => m.id === monster.id)) heard.push(monster.kind === 1 ? { name: 'computerJoins', rate: 1.8, ...at(monster) } : monster.kind === 2 ? { name: 'chime', rate: 0.5, ...at(monster) } : { name: 'boom', rate: 0.6, ...at(monster) });
  for (const monster of before.monsters) {
    const left = now.monsters.find((m) => m.id === monster.id);
    if (!left) heard.push({ name: monster.kind >= 3 ? 'baseExplode' : 'shipExplode', rate: monster.kind === 1 ? 1.8 : 0.75, volume: monster.kind === 1 ? 0.5 : 1, ...at(monster) });
    else if (left.health < monster.health) heard.push({ name: 'hit', rate: 0.7, ...at(left) });
    // The Gravity Gulper swallows something.
    if (left && left.kind === 4 && left.size > monster.size) heard.push({ name: 'shieldDown', rate: 0.45, ...at(left) });
    // An arm of the Star Kraken that strikes.
    const down = (m: MonsterState) => m.strikes.filter((s) => s.age >= 0.9).length;
    if (left && down(left) > down(monster)) heard.push({ name: 'boom', rate: 0.85, ...at(left) });
  }
  heard.push(...listenToStation(before.station, now.station).map((h) => ({ ...h, ...at(now.station ?? before.station!) })));
  const [flew, fly] = [dronesOf(before.bases), dronesOf(now.bases)];
  for (const drone of fly) if (!flew.some((d) => d.id === drone.id)) heard.push({ name: 'computerJoins', rate: 1.6, volume: 0.6, ...at(drone) });
  for (const drone of flew) if (!fly.some((d) => d.id === drone.id)) heard.push({ name: 'shipExplode', rate: 1.6, volume: 0.6, ...at(drone) });
  if (now.wave > before.wave) heard.push({ name: 'wave' });

  // The harder the crash, the louder and deeper it sounds.
  const old = before.crashes.at(-1)?.id ?? 0;
  const crashes = now.crashes.filter((c) => c.id > old);
  for (const crash of crashes) heard.push({ name: 'crash', rate: 1.15 - 0.5 * crash.strength, volume: 0.35 + 0.65 * crash.strength, ...at(crash) });
  const crashed = (ship: ShipState) => crashes.some((c) => c.ships.includes(ship.id));

  for (const ship of now.ships) {
    const last = before.ships.find((s) => s.id === ship.id);
    if (last && ship.health > 0 && ship.skillReadyIn > last.skillReadyIn + 1) heard.push({ ...SKILL_SOUNDS[ship.hero]!, ...at(ship) });
    if (last && ship.health > 0 && ship.bigReadyIn > last.bigReadyIn + 1) heard.push({ ...BIG_SKILL_SOUNDS[ship.hero]!, ...at(ship) });
    if (last && ship.heroLevel > last.heroLevel && ship === own) heard.push({ name: 'levelUp' });
    if (!last) {
      if (ship.computer) heard.push({ name: 'computerJoins' });
    } else if (last.health > 0 && ship.health <= 0) heard.push({ name: 'shipExplode', ...at(ship) });
    else if (ship !== own && last.level === ship.level && ship.health < last.health && !crashed(ship)) heard.push({ name: 'hit', rate: 1.3, ...at(ship) });
  }
  if (ownBefore) heard.push(...listenToOwn(ownBefore, own).filter((h) => h.name !== 'hit' || !crashed(own)));
  return heard;
}

function listenToStation(before: StationState | null, now: StationState | null): Heard[] {
  if (!now) return before ? [{ name: 'baseExplode' }] : [];
  if (!before) return [{ name: 'boom', rate: 0.6 }];
  const heard: Heard[] = [];
  if (before.stingers.some((a) => !now.stingers.some((b) => b.id === a.id))) heard.push({ name: 'shipExplode', rate: 1.6, volume: 0.6 });
  if (now.stingers.length > before.stingers.length) heard.push({ name: 'computerJoins', rate: 1.4 });
  if (now.shield < before.shield) heard.push(now.shield === 0 ? { name: 'shieldDown', rate: 0.6 } : { name: 'shieldHit', rate: 0.7 });
  else if (now.health < before.health) heard.push({ name: 'hit', rate: 0.6 });
  return heard;
}

function listenToMatch(before: State, now: State, side: number): Heard[] {
  const { match } = now;
  const was = before.match;
  if (match.number !== was.number) return [];
  const heard: Heard[] = [];
  const left = (state: State) => state.bases[side]!.shield + state.bases[side]!.health;
  // Rocks hit all the time and sound like any crash, so the alarm is for attacks, or for when rocks are the only danger.
  if (left(now) < left(before) && (now.bases[side]!.underAttack || match.onlySide !== null)) heard.push({ name: 'baseHit' });
  if (match.phase === 0 && match.left <= 3 && Math.ceil(match.left) < Math.ceil(was.left)) heard.push({ name: 'countdown' });
  if (match.phase === 1 && was.phase === 0) heard.push({ name: 'matchStart' });
  if (match.phase === 2 && was.phase === 1) {
    if (now.bases.some((b) => b.health <= 0)) heard.push({ name: 'baseExplode' });
    heard.push({ name: match.winner === side ? 'matchWon' : 'matchLost' });
  }
  return heard;
}

function listenToOwn(before: ShipState, own: ShipState): Heard[] {
  if (before.health <= 0 || own.health <= 0) return [];
  const heard: Heard[] = [];
  const coins = own.coins - before.coins;
  if (coins < 0) heard.push({ name: 'buy' });
  if (coins > 0) heard.push({ name: 'coin', rate: coins >= 25 ? 1.26 : coins >= 10 ? 1.12 : 1 });
  // Shield that loads is heard when it is done, and not all the time.
  if (own.shieldComing === 0 && own.shield > before.shield) heard.push({ name: 'shieldUp' });
  else if (own.shield < before.shield) heard.push({ name: own.shield === 0 ? 'shieldDown' : 'shieldHit' });
  // Changing to another ship changes the health too, and that isn't damage.
  if (own.level === before.level && own.health < before.health) heard.push({ name: 'hit' });
  const isLow = (ship: ShipState) => ship.health <= ship.maxHealth * LOW_HEALTH;
  if (isLow(own) && !isLow(before)) heard.push({ name: 'lowHealth' });
  // Less than 1 health is the slow healing from help, which is silent.
  const saved = (ship: ShipState) => ship.savedHealth.length + ship.savedShield.length;
  const found = saved(own) > saved(before) || own.ammunition.some((left, i) => left > before.ammunition[i]!) || (own.level === before.level && own.health >= before.health + 1 && before.repairing === 0 && own.repairing === 0) || (before.repairing > 0 && own.repairing === 0) || own.level > before.level;
  if (found && coins >= 0) heard.push({ name: 'powerUp' });
  if (own.inBase && !before.inBase) heard.push({ name: 'enterBase' });
  return heard;
}

export interface SoundSettings { music: number; effects: number; track: number; muted: boolean }
const SAVED = KEYS.sound;

/** Plays effects and music. Only the window in front makes sound, so that two on one computer don't play over each other. */
export class Sound {
  readonly settings: SoundSettings = { music: 0.5, effects: 0.8, track: 0, muted: false, ...load() };
  private context: AudioContext | null = null;
  private readonly buffers = new Map<string, AudioBuffer>();
  private readonly lastPlayed = new Map<SoundName, number>();
  private master!: GainNode;
  private effects!: GainNode;
  private music!: GainNode;
  private engine!: GainNode;
  private playing: { track: number; source: AudioBufferSourceNode } | null = null;
  private before: State | null = null;

  constructor() {
    // Browsers only allow sound after a key or a click.
    const wake = () => {
      if (!this.context) void this.start();
      else if (this.context.state === 'suspended') void this.context.resume();
    };
    addEventListener('keydown', wake);
    addEventListener('pointerdown', wake);
    addEventListener('focus', () => this.applyVolume());
    addEventListener('blur', () => this.applyVolume());
  }

  change(change: Partial<SoundSettings>): void {
    Object.assign(this.settings, change);
    try { localStorage.setItem(SAVED, JSON.stringify(this.settings)); } catch { /* Not remembered, then. */ }
    remember({ sound: soundOf(this.settings) });
    this.applyVolume();
    void this.playMusic();
  }

  hear(state: State, ownId: number, world: { width: number; height: number; tickRate: number }): void {
    if (this.context && this.before) {
      for (const { name, rate, dx, dy, volume } of listen(this.before, state, ownId, world)) this.play(name, rate, dx, dy, volume);
      const own = state.ships.find((s) => s.id === ownId);
      this.engine.gain.setTargetAtTime(own && own.health > 0 && own.thrust ? FILES.engine[1] : 0, this.context.currentTime, 0.06);
    }
    this.before = state;
  }

  /** Forgets the game, for when the server is gone. */
  stop(): void {
    this.before = null;
    if (this.context) this.engine.gain.setTargetAtTime(0, this.context.currentTime, 0.06);
  }

  play(name: SoundName, rate = 1, dx = 0, dy = 0, loudness = 1): void {
    const { context } = this;
    const buffer = this.buffers.get(FILES[name][0]);
    const volume = loudness * Math.max(0, 1 - Math.hypot(dx, dy) / HEARING) ** 1.5;
    if (!context || context.state !== 'running' || !buffer || volume < 0.02) return;
    if (context.currentTime - (this.lastPlayed.get(name) ?? -1) < (WARNINGS_APART[name] ?? APART)) return;
    this.lastPlayed.set(name, context.currentTime);

    const source = context.createBufferSource();
    const gain = context.createGain();
    const pan = context.createStereoPanner();
    source.buffer = buffer;
    // A little variation keeps repeated sounds from being tiring.
    source.playbackRate.value = rate * (0.97 + Math.random() * 0.06);
    gain.gain.value = FILES[name][1] * volume;
    pan.pan.value = Math.max(-0.7, Math.min(0.7, dx / 1100));
    source.connect(gain).connect(pan).connect(this.effects);
    source.start();
  }

  private async start(): Promise<void> {
    const context = this.context = new AudioContext();
    const limiter = context.createDynamicsCompressor();
    this.master = context.createGain();
    this.effects = context.createGain();
    this.music = context.createGain();
    this.engine = context.createGain();
    this.master.gain.value = this.engine.gain.value = 0;
    this.effects.connect(this.master);
    this.music.connect(this.master);
    this.engine.connect(this.effects);
    this.master.connect(limiter).connect(context.destination);
    this.applyVolume();

    await Promise.all(Object.values(FILES).map(([file]) => this.load(`${file}.mp3`, file)));
    const engine = this.buffers.get(FILES.engine[0]);
    if (engine) this.loop(engine, this.engine);
    await this.playMusic();
  }

  private async load(file: string, name: string): Promise<void> {
    try {
      const answer = await fetch(`/sounds/${file}`);
      if (answer.ok) this.buffers.set(name, await this.context!.decodeAudioData(await answer.arrayBuffer()));
    } catch { /* The game works without it. */ }
  }

  private loop(buffer: AudioBuffer, output: AudioNode): AudioBufferSourceNode {
    const source = this.context!.createBufferSource();
    source.buffer = buffer;
    source.loop = true;
    source.connect(output);
    source.start();
    return source;
  }

  private async playMusic(): Promise<void> {
    const track = TRACKS[this.settings.track] ? this.settings.track : 0;
    if (!this.context || this.playing?.track === track) return;
    const { file } = TRACKS[track]!;
    if (!this.buffers.has(file)) await this.load(`${file}.ogg`, file);
    const buffer = this.buffers.get(file);
    // The choice can have changed, or the same track can have started, while the file was loading.
    if (!buffer || this.settings.track !== track || this.playing?.track === track) return;
    this.playing?.source.stop();
    this.playing = { track, source: this.loop(buffer, this.music) };
  }

  private applyVolume(): void {
    if (!this.context) return;
    const { music, effects, muted } = this.settings;
    const now = this.context.currentTime;
    this.master.gain.setTargetAtTime(muted || !document.hasFocus() ? 0 : 1, now, 0.08);
    // Squared, because that is closer to how loud it seems.
    this.effects.gain.setTargetAtTime(effects ** 2, now, 0.03);
    this.music.gain.setTargetAtTime(MUSIC_GAIN * music ** 2, now, 0.03);
  }
}

function load(): Partial<SoundSettings> {
  try {
    return JSON.parse(localStorage.getItem(SAVED) ?? '{}') ?? {};
  } catch {
    return {};
  }
}
