import { KEYS, remember } from './account.ts';
import type { PickupState, ShipState, State } from './protocol.ts';
import { ROCK_RADIUS } from './rocks.ts';
import { usesTouch } from './touch-mode.ts';
import { delta } from './wrap.ts';

export interface SkillInfo { name: string; what: string; /** Seconds until it is ready again. */ pause: number }

export interface HeroInfo {
  name: string; about: string; line: string;
  /** What the hero does better and worse than others. */
  role: { name: string; better: string; worse: string };
  skill: SkillInfo;
  /** On F, from level 3. */
  big: SkillInfo;
  /** Colors of the engine flame, from the hot end to the tip. */
  flame: [string, string];
  face: string;
}

/** In the order of Hero in server/Game/Hero.cs, which has the rest of the numbers. */
export const HEROES: HeroInfo[] = [
  {
    name: 'Vega Vroom', about: 'A retired racer who times everything, even trips to the shop.', line: 'Eleven seconds to buy a shield. Slow!',
    role: { name: 'Dasher', better: 'Speeds up quicker and flies faster', worse: '15% less health' },
    skill: { name: 'Dash', what: 'A burst of speed the way you point.', pause: 8 },
    big: { name: 'Ghost lap', what: "Nothing can hit you for 2 seconds, but you can't fire.", pause: 45 },
    flame: ['120, 240, 255', '255, 70, 190'],
    // A racing helmet with a stripe, goggles pushed up, and a grin.
    face: `<path d="M12 62c1-10 9-14 20-14s19 4 20 14z" fill="#d8345f"/><path d="M28 44h8v9l-4 3-4-3z" fill="#8a5236"/>
<ellipse cx="32" cy="34" rx="14" ry="16" fill="#a5643f"/><path d="M14 34C12 14 22 6 32 6s20 8 18 28c-3-8-9-12-18-12s-15 4-18 12z" fill="#ff5a36"/>
<path d="M29 6h6v16h-6z" fill="#fff"/><path d="M15 21c10-7 24-7 34 0l-1 8c-10-6-22-6-32 0z" fill="#23304d"/>
<path d="M19 22c4-3 8-4 11-4l-1 6c-4 0-7 1-10 3zM45 22c-4-3-8-4-11-4l1 6c4 0 7 1 10 3z" fill="#8fe6ff"/>
<path d="M22 32q4-3 7 0M35 32q4-3 7 0" stroke="#3a1f12" stroke-width="2" fill="none" stroke-linecap="round"/>
<circle cx="26" cy="36" r="2.2" fill="#22120b"/><circle cx="38" cy="36" r="2.2" fill="#22120b"/>
<path d="M25 43q8 7 14-1-7 2-14 1z" fill="#fff" stroke="#3a1f12"/>`,
  },
  {
    name: 'Uncle Bulk', about: 'A kind cargo captain who worries that nobody has eaten.', line: 'Take a shield, dear. And a sandwich.',
    role: { name: 'Defender', better: 'Near your base, 50% more damage to rocks and 15% more to opponents', worse: 'speeds up slower' },
    skill: { name: 'Pack a shield', what: '25 shield for you and teammates nearby.', pause: 20 },
    big: { name: 'Umbrella', what: 'Stops shots and rocks around you for 4 seconds.', pause: 60 },
    flame: ['255, 230, 150', '255, 120, 30'],
    // A captain's cap, round cheeks and a big white moustache.
    face: `<path d="M4 62c2-12 13-16 28-16s26 4 28 16z" fill="#2f5d8c"/><path d="M27 48h10l-5 9z" fill="#ffd45e"/>
<circle cx="32" cy="34" r="19" fill="#f0b48c"/><circle cx="19" cy="39" r="4.5" fill="#ea8a76"/><circle cx="45" cy="39" r="4.5" fill="#ea8a76"/>
<path d="M12 23c0-12 9-17 20-17s20 5 20 17z" fill="#f4f6fb"/><path d="M11 22h42l3 6c-14-4-34-4-48 0z" fill="#22365a"/><circle cx="32" cy="15" r="4" fill="#ffd45e"/>
<circle cx="25" cy="33" r="2.2" fill="#2b1b14"/><circle cx="39" cy="33" r="2.2" fill="#2b1b14"/><path d="M21 29l7-1M43 29l-7-1" stroke="#f4f6fb" stroke-width="2.6" stroke-linecap="round"/>
<circle cx="32" cy="38" r="4.5" fill="#e59a77"/><path d="M32 41c-5-3-13 0-15 6 6 3 12 1 15-2 3 3 9 5 15 2-2-6-10-9-15-6z" fill="#fff"/>`,
  },
  {
    name: 'Magda Magnet', about: 'An inventor who collects everything and denies it.', line: 'I am not hoarding. They followed me home.',
    role: { name: 'Collector', better: 'Coins are worth 20% more', worse: '10% less damage to opponents and their base' },
    skill: { name: 'Come here', what: 'Pulls in coins and pickups in front of you.', pause: 12 },
    big: { name: 'Black hole', what: 'Drags in rocks and opponents in front of you.', pause: 50 },
    flame: ['230, 180, 255', '130, 60, 255'],
    // Wild purple hair with a magnet and a coin stuck in it, and round glasses.
    face: `<path d="M10 62c2-10 10-14 22-14s20 4 22 14z" fill="#e8edf7"/><path d="M27 48l5 8 5-8z" fill="#4fc79a"/>
<g fill="#8b45d6"><circle cx="16" cy="24" r="10"/><circle cx="48" cy="24" r="10"/><circle cx="24" cy="13" r="10"/><circle cx="40" cy="13" r="10"/><circle cx="13" cy="37" r="8"/><circle cx="51" cy="37" r="8"/></g>
<ellipse cx="32" cy="35" rx="14" ry="16" fill="#ffd9bd"/><path d="M18 30c2-10 8-13 14-13s12 3 14 13c-5-6-9-7-14-7s-9 1-14 7z" fill="#8b45d6"/>
<path d="M44 19v-6a5 5 0 0 1 10 0v6" fill="none" stroke="#ff3b46" stroke-width="4"/><path d="M42 18h4M52 18h4" stroke="#fff" stroke-width="4"/><circle cx="14" cy="17" r="4" fill="#ffd23d" stroke="#a87b00"/>
<g fill="#dff6ff" stroke="#26304a" stroke-width="2"><circle cx="25" cy="35" r="6"/><circle cx="39" cy="35" r="6"/><path d="M31 35h2"/></g>
<circle cx="26" cy="36" r="2.4" fill="#26304a"/><circle cx="38" cy="36" r="2.4" fill="#26304a"/><path d="M27 45q5 4 10-1" stroke="#a34b3f" stroke-width="2" fill="none" stroke-linecap="round"/>`,
  },
  {
    name: 'Flint Pebble', about: 'A miner who names every rock, and apologizes before throwing it.', line: 'Sorry, Barbara. Off you go!',
    role: { name: 'Miner', better: '25% more damage to rocks', worse: '15% less to opponents and their base' },
    skill: { name: 'Rock throw', what: 'Hurls the nearest rock forward. 60 damage.', pause: 10 },
    big: { name: 'Rock shower', what: 'Eight rocks in a fan, 25 damage each.', pause: 50 },
    flame: ['255, 245, 170', '90, 220, 90'],
    // A miner's helmet with a lamp, thick eyebrows and a square, dusty chin.
    face: `<path d="M6 62c2-11 11-15 26-15s24 4 26 15z" fill="#7a5a3a"/><path d="M18 48l4 14M46 48l-4 14" stroke="#e7a13a" stroke-width="4"/>
<path d="M17 24h30v18c0 7-6 11-15 11s-15-4-15-11z" fill="#d9a07a"/><path d="M17 38c4 4 8 3 15 3s11 1 15-3v5c0 6-6 10-15 10s-15-4-15-10z" fill="#8c6a55"/>
<path d="M13 26C13 12 21 6 32 6s19 6 19 20z" fill="#ffc531"/><path d="M10 24h44v5H10z" fill="#e2a312"/><circle cx="32" cy="17" r="6.5" fill="#4a5568"/><circle cx="32" cy="17" r="4.4" fill="#fffbd6"/>
<path d="M20 33l9 1M44 33l-9 1" stroke="#4b2e1c" stroke-width="3.4" stroke-linecap="round"/><circle cx="25" cy="37" r="2.1" fill="#26160d"/><circle cx="39" cy="37" r="2.1" fill="#26160d"/>
<path d="M27 47q5-3 10 0" stroke="#3b2418" stroke-width="2" fill="none" stroke-linecap="round"/>`,
  },
  {
    name: 'Wilma Whistle', about: 'A retired circus tamer who knits sweaters for rock worms.', line: "He only bites because he's shy.",
    role: { name: 'Hunter', better: '25% more damage to monsters', worse: '15% less to opponents and their base' },
    skill: { name: 'Sharp whistle', what: 'Freezes monsters and slows opponents nearby.', pause: 12 },
    big: { name: 'New best friend', what: 'A monster nearby helps you, or three moths do. Both skills last longer on weak monsters and as you level up.', pause: 60 },
    flame: ['150, 255, 240', '20, 190, 180'],
    // A top hat with a feather, silver curls, rosy cheeks and a brass whistle.
    face: `<path d="M10 62c2-10 10-14 22-14s20 4 22 14z" fill="#c9304a"/><path d="M27 48l5 8 5-8z" fill="#fff"/><path d="M16 53l4 9M48 53l-4 9" stroke="#ffd45e" stroke-width="3"/>
<circle cx="14" cy="36" r="8" fill="#d9dde6"/><circle cx="50" cy="36" r="8" fill="#d9dde6"/><circle cx="17" cy="26" r="7" fill="#e8ebf2"/><circle cx="47" cy="26" r="7" fill="#e8ebf2"/>
<ellipse cx="32" cy="35" rx="14" ry="16" fill="#f3c6a5"/><path d="M18 30c3-7 8-9 14-9s11 2 14 9c-5-3-9-4-14-4s-9 1-14 4z" fill="#e8ebf2"/>
<path d="M20 4h24v15H20z" fill="#1d6f72"/><path d="M20 13h24v5H20z" fill="#ffd45e"/><path d="M12 18h40v4H12z" fill="#175a5d"/><path d="M41 14C41 5 46 2 51 1c1 6-2 11-8 14z" fill="#3fe0d0"/>
<path d="M22 31.5q3.5-3.5 7-1M35 30.5q3.5-2.5 7 1" stroke="#a9a3a6" stroke-width="1.6" fill="none" stroke-linecap="round"/><circle cx="26" cy="36" r="2.1" fill="#22120b"/><circle cx="38" cy="36" r="2.1" fill="#22120b"/>
<circle cx="21" cy="41" r="3" fill="#ee9f8c"/><circle cx="43" cy="41" r="3" fill="#ee9f8c"/><circle cx="32" cy="45" r="2.6" fill="#a34b3f"/><path d="M33 43h13v5H33z" fill="#ffd45e" stroke="#a87b00"/><circle cx="46" cy="46" r="3.6" fill="#ffd45e" stroke="#a87b00"/>`,
  },
];

/** Experience needed for each level, as in HeroLevels in server/Game/Hero.cs. */
export const LEVEL_NEEDS = [0, 100, 400, 800, 1400, 2200];
/** The level that brings the big skill, and the one that makes both ready sooner. */
export const BIG_SKILL_LEVEL = 3;
const QUICK_LEVEL = 5;

/** Seconds until a skill is ready again, at the level of the ship. */
export function pauseOf(skill: SkillInfo, own: Pick<ShipState, 'heroLevel'>): number {
  return own.heroLevel >= QUICK_LEVEL ? skill.pause * 0.8 : skill.pause;
}

/** What a new level brings. */
export function levelGain({ heroLevel, hero }: Pick<ShipState, 'heroLevel' | 'hero'>): string {
  return heroLevel === BIG_SKILL_LEVEL ? `${usesTouch() ? 'You can use' : 'Press F for'} ${HEROES[hero]!.big.name}` : heroLevel === QUICK_LEVEL ? 'Your skills are ready sooner'
    : heroLevel === LEVEL_NEEDS.length ? 'More health and damage, and golden edges' : 'More health and damage';
}

/** The face of a hero where no name stands beside it, so that it says who it is. */
export function namedPortrait(hero: number): SVGElement {
  const svg = portrait(hero);
  const title = document.createElementNS('http://www.w3.org/2000/svg', 'title');
  title.textContent = HEROES[hero]!.name;
  svg.prepend(title);
  svg.removeAttribute('aria-hidden');
  svg.setAttribute('role', 'img');
  svg.setAttribute('aria-label', HEROES[hero]!.name);
  return svg;
}

/** The face of a hero, as large as its style says. */
export function portrait(hero: number): SVGElement {
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  svg.setAttribute('viewBox', '0 0 64 64');
  svg.setAttribute('aria-hidden', 'true');
  svg.classList.add('portrait');
  svg.innerHTML = HEROES[hero]!.face;
  return svg;
}

const PULL_RANGE = 800;
const PULL_SPREAD = (50 * Math.PI) / 180;
const GRAB_RANGE = 350;
const PACK_RANGE = 450;
const WHISTLE_RANGE = 350;
const MAX_SHIELD = 100;

/** Why the skill can't be used now, or null when it can. The server decides, but doesn't tell why. */
export function whyNoSkill(own: ShipState, { match, ships, pickups, rocks, monsters }: Pick<State, 'match' | 'ships' | 'pickups' | 'rocks' | 'monsters'>, world: { width: number; height: number }, big = false): string | null {
  const { name } = HEROES[own.hero]![big ? 'big' : 'skill'];
  const wait = big ? own.bigReadyIn : own.skillReadyIn;
  if (own.health <= 0) return 'Your ship is destroyed';
  if (match.phase === 0) return 'The match has not started yet';
  if (own.inBase) return 'Skills only work outside your base';
  if (big && own.heroLevel < BIG_SKILL_LEVEL) return `${name} comes at level ${BIG_SKILL_LEVEL}`;
  if (wait > 0) return `${name} is ready in ${Math.ceil(wait)}`;
  if (big) return null;
  const away = (thing: { x: number; y: number }) => Math.hypot(delta(own.x, thing.x, world.width), delta(own.y, thing.y, world.height));
  const turn = (thing: { x: number; y: number }) => delta(own.angle, Math.atan2(delta(own.y, thing.y, world.height), delta(own.x, thing.x, world.width)), 2 * Math.PI);
  const useful = (p: PickupState) => p.age < 20 && away(p) < PULL_RANGE + 30 && Math.abs(turn(p)) < PULL_SPREAD + 0.1;
  if (own.hero === 1 && !ships.some((s) => s.side === own.side && s.health > 0 && s.shield < MAX_SHIELD && away(s) < PACK_RANGE + 30)) return 'Everyone nearby has a full shield';
  if (own.hero === 2 && !pickups.some(useful)) return 'There is nothing to collect in front of you';
  if (own.hero === 3 && !rocks.some((r) => !r.thrown && away(r) < GRAB_RANGE + ROCK_RADIUS[r.size]!)) return 'There is no rock near enough to throw';
  const hears = (x: number, y: number) => away({ x, y }) < WHISTLE_RANGE + 60;
  if (own.hero === 4 && !ships.some((s) => s.side !== own.side && s.health > 0 && hears(s.x, s.y))
    && !monsters.some((m) => m.side !== own.side && m.wakesIn <= 0 && m.body.some((x, i) => i % 2 === 0 && hears(x, m.body[i + 1]!)))) return 'Nobody is near enough to hear the whistle';
  return null;
}

/** The faces to choose from, with a few words about the chosen one. */
export class HeroPicker {
  private readonly buttons: HTMLButtonElement[];
  private readonly about = document.createElement('p');
  private shown = -1;

  constructor(root: HTMLElement, pick: (hero: number) => void) {
    const faces = document.createElement('div');
    this.buttons = HEROES.map((hero, i) => {
      const button = document.createElement('button');
      button.type = 'button';
      const role = document.createElement('small');
      role.textContent = hero.role.name;
      button.append(portrait(i), hero.name, role);
      button.onclick = () => { button.blur(); saveHero(i); pick(i); };
      faces.append(button);
      return button;
    });
    faces.className = 'faces';
    root.classList.add('heroes');
    root.append(faces, this.about);
  }

  show(hero: number): void {
    if (hero === this.shown) return;
    this.shown = hero;
    this.buttons.forEach((button, i) => button.setAttribute('aria-pressed', String(i === hero)));
    const { about, line, role, skill, big } = HEROES[hero]!;
    const quote = document.createElement('q');
    quote.textContent = line;
    const lines = [{ letter: 'R', ...skill }, { letter: 'F', ...big }].map(({ letter, name, what, pause }) => {
      const row = document.createElement('span');
      const key = document.createElement('kbd');
      const title = document.createElement('b');
      key.textContent = letter;
      title.textContent = name;
      row.append(key, title, ` ${what} ${letter === 'F' ? `From level ${BIG_SKILL_LEVEL}, every` : 'Every'} ${pause} s.`);
      return row;
    });
    const who = document.createElement('span');
    who.className = 'who';
    who.append(about, ' ', quote);
    const part = document.createElement('span');
    const title = document.createElement('b');
    title.textContent = `${role.name}.`;
    part.append(title, ` ${role.better}, but ${role.worse}.`);
    this.about.replaceChildren(who, part, ...lines);
  }
}

const HERO_KEY = KEYS.hero;

/** The hero picked in this tab, or else the last one in this browser, or null when the server may choose. */
export function savedHero(): number | null {
  const saved = sessionStorage.getItem(HERO_KEY) ?? localStorage.getItem(HERO_KEY);
  return saved !== null && HEROES[Number(saved)] ? Number(saved) : null;
}

export function saveHero(hero: number): void {
  sessionStorage.setItem(HERO_KEY, String(hero));
  localStorage.setItem(HERO_KEY, String(hero));
  remember({ hero });
}
