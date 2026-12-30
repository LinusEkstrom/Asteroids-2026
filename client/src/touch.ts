import { BIG_SKILL_LEVEL, HEROES, pauseOf, portrait } from './heroes.ts';
import { icon, SKILL_ICONS, WEAPON_ICONS } from './icons.ts';
import { SAVED_KINDS, type SavedKind, WEAPONS } from './panel.ts';
import type { BaseCondition, Input, ShipState } from './protocol.ts';

/** Pixels that the joystick can be pulled out. */
const REACH = 50;
/** Shares of that. A thumb that rests in the middle does nothing, and a little further out the ship only turns. */
const REST = 0.15;
const TURN = 0.4;
const FULL = 0.95;
/** The least that a thrusting ship asks for, as a share of its top speed. */
const SLOWEST = 0.25;
const MAX_SHIELD = 100;
/** A thumb moves all the time, so tell the server at most this often. In milliseconds. */
const SEND_MS = 50;

type Stick = Pick<Input, 'thrust' | 'aim' | 'push'>;
const LOOSE: Stick = { thrust: false };

/** What a joystick asks for when it is pulled this many pixels to the right and down. Rounded, so that a shaking thumb changes nothing. */
export function stickAt(x: number, y: number): Stick {
  const out = Math.min(1, Math.hypot(x, y) / REACH);
  if (out < REST) return LOOSE;
  const aim = Math.round(Math.atan2(y, x) * 50) / 50;
  if (out < TURN) return { thrust: false, aim };
  const push = SLOWEST + ((1 - SLOWEST) * (out - TURN)) / (FULL - TURN);
  return { thrust: true, aim, push: Math.min(1, Math.round(push * 20) / 20) };
}

export interface TouchActions {
  steer: (input: Stick & { fire: boolean }) => void;
  weapon: (weapon: number) => void;
  use: (kind: SavedKind) => void;
  skill: (big: boolean) => void;
  shop: () => void;
  stats: () => void;
}

/** The joystick and buttons for thumbs. They show only when the player uses the screen. */
export class TouchControls {
  private readonly root = document.querySelector<HTMLElement>('#touch')!;
  private readonly ring = document.querySelector<HTMLElement>('#stick')!;
  private readonly knob = document.querySelector<HTMLElement>('#stick i')!;
  private readonly fireButton = document.querySelector<HTMLButtonElement>('#touch-fire')!;
  private readonly weaponButton = document.querySelector<HTMLButtonElement>('#touch-weapon')!;
  private readonly picker = document.querySelector<HTMLElement>('#touch-weapons')!;
  private readonly choices: { button: HTMLButtonElement; left: HTMLElement }[];
  private readonly saved: Record<SavedKind, { button: HTMLButtonElement; count: HTMLElement }>;
  private readonly skills: { button: HTMLButtonElement; label: HTMLElement }[];
  private readonly strip = document.querySelector<HTMLElement>('#strip')!;
  private readonly steer: TouchActions['steer'];
  private stick: Stick = LOOSE;
  private fire = false;
  private sent = JSON.stringify({ ...LOOSE, fire: false });
  private sentAt = -Infinity;
  private timer = 0;
  private inBase = false;
  private shown = '';

  constructor(actions: TouchActions) {
    this.steer = actions.steer;
    this.listenToStick();

    const holdFire = (e: PointerEvent) => {
      e.preventDefault();
      if (this.inBase) return actions.shop();
      this.fireButton.setPointerCapture(e.pointerId);
      this.fire = true;
      this.send();
    };
    const stopFire = () => { this.fire = false; this.send(); };
    this.fireButton.onpointerdown = holdFire;
    this.fireButton.onpointerup = this.fireButton.onpointercancel = this.fireButton.onlostpointercapture = stopFire;

    this.fireButton.addEventListener('click', (e) => { if (e.detail === 0 && this.inBase) actions.shop(); });

    this.weaponButton.append(...parts('span', 'b'));
    press(this.weaponButton, () => { this.picker.hidden = !this.picker.hidden; });
    this.choices = WEAPONS.map((name, i) => {
      const button = document.createElement('button');
      const left = document.createElement('b');
      button.type = 'button';
      button.append(icon(WEAPON_ICONS[i]!), name, left);
      press(button, () => { this.picker.hidden = true; actions.weapon(i); });
      this.picker.append(button);
      return { button, left };
    });
    const savedButton = (kind: SavedKind) => {
      const button = document.querySelector<HTMLButtonElement>(`#touch-${kind}`)!;
      const count = document.createElement('b');
      button.append(icon(kind === 'health' ? 'repair' : 'shield'), count);
      press(button, () => actions.use(kind));
      return { button, count };
    };
    this.saved = { health: savedButton('health'), shield: savedButton('shield') };
    this.skills = [false, true].map((big) => {
      const button = document.querySelector<HTMLButtonElement>(big ? '#touch-big' : '#touch-skill')!;
      const label = document.createElement('span');
      button.append(label);
      press(button, () => actions.skill(big));
      return { button, label };
    });
    press(this.strip, actions.stats);
    // Holding a finger still would open a menu.
    this.root.addEventListener('contextmenu', (e) => e.preventDefault());
    addEventListener('blur', () => this.letGo());
  }

  /** Forgets every finger, as when the game ends. */
  letGo(): void {
    this.stick = LOOSE;
    this.fire = false;
    this.showStick(null);
    this.send();
  }

  update(own: ShipState, home: BaseCondition, shopIsOpen: boolean): void {
    const { hero, heroLevel, health, maxHealth, shield, coins, weapon, ammunition, savedHealth, savedShield, skillReadyIn, bigReadyIn, inBase, repairing } = own;
    const content = JSON.stringify([hero, heroLevel, Math.ceil(health), maxHealth, Math.ceil(shield), coins, weapon, ammunition, savedHealth, savedShield, Math.ceil(skillReadyIn * 5), Math.ceil(bigReadyIn * 5), inBase, repairing > 0, Math.ceil(home.health), Math.ceil(home.shield), shopIsOpen]);
    if (content === this.shown) return;
    this.shown = content;
    this.inBase = inBase && health > 0;
    if (this.inBase && this.fire) { this.fire = false; this.send(); }
    if (shopIsOpen) this.picker.hidden = true;
    this.root.classList.toggle('shopping', shopIsOpen);
    this.root.classList.toggle('at-home', this.inBase);

    const [name, label] = !this.inBase ? ['fire', ''] as const : shopIsOpen ? ['close', 'Close'] as const : ['shop', 'Shop'] as const;
    if (this.fireButton.dataset.shows !== name) {
      this.fireButton.dataset.shows = name;
      this.fireButton.setAttribute('aria-label', label || 'Fire');
      this.fireButton.replaceChildren(icon(name), label);
    }

    const amount = (i: number) => (i === 0 ? '∞' : String(ammunition[i]));
    const [text, left] = [...this.weaponButton.children] as [HTMLElement, HTMLElement];
    if (this.weaponButton.dataset.weapon !== String(weapon)) {
      this.weaponButton.dataset.weapon = String(weapon);
      this.weaponButton.setAttribute('aria-label', `${WEAPONS[weapon]}. Change weapon`);
      text.replaceChildren(icon(WEAPON_ICONS[weapon]!), WEAPONS[weapon]!.replace(' gun', '').replace(' shots', '').replace(' bomb', '').replace('Homing missiles', 'Missiles'));
    }
    left.textContent = amount(weapon);
    this.choices.forEach((choice, i) => {
      choice.left.textContent = amount(i);
      choice.button.disabled = i > 0 && ammunition[i] === 0;
      choice.button.setAttribute('aria-pressed', String(i === weapon));
    });
    for (const [kind, list] of [['health', savedHealth], ['shield', savedShield]] as const) {
      this.saved[kind].count.textContent = String(list.length);
      this.saved[kind].button.classList.toggle('none', list.length === 0);
      this.saved[kind].button.setAttribute('aria-label', `Use saved ${SAVED_KINDS[kind].name.toLowerCase()}: ${list.join(', ') || 'none'}`);
    }
    this.skills.forEach(({ button, label }, i) => {
      const skill = HEROES[hero]![i === 0 ? 'skill' : 'big'];
      const readyIn = i === 0 ? skillReadyIn : bigReadyIn;
      const learned = i === 0 || heroLevel >= BIG_SKILL_LEVEL;
      const ready = learned && readyIn <= 0;
      label.textContent = !learned ? `Lv ${BIG_SKILL_LEVEL}` : ready ? skill.name : String(Math.ceil(readyIn));
      button.setAttribute('aria-label', `${skill.name}, ${!learned ? `from level ${BIG_SKILL_LEVEL}` : ready ? 'ready' : `ready in ${Math.ceil(readyIn)}`}`);
      button.classList.toggle('ready', ready);
      button.classList.toggle('none', !learned);
      button.style.setProperty('--done', `${learned && !ready ? 100 * (1 - Math.min(1, readyIn / pauseOf(skill, own))) : 0}%`);
    });

    if (this.strip.dataset.hero !== String(hero)) {
      this.strip.dataset.hero = String(hero);
      this.skills.forEach(({ button, label }, i) => button.replaceChildren(icon(SKILL_ICONS[hero]![i]!), label));
      document.querySelector('#strip-face')!.replaceChildren(portrait(hero));
    }
    document.querySelector('#strip-level')!.textContent = `Lv ${heroLevel}`;
    fillBar('#strip-health', health / maxHealth, `${Math.ceil(health)} / ${Math.ceil(maxHealth)}`);
    fillBar('#strip-shield', shield / MAX_SHIELD, `Shield ${Math.ceil(shield)}`);
    document.querySelector('#strip-coins')!.textContent = `${coins} ${coins === 1 ? 'coin' : 'coins'}`;
    document.querySelector('#strip-base')!.textContent = `Base ${Math.ceil((100 * home.health) / home.maxHealth)}%`;
  }

  /** The joystick starts where the thumb lands. */
  private listenToStick(): void {
    const zone = document.querySelector<HTMLElement>('#stick-zone')!;
    let finger: number | null = null;
    let from = { x: 0, y: 0 };
    zone.onpointerdown = (e) => {
      e.preventDefault();
      if (finger !== null) return;
      finger = e.pointerId;
      zone.setPointerCapture(finger);
      this.picker.hidden = true;
      // A thumb on the ring as it is drawn uses its middle, and elsewhere the ring moves there.
      this.showStick(null);
      const ring = this.ring.getBoundingClientRect();
      const middle = { x: ring.left + ring.width / 2, y: ring.top + ring.height / 2 };
      from = Math.hypot(e.clientX - middle.x, e.clientY - middle.y) < ring.width / 2 ? middle : { x: e.clientX, y: e.clientY };
      this.ring.style.translate = `${from.x - middle.x}px ${from.y - middle.y}px`;
      move(e);
    };
    const move = (e: PointerEvent) => {
      const [x, y] = [e.clientX - from.x, e.clientY - from.y];
      this.stick = stickAt(x, y);
      this.showStick({ x, y });
      this.send();
    };
    zone.onpointermove = (e) => { if (e.pointerId === finger) move(e); };
    zone.onpointerup = zone.onpointercancel = zone.onlostpointercapture = (e) => {
      if (e.pointerId !== finger) return;
      finger = null;
      this.stick = LOOSE;
      this.showStick(null);
      this.send();
    };
  }

  private showStick(at: { x: number; y: number } | null): void {
    if (!at) this.ring.style.translate = '';
    const far = at ? Math.min(1, REACH / Math.max(1, Math.hypot(at.x, at.y))) : 0;
    this.knob.style.translate = at ? `${at.x * far}px ${at.y * far}px` : '';
    this.ring.classList.toggle('held', at !== null);
  }

  /** Tells what the thumbs do when it has changed. Letting go and firing never wait. */
  private send(): void {
    const input = { ...this.stick, fire: this.fire };
    const text = JSON.stringify(input);
    clearTimeout(this.timer);
    if (text === this.sent) return;
    const before = JSON.parse(this.sent) as typeof input;
    const wait = this.sentAt + SEND_MS - performance.now();
    if (wait > 0 && before.fire === input.fire && before.thrust === input.thrust && (before.aim === undefined) === (input.aim === undefined)) {
      this.timer = window.setTimeout(() => this.send(), wait);
      return;
    }
    this.sent = text;
    this.sentAt = performance.now();
    this.steer(input);
  }
}

/** Browsers only report clicks of the first finger, and one is on the joystick most of the time. So act when a finger lands. */
function press(button: HTMLElement, action: () => void): void {
  button.addEventListener('pointerdown', (e) => { e.preventDefault(); action(); });
  // For screen readers and keyboards, whose clicks come without a finger.
  button.addEventListener('click', (e) => { if (e.detail === 0) action(); });
}

function parts(...tags: string[]): HTMLElement[] {
  return tags.map((tag) => document.createElement(tag));
}

function fillBar(bar: string, share: number, text: string): void {
  const root = document.querySelector<HTMLElement>(bar)!;
  (root.firstElementChild as HTMLElement).style.width = `${100 * Math.min(1, share)}%`;
  root.lastElementChild!.textContent = text;
  root.classList.toggle('low', share <= 0.3);
}
