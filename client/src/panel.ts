import { percent } from './base.ts';
import type { BaseCondition, ShipState } from './protocol.ts';
import { COLORS } from './ships.ts';
import { TEAMS } from './teams.ts';

/** On the keys 1 to 5, as in server/Game/Weapon.cs. */
const WEAPONS = ['Basic gun', 'Heavy shots', 'Short laser', 'Long laser', 'Cluster bomb'];
const SAVED = 'asteroids.panel';
const NEWS_MS = 2500;

/** What to tell a player who just collected something, or null. */
export function news(before: ShipState, now: ShipState): string | null {
  if (before.health <= 0 || now.health <= 0) return null;
  const weapon = now.ammunition.findIndex((left, i) => left > before.ammunition[i]!);
  if (weapon > 0) return `${WEAPONS[weapon]}. Press ${weapon + 1} to use it`;
  if (now.shield > before.shield) return `+${Math.round(now.shield - before.shield)} shield`;
  const coins = now.coins - before.coins;
  if (coins > 0) return coins === 1 ? '+1 coin' : `+${coins} coins`;
  if (now.maxHealth === before.maxHealth && now.health > before.health) return `+${Math.round(now.health - before.health)} health`;
  return null;
}

/** The see-through stats panel on the left, in two sizes. */
export class Panel {
  private readonly root = document.querySelector<HTMLElement>('#panel')!;
  private readonly button = document.querySelector<HTMLButtonElement>('#panel-toggle')!;
  private readonly newsLine = document.querySelector<HTMLElement>('#news')!;
  private readonly weapons: { button: HTMLButtonElement; left: HTMLElement }[];
  private before: ShipState | null = null;
  private newsTimer = 0;
  private shown = '';

  constructor(selectWeapon: (weapon: number) => void) {
    this.weapons = WEAPONS.map((name, i) => {
      const button = document.createElement('button');
      const left = document.createElement('b');
      button.type = 'button';
      button.append(`${i + 1}  ${name}`, left);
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

    const players = ships
      .map((s) => ({ id: s.id, color: s.color, score: s.score, side: s.side, computer: s.computer }))
      .sort((a, b) => b.score - a.score || a.id - b.id);
    const { score, coins, weapon, ammunition, maxHealth } = own;
    const [health, shield] = [Math.ceil(own.health), Math.ceil(own.shield)];
    // States arrive 20 times a second, but the page only needs to change when a number does.
    const content = JSON.stringify([players, score, coins, weapon, ammunition, maxHealth, health, shield, wave, Math.ceil(home.shield), Math.ceil(home.health), home.healing > 0]);
    if (content === this.shown && !this.root.hidden) return;
    this.shown = content;
    this.root.hidden = false;

    fill('#panel-main', [['Health', `${health} / ${maxHealth}`], ['Shield', shield], ['Coins', coins]]);
    document.querySelector('#panel-main dd')!.classList.toggle('low', health <= maxHealth * 0.3);
    showBar('#base-shield', home.shield, home.startShield, '');
    showBar('#base-health', home.health, home.maxHealth, home.healing > 0 ? ' +' : '');
    fill('#panel-game', [['Score', score], ['Wave', wave], ['Players', ships.length]]);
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
      head.className = 'team';
      head.style.color = team.color;
      total.textContent = String(members.reduce((sum, p) => sum + p.score, 0));
      head.append(side === own.side ? `${team.name} (your team)` : team.name, total);
      return [head, ...members.map((player) => {
      const row = document.createElement('li');
      const dot = document.createElement('i');
      const points = document.createElement('b');
      const color = COLORS[player.color % COLORS.length]!;
      dot.style.background = color.value;
      points.textContent = String(player.score);
      row.classList.toggle('own', player.id === own.id);
      row.append(dot, color.name + (player.id === own.id ? ' (you)' : player.computer ? ' (computer)' : ''), points);
      return row;
      })];
    }));
  }

  private setSmall(small: boolean): void {
    this.root.classList.toggle('small', small);
    this.button.textContent = small ? '+' : '−';
    this.button.title = small ? 'Show more (P)' : 'Show less (P)';
    this.button.setAttribute('aria-label', this.button.title);
    this.button.setAttribute('aria-expanded', String(!small));
  }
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
