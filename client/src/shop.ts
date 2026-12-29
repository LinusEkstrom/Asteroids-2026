import { usesLetters } from './keyboard.ts';
import type { BaseCondition, ShipState } from './protocol.ts';

/** In the order of ShopItem in server/Game/Shop.cs. level is set for ships, and part for what isn't always there. */
export const ITEMS: { name: string; what: string; level?: number; part?: 'base' | 'starters'; /** A letter that buys it while the shop is open. */ key?: string }[] = [
  { name: 'Heavy shots', what: '40 shots' },
  { name: 'Short laser', what: '15 beams' },
  { name: 'Long laser', what: '10 beams' },
  { name: 'Cluster bomb', what: '3 bombs' },
  { name: 'Repair', what: '10 a second' },
  { name: 'Shield', what: '+50 shield' },
  { name: 'Fighter', what: '150 health', level: 1 },
  { name: 'Cruiser', what: '200 health', level: 2 },
  { name: 'Repair base', what: '+20% in 30 s', part: 'base', key: 'Q' },
  { name: 'Base shield', what: '+50% in 30 s', part: 'base', key: 'W' },
  { name: 'Heavy shots', what: '10 shots', part: 'starters' },
  { name: 'Short laser', what: '3 beams', part: 'starters' },
  { name: 'Small shield', what: '+20 shield', part: 'starters' },
  { name: 'Better gun', what: '', part: 'base', key: 'E' },
];
/** The guns of a base, in the order of GunClass in server/Game/BaseGun.cs. Every base starts with the first. */
export const GUNS = [
  { name: 'Basic gun', what: '' },
  { name: 'Fast gun', what: 'faster, stronger' },
  { name: 'Heavy gun', what: 'aims better' },
  { name: 'Laser gun', what: 'rarely misses' },
];
/** Weapons are bought with the same key that chooses them, so the first item is on 2. */
const FIRST_KEY = 2;
const MAX_SHIELD = 100;
const HEALTH_PER_COIN = 4;
/** As in server/Game/Ship.cs. */
const REPAIR_PER_SECOND = 10;

/** Coins that something costs now. You pay for the health that a repair gives back, or for as much as you can afford. */
export function priceOf(item: number, own: ShipState, prices: number[], home: BaseCondition | null = null): number {
  if (ITEMS[item]!.name === 'Better gun') return home?.gun.nextPrice ?? prices[item]!;
  if (ITEMS[item]!.name !== 'Repair') return prices[item]!;
  return Math.max(prices[item]!, Math.min(own.coins, Math.ceil((own.maxHealth - own.health) / HEALTH_PER_COIN)));
}

/** Why something can't be bought now, or null when it can. */
export function refusal(item: number, own: ShipState, price: number, home: BaseCondition | null = null): string | null {
  const { name, level, part } = ITEMS[item]!;
  if (part === 'starters' && !own.canBuyStarters) return 'Too late';
  if (part === 'base') {
    if (!home) return 'Too late';
    if (name === 'Base shield' && home.shield + home.shieldComing >= home.maxShield) return 'Full';
    if (name === 'Better gun' && home.gun.nextPrice === null) return 'Best gun';
    if (name === 'Repair base' && home.healing > 0) return 'Repairing';
    if (name === 'Repair base' && home.health >= home.maxHealth) return 'Not damaged';
  }
  if (level !== undefined && own.owned.includes(level)) return own.level === level ? 'Flying it' : null;
  if ((name === 'Shield' || name === 'Small shield') && own.shield >= MAX_SHIELD) return 'Full';
  if (name === 'Repair' && own.repairing > 0) return `Ready in ${Math.ceil(own.repairing / REPAIR_PER_SECOND)} s`;
  if (name === 'Repair' && own.health >= own.maxHealth) return 'Not damaged';
  return own.coins < price ? 'Too few coins' : null;
}

export interface ShopActions { buy: (item: number) => void; change: (level: number) => void; refuse: () => void }

/** The list of things to buy, which only opens in your own base. */
export class Shop {
  private readonly root = document.querySelector<HTMLElement>('#shop')!;
  private readonly coins = document.querySelector<HTMLElement>('#shop-coins')!;
  private readonly rows: { button: HTMLButtonElement; name: HTMLElement; what: HTMLElement; price: HTMLElement }[];
  private readonly scout: HTMLButtonElement;
  private readonly actions: ShopActions;
  private prices: number[] = [];
  private own: ShipState | null = null;
  /** Our base, while things for it are for sale. */
  private home: BaseCondition | null = null;
  private readonly starters: HTMLElement;
  private shown = '';

  constructor(actions: ShopActions) {
    this.actions = actions;
    const list = document.querySelector('#shop-items')!;
    const add = (to: Element, key: string, name: string, what: string, action: () => void) => {
      const button = document.createElement('button');
      const parts = [key, name, what, ''].map((text, i) => {
        const part = document.createElement(['kbd', 'span', 'small', 'b'][i]!);
        part.textContent = text;
        return part;
      });
      button.type = 'button';
      button.append(...parts);
      button.onclick = () => { button.blur(); action(); };
      to.append(button);
      return { button, name: parts[1]!, what: parts[2]!, price: parts[3]! };
    };
    const part = (title: string) => {
      const box = document.createElement('div');
      const heading = document.createElement('h3');
      heading.textContent = title;
      box.append(heading);
      list.append(box);
      return box;
    };
    this.starters = part('To start with, until you leave the base');
    const ship = part('For your ship');
    const base = part('For your base, shared by the team');
    // The keys 1 to 9 are for the ship, and Q, W and E for the base. The rest is bought by clicking.
    this.rows = ITEMS.map(({ name, what, part: where, key }, i) =>
      add(where === 'starters' ? this.starters : where === 'base' ? base : ship, key ?? (where ? '' : String(i + FIRST_KEY)), name, what, () => this.choose(i)));
    const scout = add(ship, '1', 'Scout', '100 health', () => this.actions.change(0));
    scout.price.textContent = 'Yours';
    this.scout = scout.button;
    ship.querySelector('h3')!.after(this.scout);
    document.querySelector<HTMLButtonElement>('#shop-close')!.onclick = () => this.close();
  }

  get isOpen(): boolean {
    return !this.root.hidden;
  }

  setPrices(prices: number[]): void {
    this.prices = prices;
    this.shown = '';
  }

  /** Opens or closes the shop. Returns false when it can't open here. */
  toggle(): boolean {
    if (this.isOpen) this.close();
    else if (this.own?.canShop) {
      this.root.hidden = false;
      this.show();
    } else return false;
    return true;
  }

  open(): void {
    if (!this.isOpen) this.toggle();
  }

  close(): void {
    if (this.isOpen) this.closedAt = performance.now();
    this.root.hidden = true;
  }

  private closedAt = -Infinity;
  get hasJustClosed(): boolean {
    return performance.now() - this.closedAt < 600;
  }

  /** Q, W or E pressed while the shop is open. */
  pressLetter(letter: string): void {
    this.choose(ITEMS.findIndex((item) => item.key === letter));
  }

  /** A number key pressed while the shop is open. */
  press(number: number): void {
    if (number === 1) this.actions.change(0);
    else this.choose(number - FIRST_KEY);
  }

  update(own: ShipState, home: BaseCondition | null): void {
    this.own = own;
    this.home = home;
    if (!own.inBase) this.close();
    if (this.isOpen) this.show();
  }

  private choose(item: number): void {
    const { own } = this;
    if (!own || !ITEMS[item]) return;
    if (refusal(item, own, priceOf(item, own, this.prices, this.home), this.home) !== null) return this.actions.refuse();
    const { level } = ITEMS[item]!;
    if (level !== undefined && own.owned.includes(level)) this.actions.change(level);
    else this.actions.buy(item);
  }

  private show(): void {
    const own = this.own!;
    const content = JSON.stringify([own.coins, own.shield, own.health, own.repairing, own.level, own.owned, own.canShop, own.canBuyStarters, own.canPickHero, usesLetters(), this.home && [this.home.shield + this.home.shieldComing >= this.home.maxShield, this.home.health < this.home.maxHealth, this.home.healing > 0, this.home.gun.level]]);
    if (content === this.shown) return;
    this.shown = content;
    this.coins.textContent = own.canShop ? `You have ${own.coins} coins` : 'Slow down to buy';
    this.starters.hidden = !own.canBuyStarters;
    document.querySelector<HTMLElement>('#shop-heroes')!.hidden = !own.canPickHero;
    this.scout.disabled = !own.canShop || own.level === 0;
    this.scout.querySelector('b')!.textContent = own.level === 0 ? 'Flying it' : 'Yours';
    if (this.home) {
      // The next step, or the best gun when we have that.
      const gun = this.rows[ITEMS.findIndex((item) => item.name === 'Better gun')]!;
      const next = GUNS[Math.min(this.home.gun.level, GUNS.length - 1)]!;
      [gun.name.textContent, gun.what.textContent] = [next.name, next.what];
    }
    // W is thrust for those who steer with letters.
    const thrust = ITEMS.findIndex((item) => item.key === 'W');
    this.rows[thrust]!.button.querySelector('kbd')!.textContent = usesLetters() ? '' : 'W';
    this.rows.forEach(({ button, price }, i) => {
      const cost = priceOf(i, own, this.prices, this.home);
      const no = refusal(i, own, cost, this.home);
      const { level } = ITEMS[i]!;
      const owned = level !== undefined && own.owned.includes(level);
      button.disabled = !own.canShop || no !== null;
      // The bar behind a repair shows how far it has come.
      const repairs = ITEMS[i]!.name === 'Repair' && own.repairing > 0;
      button.classList.toggle('working', repairs);
      button.style.setProperty('--done', repairs ? `${100 * own.health / (own.health + own.repairing)}%` : '0%');
      button.title = no ?? '';
      price.textContent = owned ? (no ?? 'Yours') : no && no !== 'Too few coins' ? no : cost === 1 ? '1 coin' : `${cost} coins`;
    });
  }
}
