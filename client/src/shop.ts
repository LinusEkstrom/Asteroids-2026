import type { ShipState } from './protocol.ts';

/** In the order of ShopItem in server/Game/Shop.cs. level is set for ships. */
export const ITEMS: { name: string; what: string; level?: number }[] = [
  { name: 'Heavy shots', what: '40 shots' },
  { name: 'Short laser', what: '15 beams' },
  { name: 'Long laser', what: '10 beams' },
  { name: 'Cluster bomb', what: '3 bombs' },
  { name: 'Shield', what: '+50 shield' },
  { name: 'Repair', what: '4 health per coin' },
  { name: 'Fighter', what: '150 health', level: 1 },
  { name: 'Cruiser', what: '200 health', level: 2 },
];
/** Weapons are bought with the same key that chooses them, so the first item is on 2. */
const FIRST_KEY = 2;
const MAX_SHIELD = 100;
const HEALTH_PER_COIN = 4;

/** Coins that something costs now. You pay for the health that a repair gives back, or for as much as you can afford. */
export function priceOf(item: number, own: ShipState, prices: number[]): number {
  if (ITEMS[item]!.name !== 'Repair') return prices[item]!;
  return Math.max(prices[item]!, Math.min(own.coins, Math.ceil((own.maxHealth - own.health) / HEALTH_PER_COIN)));
}

/** Why something can't be bought now, or null when it can. */
export function refusal(item: number, own: ShipState, price: number): string | null {
  const { name, level } = ITEMS[item]!;
  if (level !== undefined && own.owned.includes(level)) return own.level === level ? 'Flying it' : null;
  if (name === 'Shield' && own.shield >= MAX_SHIELD) return 'Full';
  if (name === 'Repair' && own.health >= own.maxHealth) return 'Not damaged';
  return own.coins < price ? 'Too few coins' : null;
}

export interface ShopActions { buy: (item: number) => void; change: (level: number) => void; refuse: () => void }

/** The list of things to buy, which only opens in your own base. */
export class Shop {
  private readonly root = document.querySelector<HTMLElement>('#shop')!;
  private readonly coins = document.querySelector<HTMLElement>('#shop-coins')!;
  private readonly rows: { button: HTMLButtonElement; price: HTMLElement }[];
  private readonly scout: HTMLButtonElement;
  private readonly actions: ShopActions;
  private prices: number[] = [];
  private own: ShipState | null = null;
  private shown = '';

  constructor(actions: ShopActions) {
    this.actions = actions;
    const list = document.querySelector('#shop-items')!;
    const add = (key: string, name: string, what: string, action: () => void) => {
      const button = document.createElement('button');
      const parts = [key, name, what, ''].map((text, i) => {
        const part = document.createElement(['kbd', 'span', 'small', 'b'][i]!);
        part.textContent = text;
        return part;
      });
      button.type = 'button';
      button.append(...parts);
      button.onclick = () => { button.blur(); action(); };
      list.append(button);
      return { button, price: parts[3]! };
    };
    this.rows = ITEMS.map(({ name, what }, i) => add(String(i + FIRST_KEY), name, what, () => this.choose(i)));
    const scout = add('1', 'Scout', '100 health', () => this.actions.change(0));
    scout.price.textContent = 'Yours';
    this.scout = scout.button;
    list.prepend(this.scout);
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

  close(): void {
    this.root.hidden = true;
  }

  /** A number key pressed while the shop is open. */
  press(number: number): void {
    if (number === 1) this.actions.change(0);
    else this.choose(number - FIRST_KEY);
  }

  update(own: ShipState): void {
    this.own = own;
    if (!own.inBase) this.close();
    if (this.isOpen) this.show();
  }

  private choose(item: number): void {
    const { own } = this;
    if (!own || !ITEMS[item]) return;
    if (refusal(item, own, priceOf(item, own, this.prices)) !== null) return this.actions.refuse();
    const { level } = ITEMS[item]!;
    if (level !== undefined && own.owned.includes(level)) this.actions.change(level);
    else this.actions.buy(item);
  }

  private show(): void {
    const own = this.own!;
    const content = JSON.stringify([own.coins, own.shield, own.health, own.level, own.owned, own.canShop]);
    if (content === this.shown) return;
    this.shown = content;
    this.coins.textContent = own.canShop ? `You have ${own.coins} coins` : 'Slow down to buy';
    this.scout.disabled = !own.canShop || own.level === 0;
    this.scout.querySelector('b')!.textContent = own.level === 0 ? 'Flying it' : 'Yours';
    this.rows.forEach(({ button, price }, i) => {
      const cost = priceOf(i, own, this.prices);
      const no = refusal(i, own, cost);
      const { level } = ITEMS[i]!;
      const owned = level !== undefined && own.owned.includes(level);
      button.disabled = !own.canShop || no !== null;
      button.title = no ?? '';
      price.textContent = owned ? (no ?? 'Yours') : no && no !== 'Too few coins' ? no : cost === 1 ? '1 coin' : `${cost} coins`;
    });
  }
}
