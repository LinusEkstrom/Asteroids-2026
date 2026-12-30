import { icon, type IconName, paintShip } from './icons.ts';
import { usesLetters } from './keyboard.ts';
import { onRestored, timesRestored } from './paint.ts';
import type { BaseCondition, DronesState, ShipState } from './protocol.ts';

/** In the order of ShopItem in server/Game/Shop.cs. part is set for what isn't always there. */
export const ITEMS: { name: string; amount: string; /** The next ship has its own picture instead. */ icon?: IconName; part?: 'base' | 'starters'; /** Buys it while the shop is open. See keyOf. */ key?: string }[] = [
  { name: 'Heavy shots', amount: '×40', icon: 'heavy' },
  { name: 'Laser', amount: '×10', icon: 'laser' },
  { name: 'Homing missiles', amount: '×5', icon: 'missile' },
  { name: 'Cluster bomb', amount: '×3', icon: 'cluster' },
  { name: 'Repair', amount: '10 a second', icon: 'repair' },
  { name: 'Shield', amount: '+50', icon: 'shield' },
  { name: 'Upgrade ship', amount: '', key: '1' },
  { name: 'Repair base', amount: '+20% in 30 s', icon: 'baseRepair', part: 'base', key: 'Q' },
  { name: 'Base shield', amount: '+50% in 30 s', icon: 'baseShield', part: 'base', key: 'W' },
  { name: 'Heavy shots', amount: '×10', icon: 'heavy', part: 'starters' },
  { name: 'Homing missiles', amount: '×3', icon: 'missile', part: 'starters' },
  { name: 'Small shield', amount: '+20', icon: 'shield', part: 'starters' },
  { name: 'Better gun', amount: '', icon: 'gun', part: 'base', key: 'E' },
  { name: 'Drone defense', amount: '5 drones', icon: 'drones', part: 'base', key: 'R' },
];
/** The ships, from the first to the best, in the order of ShipClass in server/Game/Ship.cs. */
const SHIPS = [{ name: 'Scout', amount: '100 health' }, { name: 'Fighter', amount: '150 health' }, { name: 'Cruiser', amount: '200 health' }];
/** The guns of a base, in the order of GunClass in server/Game/BaseGun.cs. Every base starts with the first. */
export const GUNS = [
  { name: 'Basic gun', amount: '' },
  { name: 'Fast gun', amount: 'Faster, stronger' },
  { name: 'Heavy gun', amount: 'Aims better' },
  { name: 'Laser gun', amount: 'Rarely misses' },
];
/** Weapons are bought with the same key that chooses them, so the first item is on 2. The upgrade has 1, and Q, W, E and R are for the base. */
const FIRST_KEY = 2;
const keyOf = (item: number): string => ITEMS[item]!.key ?? (ITEMS[item]!.part ? '' : String(item + FIRST_KEY));
const MAX_SHIELD = 100;
/** As in server/Game/Weapon.cs. */
const MOST_MISSILES = 10;
const MISSILES = 3;
const HEALTH_PER_COIN = 4;
/** As in server/Game/Ship.cs. */
const REPAIR_PER_SECOND = 10;
export const SHIELD_PER_SECOND = 10;
const UPGRADE_SECONDS = 5;

/** How many homing missiles there is room for. */
const roomForMissiles = (own: ShipState): number => MOST_MISSILES - own.ammunition[MISSILES]!;

/** Coins that something costs now. You pay for the health that a repair gives back, or for as much as you can afford. */
export function priceOf(item: number, own: ShipState, prices: number[], home: BaseCondition | null = null): number {
  if (ITEMS[item]!.name === 'Better gun') return home?.gun.nextPrice ?? prices[item]!;
  // As many of the missing drones as we can afford, but at least one.
  if (ITEMS[item]!.name === 'Drone defense' && home?.drones.installed) return home.drones.price * newDrones(home.drones, own.coins);
  if (ITEMS[item]!.name === 'Upgrade ship') return own.upgradePrice ?? prices[item]!;
  if (ITEMS[item]!.name === 'Homing missiles') {
    // Only for those that fit.
    const pack = Number(ITEMS[item]!.amount.slice(1));
    const fit = Math.min(pack, roomForMissiles(own));
    return fit > 0 ? Math.ceil((prices[item]! * fit) / pack) : prices[item]!;
  }
  if (ITEMS[item]!.name !== 'Repair') return prices[item]!;
  return Math.max(prices[item]!, Math.min(own.coins, Math.ceil((own.maxHealth - own.health) / HEALTH_PER_COIN)));
}

const missing = ({ most, flying, waiting }: DronesState): number => most - flying.length - waiting;
/** How many we would buy now, once the base has the system for them. */
const newDrones = (drones: DronesState, coins: number): number => Math.max(1, Math.min(missing(drones), Math.floor(coins / drones.price)));

/** Why something can't be bought now, or null when it can. */
export function refusal(item: number, own: ShipState, price: number, home: BaseCondition | null = null): string | null {
  const { name, part } = ITEMS[item]!;
  if (part === 'starters' && !own.canBuyStarters) return 'Too late';
  if (part === 'base') {
    if (!home) return 'Too late';
    if (name === 'Base shield' && home.shield + home.shieldComing >= home.maxShield) return 'Full';
    if (name === 'Better gun' && home.gun.nextPrice === null) return 'Best gun';
    if (name === 'Drone defense' && home.drones.installed && missing(home.drones) <= 0) return home.drones.waiting > 0 ? `Next in ${Math.ceil(home.drones.nextIn)} s` : 'All flying';
    if (name === 'Repair base' && home.healing > 0) return 'Repairing';
    if (name === 'Repair base' && home.health >= home.maxHealth) return 'Not damaged';
  }
  if (name === 'Homing missiles' && roomForMissiles(own) <= 0) return 'Full';
  if (name === 'Upgrade ship' && own.upgrading > 0) return `Ready in ${Math.ceil(own.upgrading)} s`;
  if (name === 'Upgrade ship' && own.upgradePrice === null) return 'Best ship';
  if ((name === 'Shield' || name === 'Small shield') && own.shield + own.shieldComing >= MAX_SHIELD) return own.shieldComing > 0 ? `Ready in ${Math.ceil(own.shieldComing / SHIELD_PER_SECOND)} s` : 'Full';
  if (name === 'Repair' && own.repairing > 0) return `Ready in ${Math.ceil(own.repairing / REPAIR_PER_SECOND)} s`;
  if (name === 'Repair' && own.health >= own.maxHealth) return 'Not damaged';
  return own.coins < price ? 'Too few coins' : null;
}

/** Notices when the ship has come to its base and is slow enough to shop. */
export class Arrivals {
  private seen = false;

  /** True once for each visit to the base. */
  notice(own: Pick<ShipState, 'inBase' | 'canShop'>): boolean {
    if (!own.inBase) this.seen = false;
    if (!own.canShop || this.seen) return false;
    this.seen = true;
    return true;
  }
}

/** For this long after the shop has opened or closed by itself, a key may be meant for what was there before. In milliseconds. */
const SURPRISE_MS = 600;

export interface ShopActions { buy: (item: number) => void; refuse: () => void }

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
  private readonly upgrade: Tile;
  private readonly actions: ShopActions;
  private prices: number[] = [];
  private own: ShipState | null = null;
  /** Our base, while things for it are for sale. */
  private home: BaseCondition | null = null;
  private tab: Tab = 'ship';
  private readonly arrivals = new Arrivals();
  private shown = '';
  private painted = '';

  constructor(actions: ShopActions) {
    this.actions = actions;
    const add = (tab: Tab, key: string, item: { name: string; amount: string; icon?: IconName }, action: () => void): Tile => {
      const button = document.createElement('button');
      const [keyLabel, name, amount, price] = ['kbd', 'span', 'em', 'b'].map((tag) => document.createElement(tag)) as [HTMLElement, HTMLElement, HTMLElement, HTMLElement];
      const picture = item.icon ? null : document.createElement('canvas');
      if (picture) onRestored(picture, () => {});
      [keyLabel.textContent, name.textContent, amount.textContent] = [key, item.name, item.amount];
      button.type = 'button';
      button.append(keyLabel, picture ?? icon(item.icon!), name, amount, price);
      button.onclick = () => { button.blur(); action(); };
      this.parts.get(tab)!.querySelector('.tiles')!.append(button);
      return { button, key: keyLabel, name, amount, price, picture };
    };
    this.tiles = ITEMS.map((item, i) => add(item.part === 'starters' ? 'start' : item.part ?? 'ship', keyOf(i), item, () => this.choose(i)));
    this.upgrade = this.tiles[ITEMS.findIndex((item) => item.name === 'Upgrade ship')]!;
    this.upgrade.button.parentElement!.prepend(this.upgrade.button);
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
    return performance.now() - this.closedAt < SURPRISE_MS;
  }

  private openedItselfAt = -Infinity;
  get hasJustOpenedItself(): boolean {
    return this.isOpen && performance.now() - this.openedItselfAt < SURPRISE_MS;
  }

  /** Whether keys buy things. Not at once when the shop opens by itself, so that nobody buys something by changing weapon. */
  get takesKeys(): boolean {
    return this.isOpen && !this.hasJustOpenedItself;
  }

  /** A number, or Q, W, E or R, pressed while the shop is open. */
  press(key: string): void {
    this.choose(ITEMS.findIndex((_, i) => keyOf(i) === key));
  }

  /** opensItself says whether the shop opens when the ship comes to its base. When the player closes it, it stays closed until the next visit. */
  update(own: ShipState, home: BaseCondition | null, opensItself: boolean): void {
    this.own = own;
    this.home = home;
    if (!own.inBase) this.close();
    if (this.arrivals.notice(own) && opensItself && !this.isOpen) {
      this.open();
      this.openedItselfAt = performance.now();
    }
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
    this.actions.buy(item);
  }

  private show(): void {
    const own = this.own!;
    const content = JSON.stringify([timesRestored(), own.coins, own.ammunition[MISSILES], own.color, own.hero, own.shield, own.shieldComing, own.health, own.repairing, own.level, own.upgrading, own.canShop, own.canBuyStarters, own.canPickHero, usesLetters(), this.home && [this.home.shield + this.home.shieldComing >= this.home.maxShield, this.home.health < this.home.maxHealth, this.home.healing > 0, this.home.gun.level, this.home.drones.installed, this.home.drones.waiting, this.home.drones.flying.length, Math.ceil(this.home.drones.nextIn)]]);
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

    // The next step, or the best ship when we have that.
    const nextLevel = Math.min(own.level + 1, SHIPS.length - 1);
    const nextShip = SHIPS[nextLevel]!;
    [this.upgrade.name.textContent, this.upgrade.amount.textContent] = [own.upgradePrice === null ? nextShip.name : `Upgrade to ${nextShip.name}`, nextShip.amount];
    const looks = `${nextLevel} ${own.color} ${own.hero} ${timesRestored()}`;
    if (looks !== this.painted) {
      this.painted = looks;
      paintShip(this.upgrade.picture!, nextLevel, own.color, own.hero);
    }

    if (this.home) {
      // The next step, or the best gun when we have that.
      const gun = this.tiles[ITEMS.findIndex((item) => item.name === 'Better gun')]!;
      const next = GUNS[Math.min(this.home.gun.level, GUNS.length - 1)]!;
      [gun.name.textContent, gun.amount.textContent] = [next.name, next.amount];
      const tile = this.tiles[ITEMS.findIndex((item) => item.name === 'Drone defense')]!;
      const { drones } = this.home;
      if (drones.installed) {
        const count = newDrones(drones, own.coins);
        [tile.name.textContent, tile.amount.textContent] = missing(drones) > 0 ? [count === 1 ? 'New drone' : 'New drones', `+${count}`] : ['Drones', `${drones.flying.length} of ${drones.most}`];
      } else [tile.name.textContent, tile.amount.textContent] = ['Drone defense', `${drones.most} drones`];
    }
    // W is thrust for those who steer with letters.
    this.tiles[ITEMS.findIndex((item) => item.key === 'W')]!.key.textContent = usesLetters() ? '' : 'W';
    this.tiles.forEach(({ button, price }, i) => {
      const cost = priceOf(i, own, this.prices, this.home);
      const no = refusal(i, own, cost, this.home);
      const { name } = ITEMS[i]!;
      const tooDear = no === 'Too few coins';
      button.disabled = !own.canShop || no !== null;
      // The bar behind a repair, an upgrade or a shield shows how far it has come.
      const done = name === 'Repair' && own.repairing > 0 ? own.health / (own.health + own.repairing)
        : name === 'Upgrade ship' && own.upgrading > 0 ? 1 - own.upgrading / UPGRADE_SECONDS
        : name === 'Shield' && own.shieldComing > 0 ? own.shield / (own.shield + own.shieldComing) : null;
      button.classList.toggle('working', done !== null);
      button.style.setProperty('--done', `${100 * (done ?? 0)}%`);
      button.classList.toggle('flying', name === 'Upgrade ship' && own.upgradePrice === null);
      button.classList.toggle('dear', tooDear);
      button.title = no ?? '';
      const asPrice = no === null || tooDear;
      price.classList.toggle('coins', asPrice);
      price.textContent = asPrice ? String(cost) : no;
      if (asPrice) price.setAttribute('aria-label', cost === 1 ? '1 coin' : `${cost} coins`);
      else price.removeAttribute('aria-label');
    });
  }
}
