import { HelpPicker } from './help.ts';
import { HeroPicker, savedHero, saveHero } from './heroes.ts';
import type { GameDetails } from './protocol.ts';
import { placesOf, teamBox } from './room.ts';
import { changeSettings, savedSettings } from './settings.ts';
import { titleOf } from './start.ts';
import { TEAMS } from './teams.ts';

const REFRESH_MS = 1000;
/** Then back to the start screen, so that a forgotten page doesn't keep a server awake. */
const GIVE_UP_MS = 10 * 60 * 1000;

export interface JoinActions {
  /** The game hasn't started, so its waiting room is the place to choose. */
  wait: () => void;
  join: (team: number) => void;
  /** Gets a reason, or null when the player went back. */
  leave: (refusal: string | null) => void;
}

/** What joining a team would do, for its button, or null when the team is full. */
export function placeIn(side: number, { about, ships }: GameDetails): 'free' | 'computer' | null {
  const places = placesOf(side, ships, about.maxPlayers / 2);
  return places.includes(null) ? 'free' : places.some((ship) => ship!.computer) ? 'computer' : null;
}

/** Where you choose a hero and a team in a game that has started. */
export class JoinScreen {
  private readonly root = document.querySelector<HTMLElement>('#join')!;
  private readonly note = document.querySelector<HTMLElement>('#join-note')!;
  private readonly teams = document.querySelector<HTMLElement>('#join-teams')!;
  private readonly actions: JoinActions;
  private readonly heroes: HeroPicker;
  private readonly help: HelpPicker;
  private mostHelp = 0;
  private hero = 0;
  private timer = 0;
  private shown = '';
  private openedAt = 0;
  /** Changes with each visit, so that a late answer for an earlier one does nothing. */
  private visit = 0;

  constructor(actions: JoinActions) {
    this.actions = actions;
    this.heroes = new HeroPicker(document.querySelector<HTMLElement>('#join-heroes')!, (hero) => this.pick(hero));
    this.help = new HelpPicker('#join-help', (help) => {
      changeSettings({ help });
      this.showHelp();
    });
    document.querySelector<HTMLButtonElement>('#join-back')!.onclick = () => { this.close(); actions.leave(null); };
  }

  /** Whether it is showing, or about to. */
  get isOpen(): boolean {
    return this.openedAt > 0;
  }

  open(code: string, message = ''): void {
    this.visit++;
    this.openedAt = performance.now();
    this.shown = '';
    this.pick(savedHero() ?? 0);
    void this.refresh(code, message, this.visit);
  }

  private close(): void {
    this.visit++;
    this.openedAt = 0;
    clearTimeout(this.timer);
    this.root.hidden = true;
  }

  private pick(hero: number): void {
    this.hero = hero;
    this.heroes.show(hero);
  }

  private showHelp(): void {
    this.help.show(savedSettings().help, this.mostHelp);
  }

  private async refresh(code: string, message: string, visit: number): Promise<void> {
    if (performance.now() - this.openedAt > GIVE_UP_MS) {
      this.close();
      this.actions.leave(null);
      return;
    }
    let details: GameDetails | null = null;
    let refusal: string | null = null;
    // Nobody looks at a hidden page, so it doesn't ask.
    if (!document.hidden) {
      try {
        const response = await fetch(`/games/${encodeURIComponent(code)}`);
        if (response.ok) details = await response.json();
        else if (response.status === 404) refusal = (await response.json()).refusal;
      } catch { /* Said below instead. */ }
      if (visit !== this.visit) return;
      if (refusal) {
        this.close();
        this.actions.leave(refusal);
        return;
      }
      if (details && details.about.startsIn !== null) {
        this.close();
        this.actions.wait();
        return;
      }
      this.note.textContent = details ? message || 'The match has already started. Pick a hero, and then a team.' : "Can't reach the server. Trying again…";
      if (details) this.show(details);
      this.root.hidden = false;
    }
    this.timer = window.setTimeout(() => void this.refresh(code, message, visit), REFRESH_MS);
  }

  private show(details: GameDetails): void {
    // Keep the buttons while nothing changes, or a click could miss.
    const content = JSON.stringify([details.about.host, details.ships, details.mostHelp]);
    if (content === this.shown) return;
    this.shown = content;
    this.mostHelp = details.mostHelp;
    this.showHelp();
    document.querySelector('#join-title')!.textContent = `Join ${titleOf(details.about)}`;
    this.teams.replaceChildren(...TEAMS.map(({ name }, side) => {
      const box = teamBox(side, placesOf(side, details.ships, details.about.maxPlayers / 2), null);
      const join = document.createElement('button');
      const place = placeIn(side, details);
      join.type = 'button';
      join.disabled = place === null;
      join.textContent = place === null ? `${name} are full` : `Join the ${name}`;
      if (place === 'computer') join.title = 'You take over a computer ship';
      join.onclick = () => {
        saveHero(this.hero);
        this.close();
        join.blur(); // Give the keyboard to the game.
        this.actions.join(side);
      };
      box.append(join);
      return box;
    }));
  }
}
