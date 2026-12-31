import { BIG_SKILL_LEVEL, HEROES, LEVEL_NEEDS, pauseOf, portrait } from './heroes.ts';
import { percent } from './base.ts';
import type { BaseCondition, ShipState } from './protocol.ts';
import { COLORS, DESIGNS, nameOf } from './ships.ts';
import { markIcon, relationTo } from './marks.ts';
import { GUNS, SHIELD_PER_SECOND } from './shop.ts';
import { TEAMS } from './teams.ts';
import { usesTouch } from './touch-mode.ts';

/** On the keys 1 to 5, as in server/Game/Weapon.cs. */
export const WEAPONS = ['Basic gun', 'Heavy shots', 'Laser', 'Homing missiles', 'Cluster bomb'];
/** Pickups that can be kept for later. item is their place in PickupKind in server/Game/Pickup.cs. */
export const SAVED_KINDS = {
  health: { name: 'Health', key: 'Q', item: 6 },
  shield: { name: 'Shield', key: 'E', item: 5 },
} as const;
export type SavedKind = keyof typeof SAVED_KINDS;
const KINDS = ['health', 'shield'] as const;
const MAX_SHIELD = 100;

const savedOf = (kind: SavedKind, ship: ShipState) => (kind === 'health' ? ship.savedHealth : ship.savedShield);

/** Why a saved pickup can't be used now, or null when it can. */
export function whyNot(kind: SavedKind, own: ShipState): string | null {
  if (savedOf(kind, own).length === 0) return `You have no ${kind} saved`;
  const full = kind === 'health' ? own.health >= own.maxHealth : own.shield >= MAX_SHIELD;
  return full ? `Your ${kind} is already full` : null;
}

const SAVED = 'asteroids.panel';
const NEWS_MS = 2500;

/** Shown while the ship is upgraded or its shield loads, with the seconds left. One line for each. */
export function workNotice({ upgrading, shieldComing }: Pick<ShipState, 'upgrading' | 'shieldComing'>): string | null {
  const lines = [];
  if (upgrading > 0) lines.push(`Upgrading ship… ${Math.ceil(upgrading)}`);
  if (shieldComing > 0) lines.push(`Loading shield… ${Math.ceil(shieldComing / SHIELD_PER_SECOND)}`);
  return lines.join('\n') || null;
}

/** What to tell a player who just collected something, or null. */
export function news(before: ShipState, now: ShipState): string | null {
  if (before.health <= 0 || now.health <= 0) return null;
  const weapon = now.ammunition.findIndex((left, i) => left > before.ammunition[i]!);
  if (weapon > 0) return `${WEAPONS[weapon]}. ${usesTouch() ? 'Tap your weapon to change' : `Press ${weapon + 1} to use it`}`;
  for (const kind of KINDS) {
    const [had, has] = [savedOf(kind, before), savedOf(kind, now)];
    if (has.length <= had.length) continue;
    const amount = has.reduce((sum, n) => sum + n, 0) - had.reduce((sum, n) => sum + n, 0);
    return `Saved ${amount} ${kind}. ${usesTouch() ? 'Tap its button' : `Press ${SAVED_KINDS[kind].key}`} to use it`;
  }
  if (before.shieldComing === 0 && now.shieldComing === 0 && now.shield > before.shield) return `+${Math.round(now.shield - before.shield)} shield`;
  const coins = now.coins - before.coins;
  if (now.level > before.level) return `Your ship is now a ${DESIGNS[now.level]!.name}`;
  if (before.upgrading > 0 && now.upgrading === 0 && !now.inBase) return `Left before the upgrade was done. ${coins} coins back`;
  if (before.shieldComing > 0 && now.shieldComing === 0) return now.inBase ? 'Your shield is loaded' : `Left before the shield was loaded. ${coins} ${coins === 1 ? 'coin' : 'coins'} back`;
  if (before.repairing > 0 && now.repairing === 0) return now.inBase ? 'Repairs are done' : `Left before the repair was done. ${coins} ${coins === 1 ? 'coin' : 'coins'} back`;
  if (coins > 0) return coins === 1 ? '+1 coin' : `+${coins} coins`;
  // Less than 1 is the slow healing from help.
  if (before.repairing === 0 && now.repairing === 0 && now.maxHealth === before.maxHealth && now.health >= before.health + 1) return `+${Math.round(now.health - before.health)} health`;
  return null;
}

/** The see-through stats panel on the left, in two sizes. */
export class Panel {
  private readonly root = document.querySelector<HTMLElement>('#panel')!;
  private readonly button = document.querySelector<HTMLButtonElement>('#panel-toggle')!;
  private readonly newsLine = document.querySelector<HTMLElement>('#news')!;
  private readonly weapons: { button: HTMLButtonElement; left: HTMLElement }[];
  private readonly saved: Record<SavedKind, { button: HTMLButtonElement; list: HTMLElement }>;
  private readonly skills: { button: HTMLButtonElement; name: HTMLElement; left: HTMLElement; bar: HTMLElement }[];
  private readonly heroLevel = document.createElement('small');
  private readonly experience = document.createElement('u');
  private hero = -1;
  private before: ShipState | null = null;
  private newsTimer = 0;
  private shown = '';

  constructor(selectWeapon: (weapon: number) => void, useSaved: (kind: SavedKind) => void, useSkill: (big: boolean) => void) {
    this.skills = [false, true].map((big) => {
      const button = document.createElement('button');
      const [name, left, bar] = ['span', 'b', 'i'].map((tag) => document.createElement(tag)) as [HTMLElement, HTMLElement, HTMLElement];
      button.type = 'button';
      button.append(name, left, bar);
      button.onclick = () => { button.blur(); useSkill(big); };
      return { button, name, left, bar };
    });
    this.experience.append(document.createElement('i'));
    const savedButton = (kind: SavedKind) => {
      const button = document.createElement('button');
      const list = document.createElement('b');
      button.type = 'button';
      button.append(keyLabel(SAVED_KINDS[kind].key), `Saved ${kind}`, list);
      button.onclick = () => { button.blur(); useSaved(kind); };
      document.querySelector('#panel-saved')!.append(button);
      return { button, list };
    };
    this.saved = { health: savedButton('health'), shield: savedButton('shield') };
    this.weapons = WEAPONS.map((name, i) => {
      const button = document.createElement('button');
      const left = document.createElement('b');
      button.type = 'button';
      button.append(keyLabel(String(i + 1)), name, left);
      button.onclick = () => { button.blur(); selectWeapon(i); };
      document.querySelector('#panel-weapons')!.append(button);
      return { button, left };
    });
    // Without blur, the space bar would press the button again instead of only firing.
    this.button.onclick = () => { this.button.blur(); this.toggle(); };
    let small = innerWidth < 800;
    try { small = (localStorage.getItem(SAVED) ?? (small ? 'small' : 'large')) === 'small'; } catch { /* Not remembered, then. */ }
    this.setSmall(small);
  }

  /** Shows a short message for a moment. */
  say(text: string): void {
    this.newsLine.textContent = text;
    clearTimeout(this.newsTimer);
    this.newsTimer = window.setTimeout(() => { this.newsLine.textContent = ''; }, NEWS_MS);
  }

  toggle(): void {
    // With touch, a small strip is always there, and the whole panel comes and goes.
    if (usesTouch()) {
      document.body.classList.toggle('stats');
      this.button.textContent = '×';
      this.button.title = 'Close';
      this.button.setAttribute('aria-label', 'Close');
      return;
    }
    const small = !this.root.classList.contains('small');
    this.setSmall(small);
    try { localStorage.setItem(SAVED, small ? 'small' : 'large'); } catch { /* Not remembered, then. */ }
  }

  hide(): void {
    this.root.hidden = true;
    this.before = null;
  }

  update(ships: ShipState[], own: ShipState, wave: number, home: BaseCondition): void {
    const text = this.before && news(this.before, own);
    this.before = own;
    if (text) this.say(text);

    this.showHero(own);
    const players = ships
      .map((s) => ({ id: s.id, name: s.name, color: s.color, score: s.score, side: s.side, computer: s.computer }))
      .sort((a, b) => b.score - a.score || a.id - b.id);
    const { score, coins, weapon, ammunition, maxHealth } = own;
    const [health, shield] = [Math.ceil(own.health), Math.ceil(own.shield)];
    // States arrive 20 times a second, but the page only needs to change when a number does.
    const content = JSON.stringify([players, score, coins, weapon, ammunition, maxHealth, health, shield, wave, Math.ceil(home.shield), Math.ceil(home.health), home.healing > 0, home.shieldComing > 0, home.gun.level, own.savedHealth, own.savedShield]);
    if (content === this.shown && !this.root.hidden) return;
    this.shown = content;
    this.root.hidden = false;

    fill('#panel-main', [['Health', `${health} / ${maxHealth}`], ['Shield', shield], ['Coins', coins]]);
    document.querySelector('#panel-main dd')!.classList.toggle('low', health <= maxHealth * 0.3);
    for (const kind of KINDS) {
      const { button, list } = this.saved[kind];
      const amounts = savedOf(kind, own);
      button.disabled = amounts.length === 0;
      list.textContent = amounts.length === 0 ? '0' : amounts.join(' · ');
    }
    showBar('#base-shield', home.shield, home.maxShield, home.shieldComing > 0 ? ' +' : '');
    showBar('#base-health', home.health, home.maxHealth, home.healing > 0 ? ' +' : '');
    document.querySelector('#base-gun b')!.textContent = GUNS[home.gun.level - 1]!.name;
    fill('#panel-game', [['Score', score], ['Players', ships.length]]);
    this.weapons.forEach(({ button, left }, i) => {
      left.textContent = i === 0 ? '∞' : String(ammunition[i]);
      button.disabled = i > 0 && ammunition[i] === 0;
      button.setAttribute('aria-pressed', String(i === weapon));
    });
    document.querySelector('#panel-players')!.replaceChildren(...TEAMS.flatMap((team, side) => {
      const members = players.filter((p) => p.side === side);
      if (members.length === 0) return [];
      const head = document.createElement('li');
      const total = document.createElement('b');
      const relation = document.createElement('small');
      head.className = 'team';
      head.style.color = team.color;
      relation.textContent = side === own.side ? 'your team' : 'opponents';
      total.textContent = String(members.reduce((sum, p) => sum + p.score, 0));
      head.append(markIcon(relationTo(side, own.side)), team.name, relation, total);
      return [head, ...members.map((player) => {
      const row = document.createElement('li');
      const dot = document.createElement('i');
      const points = document.createElement('b');
      const color = COLORS[player.color % COLORS.length]!;
      dot.style.background = color.value;
      points.textContent = String(player.score);
      row.classList.toggle('own', player.id === own.id);
      const name = document.createElement('span');
      name.textContent = nameOf(player, own.id);
      row.append(dot, name, points);
      return row;
      })];
    }));
  }

  /** The hero with its level, and how long until its skills are ready. */
  private showHero(own: ShipState): void {
    const hero = HEROES[own.hero]!;
    if (this.hero !== own.hero) {
      this.hero = own.hero;
      const who = document.createElement('strong');
      who.append(hero.name, this.heroLevel);
      document.querySelector('#panel-hero')!.replaceChildren(portrait(own.hero), who, this.experience, ...this.skills.map((s) => s.button));
    }
    const [from, to] = [LEVEL_NEEDS[own.heroLevel - 1]!, LEVEL_NEEDS[own.heroLevel]];
    this.heroLevel.textContent = `Lv ${own.heroLevel}`;
    this.experience.title = to === undefined ? 'The highest level' : `${own.experience} of ${to} experience`;
    (this.experience.firstElementChild as HTMLElement).style.width = `${to === undefined ? 100 : 100 * (own.experience - from) / (to - from)}%`;
    this.skills.forEach(({ button, name, left, bar }, i) => {
      const [key, skill, readyIn] = i === 0 ? ['R', hero.skill, own.skillReadyIn] as const : ['F', hero.big, own.bigReadyIn] as const;
      const learned = i === 0 || own.heroLevel >= BIG_SKILL_LEVEL;
      const wait = Math.ceil(readyIn);
      name.replaceChildren(keyLabel(key), skill.name);
      left.textContent = !learned ? `Lv ${BIG_SKILL_LEVEL}` : wait > 0 ? String(wait) : '';
      button.title = skill.what;
      button.setAttribute('aria-label', `${skill.name}, ${!learned ? `from level ${BIG_SKILL_LEVEL}` : wait > 0 ? `ready in ${wait}` : 'ready'} (${key})`);
      button.classList.toggle('ready', learned && wait === 0);
      button.classList.toggle('locked', !learned);
      bar.style.width = learned ? `${100 * (1 - Math.min(1, readyIn / pauseOf(skill, own)))}%` : '0';
    });
  }

  private setSmall(small: boolean): void {
    this.root.classList.toggle('small', small);
    this.button.textContent = small ? '+' : '−';
    this.button.title = small ? 'Show more (P)' : 'Show less (P)';
    this.button.setAttribute('aria-label', this.button.title);
    this.button.setAttribute('aria-expanded', String(!small));
  }
}

/** Hidden for those who play with their thumbs. */
function keyLabel(key: string): HTMLElement {
  const label = document.createElement('kbd');
  label.textContent = key;
  return label;
}

function showBar(row: string, value: number, full: number, sign: string): void {
  const bar = document.querySelector<HTMLElement>(`${row} i`)!;
  bar.style.width = `${Math.min(100, (value / full) * 100)}%`;
  bar.classList.toggle('low', value <= full * 0.3);
  document.querySelector(`${row} b`)!.textContent = percent(value, full) + sign;
}

function fill(list: string, rows: [string, string | number][]): void {
  document.querySelector(list)!.replaceChildren(...rows.flatMap(([name, value]) => {
    const term = document.createElement('dt');
    const number = document.createElement('dd');
    term.textContent = name;
    number.textContent = String(value);
    return [term, number];
  }));
}
