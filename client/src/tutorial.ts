import type { ShipState, TutorialState } from './protocol.ts';
import { usesTouch } from './touch-mode.ts';

/** The steps, in the order of TutorialStep in server/Game/World.Tutorial.cs. */
const [GOLD, STOP, SHOOT, SHOP, MISSILES, DANGER, MOTH, BASE, DONE] = [0, 1, 2, 3, 4, 5, 6, 7, 8] as const;
export const SHOPPING = SHOP;
/** From this step the other base is there. */
export const ENEMY_BASE = BASE;

const LANGUAGES = ['en', 'sv'] as const;
export type Language = (typeof LANGUAGES)[number];
const FLAGS: Record<Language, string> = { en: 'English', sv: 'Svenska' };
const STORAGE_KEY = 'asteroids.language';
const HOMING_MISSILE = 3;
/** After this long without getting on, the arrows grow. In milliseconds. */
const STUCK_MS = 10_000;

/** Short sentences that a child can have read out loud. Pairs are for thumbs and for keys. */
const WORDS = {
  en: {
    learn: 'Learn to play', skip: 'Skip', leave: 'Leave the tutorial',
    gold: ['Pull the ring to fly. Get the gold!', 'Fly with the arrow keys. Get the gold!'],
    stop: ['Good! Now stop. Pull the other way.', 'Good! Now stop with the down arrow.'],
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
    base: ['Last one: shoot the other base to win!', 'Last one: shoot the other base to win!'],
    done: 'You did it!', together: 'Play together', again: 'Learn again', start: 'Go to start',
  },
  sv: {
    learn: 'Lär dig spela', skip: 'Hoppa över', leave: 'Lämna övningen',
    gold: ['Dra i ringen för att flyga. Hämta guldet!', 'Flyg med piltangenterna. Hämta guldet!'],
    stop: ['Bra! Stanna nu. Dra åt andra hållet.', 'Bra! Stanna nu med nedåtpilen.'],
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
    base: ['Sist av allt: skjut den andra basen för att vinna!', 'Sist av allt: skjut den andra basen för att vinna!'],
    done: 'Du klarade det!', together: 'Spela tillsammans', again: 'Öva igen', start: 'Till startsidan',
  },
} satisfies Record<Language, Record<string, string | string[]>>;

type Advice = { [K in keyof typeof WORDS.en]: (typeof WORDS.en)[K] extends string[] ? K : never }[keyof typeof WORDS.en];

/** What to say now, and which control to point at. */
export function advise(step: number, own: Pick<ShipState, 'inBase' | 'canShop' | 'weapon' | 'ammunition'>, shopIsOpen: boolean, pickerIsOpen: boolean): { say: Advice; point: string } {
  const [stick, fire] = ['#stick', '#touch-fire'];
  if (step === GOLD) return { say: 'gold', point: stick };
  if (step === STOP) return { say: 'stop', point: stick };
  if (step === SHOP) {
    if (!own.inBase) return { say: 'goHome', point: stick };
    if (shopIsOpen) return { say: 'buy', point: '#shop-ship .tiles button.lesson' };
    return own.canShop ? { say: 'openShop', point: fire } : { say: 'slowDown', point: '' };
  }
  if (own.inBase) return { say: 'goOut', point: stick };
  if (step === MISSILES) {
    if (own.weapon !== HOMING_MISSILE && own.ammunition[HOMING_MISSILE]! > 0) return { say: 'choose', point: pickerIsOpen ? `#touch-weapons button:nth-child(${HOMING_MISSILE + 1})` : '#touch-weapon' };
    return { say: 'missiles', point: fire };
  }
  return { say: step === SHOOT ? 'shoot' : step === DANGER ? 'danger' : step === MOTH ? 'moth' : 'base', point: fire };
}

export interface TutorialActions { skip: (step: number) => void; goOn: (choice: { tutorial: 1 } | { together: 1 }) => void; leave: () => void }

/** Tells a new player what to do, with few words and a lot of pointing. */
export class Tutorial {
  private readonly root = document.querySelector<HTMLElement>('#tutorial')!;
  private readonly graduate = document.querySelector<HTMLElement>('#graduate')!;
  private readonly picker = document.querySelector<HTMLElement>('#touch-weapons')!;
  private language: Language = localStorage.getItem(STORAGE_KEY) === 'sv' ? 'sv' : 'en';
  private step: number | null = null;
  private say: Advice = 'gold';
  private pointed: Element | null = null;
  private since = 0;

  constructor(actions: TutorialActions) {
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
    document.querySelectorAll('#shop-ship .tiles button').forEach((tile) => tile.classList.toggle('lesson', tile.querySelector('span')?.textContent === 'Homing missiles'));
    this.translate();
  }

  /** Whether the player hasn't got on for a while. */
  get isStuck(): boolean {
    return this.step !== null && performance.now() - this.since > STUCK_MS;
  }

  /** Returns true when a new step has just begun. */
  update(state: TutorialState | null, own: ShipState, shopIsOpen: boolean): boolean {
    if (!state) return false;
    const isNew = this.step !== null && this.step !== state.step;
    if (this.step !== state.step) {
      this.step = state.step;
      this.since = performance.now();
      document.querySelectorAll('#tutorial-dots i').forEach((dot, i) => dot.classList.toggle('done', i < state.step));
    }
    this.root.hidden = state.step === DONE;
    this.graduate.hidden = state.step !== DONE;
    const { say, point } = state.step === DONE ? { say: this.say, point: '' } : advise(state.step, own, shopIsOpen, !this.picker.hidden);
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
    this.root.hidden = this.graduate.hidden = true;
    this.pointed?.classList.remove('point', 'stuck');
    this.pointed = null;
    this.step = null;
  }

  private translate(): void {
    const words = WORDS[this.language];
    const texts: [string, string][] = [
      ['#learn-button', words.learn], ['#tutorial-skip', words.skip], ['#tutorial-text', words[this.say][usesTouch() ? 0 : 1]!],
      ['#graduate-title', words.done], ['#graduate-together', words.together], ['#graduate-again', words.again], ['#graduate-leave', words.start],
    ];
    for (const [id, text] of texts) {
      const element = document.querySelector<HTMLElement>(id)!;
      if (element.textContent !== text) element.textContent = text;
      element.lang = this.language;
    }
    document.querySelector('#tutorial-leave')!.setAttribute('aria-label', words.leave);
    for (const language of LANGUAGES) document.querySelectorAll(`.flag.${language}`).forEach((flag) => flag.setAttribute('aria-pressed', String(language === this.language)));
  }
}
