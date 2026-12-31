import { HEROES, portrait } from './heroes.ts';
import type { ShipState, TutorialState } from './protocol.ts';
import { usesTouch } from './touch-mode.ts';

/** The steps, in the order of TutorialStep in server/Game/World.Tutorial.cs. */
const [GOLD, STOP, SHOOT, SHOP, MISSILES, DANGER, MOTH, HEAL, HERO, SKILL, BASE, DONE] = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11] as const;
/** Whether the shop should open by itself at home. */
export const isShopping = (step: number): boolean => step === SHOP || step === HEAL;
/** From this step the other base is there. */
export const ENEMY_BASE = BASE;

const LANGUAGES = ['en', 'sv'] as const;
export type Language = (typeof LANGUAGES)[number];
const FLAGS: Record<Language, string> = { en: 'English', sv: 'Svenska' };
const STORAGE_KEY = 'asteroids.language';
const HOMING_MISSILE = 3;
/** After this long without getting on, the arrows grow. In milliseconds. */
const STUCK_MS = 10_000;
/** How long the page says that we were hit, and how long until it does so again. In milliseconds. */
const OUCH_MS = 2500;
const OUCH_APART_MS = 9000;

/** Short sentences that a child can have read out loud. Pairs are for thumbs and for keys. */
const WORDS = {
  en: {
    learn: 'Learn to play', skip: 'Skip', leave: 'Leave the tutorial',
    gold: ['Pull the ring to fly. Get the gold!', 'Fly with the arrow keys. Get the gold!'],
    stop: ['Good! You keep sliding. To stop, pull the ring the way the arrow points.', 'Good! You keep sliding. Stop with the down arrow.'],
    ouch: ['Ouch! You were hit and lost health.', 'Ouch! You were hit and lost health.'],
    lost: ['Your ship broke. You get a new one at home!', 'Your ship broke. You get a new one at home!'],
    shoot: ['Shoot the rock and take its gold!', 'Shoot the rock with space and take its gold!'],
    goHome: ['You can buy a weapon. Fly home!', 'You can buy a weapon. Fly home!'],
    openShop: ['Press the green button!', 'Press B to open the shop!'],
    slowDown: ['Stop here, in your base.', 'Stop here, in your base.'],
    buy: ['Buy the missiles!', 'Buy the missiles!'],
    goOut: ['Fly out of your base!', 'Fly out of your base!'],
    choose: ['Choose your missiles here!', 'Press 4 to choose your missiles!'],
    missiles: ['Fire! Missiles turn towards the rock.', 'Fire with space! Missiles turn towards the rock.'],
    danger: ['No shield now! Watch out, and shoot the rock.', 'No shield now! Watch out, and shoot the rock.'],
    moth: ['A space moth! Shoot it!', 'A space moth! Shoot it!'],
    damaged: ['Your ship is damaged. Fly home! You can always repair and shop there.', 'Your ship is damaged. Fly home! You can always repair and shop there.'],
    repair: ['Repair your ship!', 'Repair your ship!'],
    repairing: ['Good! Wait here while your ship is repaired.', 'Good! Wait here while your ship is repaired.'],
    hero: ['Choose a hero! Tap your face to switch any time.', 'Choose a hero with the arrows and space! Press H to switch any time.'],
    closer: ['Fly where the arrow points!', 'Fly where the arrow points!'],
    skill: ['Try your skill! Press the button.', 'Try your skill! Press R.'],
    skillUsed: ['Great! Try it again!', 'Great! Try it again!'],
    skills: ['Flies super fast', 'Gives shield', 'Pulls in gold', 'Throws rocks', 'Freezes monsters'],
    base: ['Last one: shoot the other base to win!', 'Last one: shoot the other base to win!'],
    done: 'You did it!', together: 'Play together', again: 'Learn again', start: 'Go to start',
  },
  sv: {
    learn: 'Lär dig spela', skip: 'Hoppa över', leave: 'Lämna övningen',
    gold: ['Dra i ringen för att flyga. Hämta guldet!', 'Flyg med piltangenterna. Hämta guldet!'],
    stop: ['Bra! Du glider vidare. Dra ringen dit pilen pekar för att stanna.', 'Bra! Du glider vidare. Stanna med nedåtpilen.'],
    ouch: ['Aj! Du blev träffad och förlorade liv.', 'Aj! Du blev träffad och förlorade liv.'],
    lost: ['Ditt skepp gick sönder. Du får ett nytt hemma!', 'Ditt skepp gick sönder. Du får ett nytt hemma!'],
    shoot: ['Skjut stenen och ta guldet!', 'Skjut stenen med mellanslag och ta guldet!'],
    goHome: ['Du kan köpa ett vapen. Flyg hem!', 'Du kan köpa ett vapen. Flyg hem!'],
    openShop: ['Tryck på den gröna knappen!', 'Tryck på B för att öppna affären!'],
    slowDown: ['Stanna här, i din bas.', 'Stanna här, i din bas.'],
    buy: ['Köp missilerna!', 'Köp missilerna!'],
    goOut: ['Flyg ut ur basen!', 'Flyg ut ur basen!'],
    choose: ['Välj dina missiler här!', 'Tryck på 4 för att välja missilerna!'],
    missiles: ['Skjut! Missilerna svänger mot stenen.', 'Skjut med mellanslag! Missilerna svänger mot stenen.'],
    danger: ['Skölden är borta! Akta dig, och skjut stenen.', 'Skölden är borta! Akta dig, och skjut stenen.'],
    moth: ['En rymdmal! Skjut den!', 'En rymdmal! Skjut den!'],
    damaged: ['Ditt skepp är skadat. Flyg hem! Där kan du alltid laga och handla.', 'Ditt skepp är skadat. Flyg hem! Där kan du alltid laga och handla.'],
    repair: ['Laga ditt skepp!', 'Laga ditt skepp!'],
    repairing: ['Bra! Vänta här medan skeppet lagas.', 'Bra! Vänta här medan skeppet lagas.'],
    hero: ['Välj en hjälte! Tryck på ditt ansikte när du vill byta.', 'Välj en hjälte med pilarna och mellanslag! Tryck på H när du vill byta.'],
    closer: ['Flyg dit pilen pekar!', 'Flyg dit pilen pekar!'],
    skill: ['Prova din specialkraft! Tryck på knappen.', 'Prova din specialkraft! Tryck på R.'],
    skillUsed: ['Toppen! Prova igen!', 'Toppen! Prova igen!'],
    skills: ['Flyger supersnabbt', 'Ger sköld', 'Drar till sig guld', 'Kastar stenar', 'Fryser monster'],
    base: ['Sist av allt: skjut den andra basen för att vinna!', 'Sist av allt: skjut den andra basen för att vinna!'],
    done: 'Du klarade det!', together: 'Spela tillsammans', again: 'Öva igen', start: 'Till startsidan',
  },
} satisfies Record<Language, Record<string, string | string[]>>;

type Advice = { [K in keyof typeof WORDS.en]: (typeof WORDS.en)[K] extends string[] ? Exclude<K, 'skills'> : never }[keyof typeof WORDS.en];

/** What to say now, and which control to point at. */
export function advise(step: number, own: Pick<ShipState, 'health' | 'inBase' | 'canShop' | 'weapon' | 'ammunition' | 'repairing' | 'skillReadyIn'>, shopIsOpen: boolean, pickerIsOpen: boolean, canUseSkill = false, triedSkill = false): { say: Advice; point: string } {
  const [stick, fire] = ['#stick', '#touch-fire'];
  if (own.health <= 0) return { say: 'lost', point: '' };
  if (step === GOLD) return { say: 'gold', point: stick };
  if (step === STOP) return { say: 'stop', point: stick };
  if (step === HERO) return { say: 'hero', point: '' };
  if (step === SHOP || step === HEAL) {
    if (own.repairing > 0) return { say: 'repairing', point: '' };
    if (!own.inBase) return { say: step === SHOP ? 'goHome' : 'damaged', point: stick };
    if (shopIsOpen) return { say: step === SHOP ? 'buy' : 'repair', point: '#shop-ship .tiles button.lesson' };
    return own.canShop ? { say: 'openShop', point: fire } : { say: 'slowDown', point: '' };
  }
  if (step === SKILL && own.skillReadyIn > 0) return { say: 'skillUsed', point: '' };
  if (own.inBase) return { say: 'goOut', point: stick };
  if (step === SKILL) return canUseSkill ? { say: triedSkill ? 'skillUsed' : 'skill', point: '#touch-skill' } : { say: 'closer', point: stick };
  if (step === MISSILES) {
    if (own.weapon !== HOMING_MISSILE && own.ammunition[HOMING_MISSILE]! > 0) return { say: 'choose', point: pickerIsOpen ? `#touch-weapons button:nth-child(${HOMING_MISSILE + 1})` : '#touch-weapon' };
    return { say: 'missiles', point: fire };
  }
  return { say: step === SHOOT ? 'shoot' : step === DANGER ? 'danger' : step === MOTH ? 'moth' : 'base', point: fire };
}

/** What a key does while the heroes to choose from are shown, or null when nothing. */
export function heroKey(code: string, marked: number): { hero: number; pick: boolean } | 'close' | null {
  const count = HEROES.length;
  if (code === 'ArrowLeft' || code === 'KeyA') return { hero: (marked + count - 1) % count, pick: false };
  if (code === 'ArrowRight' || code === 'KeyD') return { hero: (marked + 1) % count, pick: false };
  if (code === 'Space' || code === 'Enter' || code === 'NumpadEnter') return { hero: marked, pick: true };
  if (code === 'KeyH' || code === 'Escape') return 'close';
  const number = Number(/^(?:Digit|Numpad)([1-9])$/.exec(code)?.[1]);
  return number <= count ? { hero: number - 1, pick: true } : null;
}

export interface TutorialActions { hero: (hero: number) => void; /** The heroes to choose from came or went. */ opened: (isOpen: boolean) => void; skip: (step: number) => void; goOn: (choice: { tutorial: 1 } | { together: 1 }) => void; leave: () => void; hurt: () => void; /** Whether the player wants to hear anything. */ hasSound: () => boolean }

/** Tells a new player what to do, with few words and a lot of pointing. */
export class Tutorial {
  private readonly root = document.querySelector<HTMLElement>('#tutorial')!;
  private readonly graduate = document.querySelector<HTMLElement>('#graduate')!;
  private readonly heroes = document.querySelector<HTMLElement>('#lesson-heroes')!;
  private readonly picker = document.querySelector<HTMLElement>('#touch-weapons')!;
  private language: Language = localStorage.getItem(STORAGE_KEY) === 'sv' ? 'sv' : 'en';
  private step: number | null = null;
  private say: Advice = 'gold';
  private pointed: Element | null = null;
  private since = 0;
  private health = 0;
  private ouchAt = -Infinity;
  private spoken = '';
  private hero = -1;
  private isChoosing = false;
  private marked = 0;
  private hasChosen = false;
  private triedSkill = false;
  private readonly actions: TutorialActions;

  constructor(actions: TutorialActions) {
    this.actions = actions;
    // iPhones only let a page talk once it has done so during a tap.
    addEventListener('pointerup', () => {
      this.spoken = '';
      if (this.step === null) this.speak(' ');
      else this.translate();
    }, { once: true });
    const on = (id: string, action: () => void) => { document.querySelector<HTMLButtonElement>(id)!.onclick = action; };
    on('#tutorial-skip', () => { if (this.step !== null) actions.skip(this.step); });
    on('#tutorial-leave', actions.leave);
    on('#graduate-together', () => actions.goOn({ together: 1 }));
    on('#graduate-again', () => actions.goOn({ tutorial: 1 }));
    on('#graduate-leave', actions.leave);
    document.querySelector('#tutorial-dots')!.append(...Array.from({ length: DONE }, () => document.createElement('i')));
    for (const flags of document.querySelectorAll('.flags')) flags.append(...LANGUAGES.map((language) => {
      const button = document.createElement('button');
      button.type = 'button';
      button.className = `flag ${language}`;
      button.title = FLAGS[language];
      button.setAttribute('aria-label', FLAGS[language]);
      button.onclick = () => {
        this.language = language;
        localStorage.setItem(STORAGE_KEY, language);
        this.translate();
      };
      return button;
    }));
    this.heroes.append(...HEROES.map((hero, i) => {
      const button = document.createElement('button');
      button.type = 'button';
      button.append(portrait(i), hero.name, document.createElement('small'));
      button.onclick = () => {
        button.blur();
        this.pick(i);
      };
      return button;
    }));
    this.translate();
  }

  /** Whether the player hasn't got on for a while. */
  get isStuck(): boolean {
    return this.step !== null && performance.now() - this.since > STUCK_MS;
  }

  /** Whether the heroes to choose from cover the game. */
  get isOpen(): boolean {
    return !this.heroes.hidden;
  }

  private mark(hero: number): void {
    this.marked = hero;
    this.heroes.querySelectorAll('button').forEach((button, i) => button.classList.toggle('marked', i === hero));
  }

  private pick(hero: number): void {
    this.isChoosing = false;
    this.hasChosen = true;
    this.actions.hero(hero);
  }

  /** Chooses a hero with the keyboard. Returns whether the key was for that, and so for nothing else. */
  press(code: string): boolean {
    if (!this.isOpen) return false;
    const way = heroKey(code, this.marked);
    if (way === null) return code !== 'KeyM' && /^(Key[A-Z]|Arrow.*)$/.test(code);
    if (way === 'close') this.isChoosing = false;
    else if (way.pick) this.pick(way.hero);
    else this.mark(way.hero);
    return true;
  }

  /** Shows or hides the heroes to switch to. Returns false when this is no tutorial. */
  chooseHero(): boolean {
    if (this.step === null) return false;
    this.isChoosing = !this.isChoosing && this.step !== HERO && this.step !== DONE;
    return true;
  }

  /** Returns true when a new step has just begun. */
  update(state: TutorialState | null, own: ShipState, shopIsOpen: boolean, canUseSkill: boolean): boolean {
    if (!state) return false;
    const isNew = this.step !== null && this.step !== state.step;
    if (this.step !== state.step) {
      this.step = state.step;
      this.since = performance.now();
      const items = state.step === HEAL ? ['Repair'] : state.step <= SHOP ? ['Homing missiles'] : ['Homing missiles', 'Repair'];
      document.querySelectorAll('#shop-ship .tiles button').forEach((tile) => tile.classList.toggle('lesson', items.includes(tile.querySelector('span')!.textContent!)));
      this.triedSkill = false;
      if (state.step === DONE) this.isChoosing = false;
      document.querySelectorAll('#tutorial-dots i').forEach((dot, i) => dot.classList.toggle('done', i < state.step));
    }
    const isChoosing = this.isChoosing || state.step === HERO;
    if (isChoosing === this.heroes.hidden) {
      this.heroes.hidden = !isChoosing;
      document.body.classList.toggle('choosing', isChoosing);
      this.mark(own.hero);
      this.actions.opened(isChoosing);
    }
    document.body.classList.toggle('skilled', this.hasChosen || state.step >= SKILL);
    const isSwitched = this.hero !== own.hero;
    if (isSwitched) {
      this.hero = own.hero;
      this.triedSkill = false;
      this.heroes.querySelectorAll('button').forEach((button, i) => button.setAttribute('aria-pressed', String(i === own.hero)));
    }
    this.triedSkill ||= own.skillReadyIn > 0;
    this.root.hidden = state.step === DONE;
    this.graduate.hidden = state.step !== DONE;
    const now = performance.now();
    if (!isNew && !isSwitched && state.step !== HEAL && own.health < this.health) {
      this.actions.hurt();
      document.body.classList.remove('hurt');
      void document.body.offsetWidth; // Starts the red flash again.
      document.body.classList.add('hurt');
      if (now - this.ouchAt > OUCH_APART_MS) this.ouchAt = now;
    }
    this.health = own.health;
    const advice = state.step === DONE ? { say: this.say, point: '' } : isChoosing ? { say: 'hero' as const, point: '' } : advise(state.step, own, shopIsOpen, !this.picker.hidden, canUseSkill, this.triedSkill);
    const point = advice.point;
    const say = advice.say !== 'lost' && state.step !== DONE && now - this.ouchAt < OUCH_MS ? 'ouch' : advice.say;
    const target = point && (usesTouch() || shopIsOpen) ? document.querySelector(point) : null;
    if (say !== this.say || target !== this.pointed) {
      this.pointed?.classList.remove('point');
      target?.classList.add('point');
      this.pointed = target;
      this.since = performance.now();
    }
    this.say = say;
    this.pointed?.classList.toggle('stuck', this.isStuck);
    this.translate();
    return isNew;
  }

  hide(): void {
    this.root.hidden = this.graduate.hidden = this.heroes.hidden = true;
    this.pointed?.classList.remove('point', 'stuck');
    this.pointed = null;
    this.step = null;
    this.hero = -1;
    this.isChoosing = this.hasChosen = false;
    this.spoken = '';
    this.ouchAt = -Infinity;
    document.body.classList.remove('hurt', 'choosing', 'skilled');
    window.speechSynthesis?.cancel();
  }

  /** Which way to pull to stop, from the way that the ship slides, or null when there is nothing to stop. */
  wayToStop(vx: number, vy: number): { x: number; y: number } | null {
    const speed = Math.hypot(vx, vy);
    return this.step === STOP && usesTouch() && speed > 50 ? { x: -vx / speed, y: -vy / speed } : null;
  }

  /** Reads a sentence out loud, for those who can't read yet. */
  private speak(text: string): void {
    const speech = window.speechSynthesis;
    if (!speech || !this.actions.hasSound()) return;
    const voices = speech.getVoices();
    const voice = voices.find((v) => v.lang.toLowerCase().startsWith(this.language));
    if (voices.length > 0 && !voice) return; // Another language would read it as nonsense.
    speech.cancel();
    const words = new SpeechSynthesisUtterance(text);
    words.lang = this.language === 'sv' ? 'sv-SE' : 'en-GB';
    if (voice) words.voice = voice;
    speech.speak(words);
  }

  private translate(): void {
    const words = WORDS[this.language];
    const text = this.step === DONE ? words.done : words[this.say][usesTouch() ? 0 : 1]!;
    if (this.step !== null && this.spoken !== text) {
      this.spoken = text;
      this.speak(text);
    }
    const texts: [string, string][] = [
      ['#learn-button', words.learn], ['#tutorial-skip', words.skip], ['#tutorial-text', words[this.say][usesTouch() ? 0 : 1]!],
      ['#graduate-title', words.done], ['#graduate-together', words.together], ['#graduate-again', words.again], ['#graduate-leave', words.start],
    ];
    for (const [id, text] of texts) {
      const element = document.querySelector<HTMLElement>(id)!;
      if (element.textContent !== text) element.textContent = text;
      element.lang = this.language;
    }
    this.heroes.querySelectorAll('small').forEach((small, i) => { small.textContent = words.skills[i]!; });
    document.querySelector('#tutorial-leave')!.setAttribute('aria-label', words.leave);
    for (const language of LANGUAGES) document.querySelectorAll(`.flag.${language}`).forEach((flag) => flag.setAttribute('aria-pressed', String(language === this.language)));
  }
}
