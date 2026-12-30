import { icon, type IconName, paintShip } from './icons.ts';
import { usesLetters } from './keyboard.ts';
import type { BaseCondition, ShipState } from './protocol.ts';

/** In the order of ShopItem in server/Game/Shop.cs. level is set for ships, and part for what isn't always there. */
export const ITEMS: { name: string; amount: string; icon?: IconName; level?: number; part?: 'base' | 'starters'; /** A letter that buys it while the shop is open. */ key?: string }[] = [
  { name: 'Heavy shots', amount: '×40', icon: 'heavy' },
  { name: 'Short laser', amount: '×15', icon: 'short' },
  { name: 'Long laser', amount: '×10', icon: 'long' },
  { name: 'Cluster bomb', amount: '×3', icon: 'cluster' },
  { name: 'Repair', amount: '10 a second', icon: 'repair' },
  { name: 'Shield', amount: '+50', icon: 'shield' },
  { name: 'Fighter', amount: '150 health', level: 1 },
  { name: 'Cruiser', amount: '200 health', level: 2 },
  { name: 'Repair base', amount: '+20% in 30 s', icon: 'baseRepair', part: 'base', key: 'Q' },
  { name: 'Base shield', amount: '+50% in 30 s', icon: 'baseShield', part: 'base', key: 'W' },
  { name: 'Heavy shots', amount: '×10', icon: 'heavy', part: 'starters' },
  { name: 'Short laser', amount: '×3', icon: 'short', part: 'starters' },
  { name: 'Small shield', amount: '+20', icon: 'shield', part: 'starters' },
  { name: 'Better gun', amount: '', icon: 'gun', part: 'base', key: 'E' },
];
/** The guns of a base, in the order of GunClass in server/Game/BaseGun.cs. Every base starts with the first. */
export const GUNS = [
  { name: 'Basic gun', amount: '' },
  { name: 'Fast gun', amount: 'Faster, stronger' },
  { name: 'Heavy gun', amount: 'Aims better' },
  { name: 'Laser gun', amount: 'Rarely misses' },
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

type Tab = 'start' | 'ship' | 'base';
const TABS: Tab[] = ['start', 'ship', 'base'];

interface Tile { button: HTMLButtonElement; key: HTMLElement; name: HTMLElement; amount: HTMLElement; price: HTMLElement; picture: HTMLCanvasElement | null }

/** The tiles with things to buy, which only open in your own base. A low window shows one part at a time, with tabs. */
export class Shop {
  private readonly root = document.querySelector<HTMLElement>('#shop')!;
  private readonly coins = document.querySelector<HTMLElement>('#shop-coins')!;
  private readonly tabs = new Map(TABS.map((tab) => [tab, document.querySelector<HTMLButtonElement>(`#shop-tabs [data-tab=${tab}]`)!]));
  private readonly parts = new Map(TABS.map((tab) => [tab, document.querySelector<HTMLElement>(`#shop-${tab}`)!]));
  private readonly tiles: Tile[];
  private readonly scout: Tile;
  private readonly actions: ShopActions;
  private prices: number[] = [];
  private own: ShipState | null = null;
  /** Our base, while things for it are for sale. */
  private home: BaseCondition | null = null;
  private tab: Tab = 'ship';
  private shown = '';
  private painted = '';

  constructor(actions: ShopActions) {
    this.actions = actions;
    const add = (tab: Tab, key: string, item: { name: string; amount: string; icon?: IconName }, action: () => void): Tile => {
      const button = document.createElement('button');
      const [keyLabel, name, amount, price] = ['kbd', 'span', 'em', 'b'].map((tag) => document.createElement(tag)) as [HTMLElement, HTMLElement, HTMLElement, HTMLElement];
      const picture = item.icon ? null : document.createElement('canvas');
      [keyLabel.textContent, name.textContent, amount.textContent] = [key, item.name, item.amount];
      button.type = 'button';
      button.append(keyLabel, picture ?? icon(item.icon!), name, amount, price);
      button.onclick = () => { button.blur(); action(); };
      this.parts.get(tab)!.querySelector('.tiles')!.append(button);
      return { button, key: keyLabel, name, amount, price, picture };
    };
    // The keys 1 to 9 are for the ship, and Q, W and E for the base. The rest is bought by clicking.
    this.scout = add('ship', '1', { name: 'Scout', amount: '100 health' }, () => this.actions.change(0));
    this.tiles = ITEMS.map((item, i) => add(item.part === 'starters' ? 'start' : item.part ?? 'ship', item.key ?? (item.part ? '' : String(i + FIRST_KEY)), item, () => this.choose(i)));
    this.tabs.forEach((button, tab) => { button.onclick = () => { button.blur(); this.open(); this.turnTo(tab); }; });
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
      this.turnTo(this.parts.get('start')!.hidden ? 'ship' : 'start');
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

  /** Which part a low window shows. */
  private turnTo(tab: Tab): void {
    this.tab = tab;
    this.root.dataset.tab = tab;
    this.tabs.forEach((button, name) => button.setAttribute('aria-pressed', String(name === tab)));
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
    const content = JSON.stringify([own.coins, own.color, own.hero, own.shield, own.health, own.repairing, own.level, own.owned, own.canShop, own.canBuyStarters, own.canPickHero, usesLetters(), this.home && [this.home.shield + this.home.shieldComing >= this.home.maxShield, this.home.health < this.home.maxHealth, this.home.healing > 0, this.home.gun.level]]);
    if (content === this.shown) return;
    this.shown = content;
    this.coins.textContent = own.canShop ? String(own.coins) : 'Slow down to buy';
    this.coins.setAttribute('aria-label', own.canShop ? `You have ${own.coins} coins` : 'Slow down to buy');
    this.coins.classList.toggle('coins', own.canShop);
    document.querySelector<HTMLElement>('#shop-heroes')!.hidden = !own.canPickHero;
    document.querySelector<HTMLElement>('#shop-starters')!.hidden = !own.canBuyStarters;
    const hasStart = own.canPickHero || own.canBuyStarters;
    this.parts.get('start')!.hidden = this.tabs.get('start')!.hidden = !hasStart;
    if (!hasStart && this.tab === 'start') this.turnTo('ship');

    const looks = `${own.color} ${own.hero}`;
    if (looks !== this.painted) {
      this.painted = looks;
      [this.scout, ...this.tiles].forEach(({ picture }, i) => { if (picture) paintShip(picture, i === 0 ? 0 : ITEMS[i - 1]!.level!, own.color, own.hero); });
    }

    this.scout.button.disabled = !own.canShop || own.level === 0;
    this.scout.price.textContent = own.level === 0 ? 'Flying it' : 'Yours';
    this.scout.button.classList.toggle('flying', own.level === 0);
    if (this.home) {
      // The next step, or the best gun when we have that.
      const gun = this.tiles[ITEMS.findIndex((item) => item.name === 'Better gun')]!;
      const next = GUNS[Math.min(this.home.gun.level, GUNS.length - 1)]!;
      [gun.name.textContent, gun.amount.textContent] = [next.name, next.amount];
    }
    // W is thrust for those who steer with letters.
    this.tiles[ITEMS.findIndex((item) => item.key === 'W')]!.key.textContent = usesLetters() ? '' : 'W';
    this.tiles.forEach(({ button, price }, i) => {
      const cost = priceOf(i, own, this.prices, this.home);
      const no = refusal(i, own, cost, this.home);
      const { level, name } = ITEMS[i]!;
      const owned = level !== undefined && own.owned.includes(level);
      const tooDear = no === 'Too few coins';
      button.disabled = !own.canShop || no !== null;
      // The bar behind a repair shows how far it has come.
      const repairs = name === 'Repair' && own.repairing > 0;
      button.classList.toggle('working', repairs);
      button.style.setProperty('--done', repairs ? `${100 * own.health / (own.health + own.repairing)}%` : '0%');
      button.classList.toggle('flying', owned && own.level === level);
      button.classList.toggle('dear', tooDear);
      button.title = no ?? '';
      const asPrice = !owned && (no === null || tooDear);
      price.classList.toggle('coins', asPrice);
      price.textContent = owned ? (no ?? 'Yours') : asPrice ? String(cost) : no;
      if (asPrice) price.setAttribute('aria-label', cost === 1 ? '1 coin' : `${cost} coins`);
      else price.removeAttribute('aria-label');
    });
  }
}
