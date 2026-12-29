import type { GameSummary } from './protocol.ts';
import { DIFFICULTIES, savedName, saveName } from './settings.ts';
import { fetchScores, showScores } from './scores.ts';
import { Space } from './space.ts';
import { viewFor } from './view.ts';

/** size and difficulty go from 0, small and easy, to 2. The rest are numbers of computer ships. */
export interface NewGame { size: number; difficulty: number; opponents: number; teammates: number }

export const SIZES = ['Small', 'Medium', 'Large'];
const STORAGE_KEY = 'asteroids.newGame';
const MAX_SHIPS = 8;
const REFRESH_MS = 2000;

/** One computer ship on each side, unless you chose something else last time. */
export function readChoice(saved: string | null): NewGame {
  const choice: NewGame = { size: 0, difficulty: 0, opponents: 1, teammates: 1 };
  try {
    const old = JSON.parse(saved ?? '{}');
    for (const [key, most] of [['size', 2], ['difficulty', 2], ['opponents', MAX_SHIPS - 1], ['teammates', MAX_SHIPS - 1]] as const) {
      if (Number.isInteger(old[key]) && old[key] >= 0 && old[key] <= most) choice[key] = old[key];
    }
    if (choice.opponents + choice.teammates > MAX_SHIPS - 1) choice.teammates = MAX_SHIPS - 1 - choice.opponents;
  } catch { /* Nonsense was saved, so use the usual choice. */ }
  return choice;
}

/** The heading and the details of a game in the list. */
export function describeGame(game: GameSummary): { title: string; details: string } {
  const count = (n: number, what: string) => `${n} ${what}${n === 1 ? '' : 's'}`;
  return {
    title: game.host ? `${game.host}'s game` : `Game ${game.code}`,
    details: [`${SIZES[game.size]} world`, DIFFICULTIES[game.difficulty], count(game.players, 'player'), ...(game.computers ? [count(game.computers, 'computer ship')] : [])].join(' · '),
  };
}

/** What you see first: your name, the games to join, and a new game. */
export class StartScreen {
  private readonly root = document.querySelector<HTMLElement>('#start')!;
  private readonly name = document.querySelector<HTMLInputElement>('#start-name')!;
  private readonly games = document.querySelector<HTMLElement>('#games')!;
  private readonly choice = readChoice(localStorage.getItem(STORAGE_KEY));
  private readonly choose: (choice: NewGame | string) => void;
  private readonly space = new Space({ width: 3200, height: 1800 });
  private timer = 0;
  private shown = '';

  /** @param choose Gets a new game to start, or the code of one to join. */
  constructor(choose: (choice: NewGame | string) => void) {
    this.choose = choose;
    const updates = [this.addChoices('#start-size', SIZES, 'size'), this.addChoices('#start-difficulty', DIFFICULTIES, 'difficulty'),
      this.addStepper('#start-opponents', 'opponents', 'against you'), this.addStepper('#start-teammates', 'teammates', 'on your team')];
    this.update = () => {
      for (const update of updates) update();
    };
    this.update();
    document.querySelector<HTMLFormElement>('#start-form')!.onsubmit = (e) => {
      e.preventDefault();
      localStorage.setItem(STORAGE_KEY, JSON.stringify(this.choice));
      this.leave({ ...this.choice });
    };
  }

  private readonly update: () => void;

  get isOpen(): boolean {
    return !this.root.hidden;
  }

  show(message: string): void {
    this.root.hidden = false;
    document.querySelector('#start-message')!.textContent = message;
    this.name.value = savedName();
    if (!this.name.value) this.name.focus();
    this.shown = '';
    clearTimeout(this.timer);
    void this.refresh();
    void fetchScores().then((scores) => showScores('#start-scores', scores));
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

  private leave(choice: NewGame | string): void {
    clearTimeout(this.timer);
    saveName(this.name.value.trim());
    this.root.hidden = true;
    (document.activeElement as HTMLElement | null)?.blur(); // Give the keyboard to the game.
    this.choose(choice);
  }

  private async refresh(): Promise<void> {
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
    const content = JSON.stringify(games);
    if (content === this.shown) return;
    this.shown = content;
    if (!games?.length) {
      const text = document.createElement('small');
      text.textContent = games ? 'Nobody is playing right now. Games show up here as soon as someone starts one.' : "Can't reach the server. Trying again…";
      this.games.replaceChildren(text);
      return;
    }
    // Keep the keyboard on the same game when the list changes.
    const focused = (document.activeElement as HTMLElement | null)?.dataset.code;
    this.games.replaceChildren(...games.map((game) => {
      const { title, details } = describeGame(game);
      const button = document.createElement('button');
      const full = game.players >= game.maxPlayers;
      for (const [tag, text] of [['b', title], ['small', details], ['span', full ? 'Full' : 'Join']] as const) {
        const part = document.createElement(tag);
        part.textContent = text;
        button.append(part);
      }
      button.type = 'button';
      button.disabled = full;
      button.dataset.code = game.code;
      button.onclick = () => this.leave(game.code);
      return button;
    }));
    if (focused) this.games.querySelector<HTMLElement>(`[data-code="${CSS.escape(focused)}"]`)?.focus();
  }

  private addChoices(parent: string, names: string[], key: 'size' | 'difficulty'): () => void {
    const buttons = names.map((name, i) => {
      const button = document.createElement('button');
      button.type = 'button';
      button.textContent = name;
      button.onclick = () => {
        this.choice[key] = i;
        this.update();
      };
      return button;
    });
    document.querySelector(parent)!.append(...buttons);
    return () => buttons.forEach((button, i) => button.setAttribute('aria-pressed', String(i === this.choice[key])));
  }

  private addStepper(parent: string, key: 'opponents' | 'teammates', where: string): () => void {
    const step = (by: number) => {
      const button = document.createElement('button');
      button.type = 'button';
      button.textContent = by > 0 ? '+' : '−';
      button.setAttribute('aria-label', `One computer ship ${by > 0 ? 'more' : 'fewer'} ${where}`);
      button.onclick = () => {
        this.choice[key] += by;
        this.update();
      };
      return button;
    };
    const [fewer, count, more] = [step(-1), document.createElement('b'), step(1)];
    document.querySelector(parent)!.append(fewer, count, more);
    return () => {
      count.textContent = String(this.choice[key]);
      fewer.disabled = this.choice[key] === 0;
      more.disabled = this.choice.opponents + this.choice.teammates >= MAX_SHIPS - 1;
    };
  }
}
