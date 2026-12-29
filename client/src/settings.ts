import type { Settings, ShipState, State } from './protocol.ts';
import { COLORS } from './ships.ts';
import { type Sound, TRACKS } from './sound.ts';
import { TEAMS } from './teams.ts';

const STORAGE_KEY = 'asteroids.settings';
/** Kept for each browser tab, so that two windows on one computer can be on different teams. */
const TEAM_KEY = 'asteroids.team';

/** The team that you picked earlier in this tab, or null when the server may choose. */
export function savedTeam(): string | null {
  return sessionStorage.getItem(TEAM_KEY);
}

/** What you picked earlier in this browser. A color left empty means that the server chooses. */
export function savedSettings(): Settings {
  try {
    const saved = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '{}');
    return { color: saved.color ?? null };
  } catch {
    return { color: null };
  }
}

const DIFFICULTIES = ['Easy', 'Moderate', 'Hard'];
/** Ships in the whole game, as in server/Game/World.cs. */
const MAX_SHIPS = 8;

export interface SettingsActions {
  change: (settings: Settings) => void;
  team: (team: number) => void;
  computers: (wanted: { team: number; count: number } | { difficulty: number }) => void;
}

/** The panel for choosing a color, a team and computer ships. */
export class SettingsPanel {
  private readonly toggle = document.querySelector<HTMLButtonElement>('#settings-button')!;
  private readonly panel = document.querySelector<HTMLElement>('#settings')!;
  private readonly colors: HTMLButtonElement[];
  private readonly teams: HTMLButtonElement[];
  private readonly computers: { fewer: HTMLButtonElement; count: HTMLElement; more: HTMLButtonElement }[];
  private readonly difficulties: HTMLButtonElement[];
  private wanted: number[] = [0, 0];
  private shown = '';

  constructor(actions: SettingsActions, sound: Sound) {
    const { toggle } = this;

    const button = (parent: string, action: () => void) => {
      const element = document.createElement('button');
      element.type = 'button';
      element.onclick = () => {
        action();
        element.blur(); // Give the keyboard back to the game.
      };
      document.querySelector(parent)!.append(element);
      return element;
    };
    const pick = (change: Partial<Settings>) => {
      const settings = { ...savedSettings(), ...change };
      localStorage.setItem(STORAGE_KEY, JSON.stringify(settings));
      actions.change(settings);
    };

    toggle.onclick = () => {
      this.show(this.panel.hidden !== false);
      toggle.blur();
    };
    this.colors = COLORS.map((color, i) => {
      const element = button('#colors', () => pick({ color: i }));
      element.style.background = color.value;
      return element;
    });
    this.teams = TEAMS.map((team, i) => {
      const element = button('#teams', () => {
        sessionStorage.setItem(TEAM_KEY, String(i));
        actions.team(i);
      });
      element.style.color = team.color;
      return element;
    });
    this.computers = TEAMS.map((team, i) => {
      const name = document.createElement('span');
      const count = document.createElement('b');
      name.textContent = team.name;
      name.style.color = team.color;
      document.querySelector('#computers')!.append(name);
      const add = (step: number, label: string) => {
        const element = button('#computers', () => actions.computers({ team: i, count: this.wanted[i]! + step }));
        element.textContent = step > 0 ? '+' : '−';
        element.setAttribute('aria-label', `${label} in the ${team.name}`);
        return element;
      };
      const fewer = add(-1, 'One computer ship fewer');
      document.querySelector('#computers')!.append(count);
      return { fewer, count, more: add(1, 'One computer ship more') };
    });
    this.addSound(sound);
    this.difficulties = DIFFICULTIES.map((name, i) => {
      const element = button('#difficulty', () => actions.computers({ difficulty: i }));
      element.textContent = name;
      return element;
    });
  }

  /** Volumes, music and the mute button. */
  private addSound(sound: Sound): void {
    const { settings } = sound;
    for (const kind of ['music', 'effects'] as const) {
      const slider = document.querySelector<HTMLInputElement>(`#${kind}`)!;
      slider.value = String(Math.round(settings[kind] * 100));
      slider.oninput = () => sound.change({ [kind]: Number(slider.value) / 100 });
      slider.onchange = () => {
        slider.blur(); // Or the arrow keys would change the volume instead of steering.
        if (kind === 'effects') sound.play('coin');
      };
    }
    const tracks = TRACKS.map((track, i) => {
      const button = document.createElement('button');
      button.type = 'button';
      button.textContent = track.name;
      button.onclick = () => {
        button.blur();
        sound.change({ track: i });
        this.showSound();
      };
      document.querySelector('#tracks')!.append(button);
      return button;
    });
    const mute = document.querySelector<HTMLButtonElement>('#mute')!;
    mute.onclick = () => {
      mute.blur();
      sound.change({ muted: !settings.muted });
      this.showSound();
    };
    this.showSound = () => {
      tracks.forEach((button, i) => button.setAttribute('aria-pressed', String(i === settings.track)));
      mute.textContent = settings.muted ? 'Sound is off (M)' : 'Turn sound off (M)';
      mute.setAttribute('aria-pressed', String(settings.muted));
    };
    this.showSound();
  }

  /** Shows the sound settings again, after M has changed them. */
  showSound: () => void = () => {};

  show(visible: boolean): void {
    this.panel.hidden = !visible;
    this.toggle.setAttribute('aria-expanded', String(visible));
  }

  /** Shows which color and team are yours, and what other players have. */
  update({ ships, computers, difficulty }: State, own: ShipState): void {
    const state = JSON.stringify([own.color, own.side, ships.map((s) => [s.color, s.side, s.computer]), computers, difficulty]);
    if (state === this.shown) return;
    this.shown = state;

    this.colors.forEach((button, i) => {
      const taken = i !== own.color && ships.some((s) => s.color === i && !s.computer);
      const label = taken ? `${COLORS[i]!.name}, taken by another player` : COLORS[i]!.name;
      button.disabled = taken;
      button.title = label;
      button.setAttribute('aria-label', label);
      button.setAttribute('aria-pressed', String(i === own.color));
    });
    this.teams.forEach((button, i) => {
      const count = ships.filter((s) => s.side === i).length;
      button.textContent = `${TEAMS[i]!.name} (${count})`;
      button.setAttribute('aria-pressed', String(i === own.side));
    });
    this.wanted = computers;
    const players = ships.filter((s) => !s.computer).length;
    const full = players + computers[0]! + computers[1]! >= MAX_SHIPS;
    this.computers.forEach(({ fewer, count, more }, i) => {
      count.textContent = String(computers[i]);
      fewer.disabled = computers[i] === 0;
      more.disabled = full;
    });
    this.difficulties.forEach((button, i) => button.setAttribute('aria-pressed', String(i === difficulty)));
  }
}
