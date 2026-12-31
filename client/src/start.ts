import { KEYS, remember } from './account.ts';
import { HelpPicker, mostHelpFor } from './help.ts';
import type { GameSummary } from './protocol.ts';
import { changeSettings, DIFFICULTIES, savedName, savedSettings, saveName } from './settings.ts';
import { showStartScores } from './owner.ts';
import { Space } from './space.ts';
import { viewFor } from './view.ts';
import { usesTouch } from './touch-mode.ts';

/** size goes from 0, small, to 2, and computers from 0, none, and 1, easy, to 3. */
export interface NewGame { size: number; teamSize: number; computers: number; /** 1 lets anyone find the game, and 0 only those with the link. */ listed: number }
/** A new game, the code of one to join, or any game that waits for players. */
export type Choice = NewGame | string | (NewGame & { find: 1 }) | { tutorial: 1 } | /** An open easy game, for those who have finished the tutorial. */ { together: 1 };

export const SIZES = ['Small', 'Medium', 'Large'];
const STORAGE_KEY = KEYS.newGame;
const MAX_TEAM = 4;
const REFRESH_MS = 1000;
/** A page that nobody looks at or touches for this long stops asking, so that a server that sleeps when it isn't needed can do so. */
const REST_AFTER_MS = 10 * 60 * 1000;

/** Two easy ships in each team and only for those with the link, unless you chose something else last time. */
export function readChoice(saved: string | null): NewGame {
  const choice: NewGame = { size: 0, teamSize: 2, computers: 1, listed: 0 };
  try {
    const old = JSON.parse(saved ?? '{}');
    for (const [key, least, most] of [['size', 0, 2], ['teamSize', 1, MAX_TEAM], ['computers', 0, 3], ['listed', 0, 1]] as const) {
      if (Number.isInteger(old[key]) && old[key] >= least && old[key] <= most) choice[key] = old[key];
    }
  } catch { /* Nonsense was saved, so use the usual choice. */ }
  return choice;
}

export function titleOf(game: Pick<GameSummary, 'host' | 'code'>): string {
  return game.host ? `${game.host}'s game` : `Game ${game.code}`;
}

/** The texts for a game in the list. */
export function describeGame(game: GameSummary): { title: string; details: string; action: string } {
  const team = game.maxPlayers / 2;
  return {
    title: titleOf(game),
    details: [`${SIZES[game.size]} world`, `${team} against ${team}`, game.computers === null ? 'no computer ships' : `${DIFFICULTIES[game.computers]!.toLowerCase()} computer ships`,
      `${game.players} of ${game.maxPlayers} players`].join(' · '),
    action: game.players >= game.maxPlayers ? 'Full' : game.startsIn === null ? 'Join, already started' : `Join, starts in ${game.startsIn}`,
  };
}

/** What you see first: your name, the games to join, and a new game. */
export class StartScreen {
  private readonly root = document.querySelector<HTMLElement>('#start')!;
  private readonly name = document.querySelector<HTMLInputElement>('#start-name')!;
  private readonly games = document.querySelector<HTMLElement>('#games')!;
  private readonly choice = readChoice(localStorage.getItem(STORAGE_KEY));
  private readonly choose: (choice: Choice) => void;
  private readonly space = new Space({ width: 3200, height: 1800 });
  private timer = 0;
  private shown: string | null = null;

  /** @param choose Gets what to play. */
  constructor(choose: (choice: Choice) => void) {
    this.choose = choose;
    const updates = [this.addChoices('#start-size', SIZES, 'size'), 
      this.addChoices('#start-team', ['1', '2', '3', '4'], 'teamSize', 1), this.addChoices('#start-computers', ['None', ...DIFFICULTIES], 'computers'), this.addChoices('#start-listed', ['With the link', 'Anyone'], 'listed')];
    const help = new HelpPicker('#start-help', (wanted) => {
      changeSettings({ help: wanted });
      this.update();
    });
    this.update = () => {
      for (const update of updates) update();
      help.show(savedSettings().help, mostHelpFor(this.choice.computers));
    };
    this.update();
    document.querySelector<HTMLFormElement>('#start-form')!.onsubmit = (e) => {
      e.preventDefault();
      localStorage.setItem(STORAGE_KEY, JSON.stringify(this.choice));
      remember({ newGame: { ...this.choice } });
      this.leave({ ...this.choice });
    };
    this.name.onchange = () => saveName(this.name.value.trim()); // Logging in leaves the page before a game starts.
    document.querySelector<HTMLButtonElement>('#find-button')!.onclick = () => this.leave({ ...this.choice, find: 1 });
    document.querySelector<HTMLButtonElement>('#learn-button')!.onclick = () => this.leave({ tutorial: 1 });
    // Only a low window has this button. A higher one shows the scores all the time.
    const scores = document.querySelector<HTMLButtonElement>('#scores-button')!;
    scores.onclick = () => { scores.textContent = this.root.classList.toggle('show-scores') ? 'Back' : 'High scores'; };
    for (const event of ['pointermove', 'pointerdown', 'keydown', 'focus']) addEventListener(event, () => this.wake());
    document.addEventListener('visibilitychange', () => { if (!document.hidden) this.wake(); });
  }

  private readonly update: () => void;
  private touchedAt = 0;
  private resting = false;

  /** Somebody is there. */
  private wake(): void {
    this.touchedAt = performance.now();
    if (!this.resting || !this.isOpen) return;
    this.resting = false;
    void this.refresh();
  }

  get isOpen(): boolean {
    return !this.root.hidden;
  }

  show(message: string): void {
    this.root.hidden = false;
    document.querySelector('#start-message')!.textContent = message;
    this.name.value = savedName();
    this.update();
    if (!this.name.value && !usesTouch()) this.name.focus(); // On a phone the keyboard would cover the page.
    this.shown = null;
    this.touchedAt = performance.now();
    this.resting = false;
    clearTimeout(this.timer);
    void this.refresh();
    void showStartScores(Math.max(0, this.choice.computers - 1)); // None counts as easy.
  }

  /** Stars that drift by behind the start screen. */
  draw(canvas: HTMLCanvasElement, now: number): void {
    const ctx = canvas.getContext('2d')!;
    canvas.width = Math.round(canvas.clientWidth * devicePixelRatio);
    canvas.height = Math.round(canvas.clientHeight * devicePixelRatio);
    const view = viewFor(canvas.width, canvas.height);
    const scale = canvas.width / view.width;
    ctx.setTransform(scale, 0, 0, scale, canvas.width / 2, canvas.height / 2);
    this.space.draw(ctx, { x: (now * 0.05) % 3200, y: (now * 0.015) % 1800 }, view, now);
  }

  private leave(choice: Choice): void {
    clearTimeout(this.timer);
    saveName(this.name.value.trim());
    this.root.hidden = true;
    (document.activeElement as HTMLElement | null)?.blur(); // Give the keyboard to the game.
    this.choose(choice);
  }

  private async refresh(): Promise<void> {
    if (document.hidden || performance.now() - this.touchedAt > REST_AFTER_MS) {
      this.resting = true;
      return;
    }
    let games: GameSummary[] | null = null;
    try {
      const response = await fetch('/games');
      if (response.ok) games = await response.json();
    } catch { /* Said in the list instead. */ }
    if (!this.isOpen) return;
    this.list(games);
    this.timer = setTimeout(() => void this.refresh(), REFRESH_MS);
  }

  private list(games: GameSummary[] | null): void {
    // Countdowns change every second, so keep the buttons, or a click could miss.
    const content = games ? games.map((g) => g.code).join() : 'unreachable';
    if (content !== this.shown) {
      this.shown = content;
      if (games?.length) this.games.replaceChildren(...games.map((game) => this.buttons.get(game.code) ?? this.addGame(game.code)));
      else {
        const text = document.createElement('small');
        text.textContent = games ? 'No open games right now. If a friend sent you a link, open that instead.' : "Can't reach the server. Trying again…";
        this.games.replaceChildren(text);
      }
    }
    for (const game of games ?? []) {
      const { title, details, action } = describeGame(game);
      const button = this.buttons.get(game.code)!;
      [title, details, action].forEach((text, i) => { button.children[i]!.textContent = text; });
      button.disabled = game.players >= game.maxPlayers;
    }
  }

  private readonly buttons = new Map<string, HTMLButtonElement>();

  private addGame(code: string): HTMLButtonElement {
    const button = document.createElement('button');
    button.type = 'button';
    button.append(...['b', 'small', 'span'].map((tag) => document.createElement(tag)));
    button.onclick = () => this.leave(code);
    this.buttons.set(code, button);
    return button;
  }

  private addChoices(parent: string, names: string[], key: keyof NewGame, first = 0): () => void {
    const buttons = names.map((name, i) => {
      const button = document.createElement('button');
      button.type = 'button';
      button.textContent = name;
      button.onclick = () => {
        this.choice[key] = i + first;
        this.update();
      };
      return button;
    });
    document.querySelector(parent)!.append(...buttons);
    return () => buttons.forEach((button, i) => button.setAttribute('aria-pressed', String(i + first === this.choice[key])));
  }
}
