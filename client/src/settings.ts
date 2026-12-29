import type { Settings, ShipState } from './protocol.ts';
import { COLORS } from './ships.ts';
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

/** The panel for choosing a color and a team. */
export class SettingsPanel {
  private readonly toggle = document.querySelector<HTMLButtonElement>('#settings-button')!;
  private readonly panel = document.querySelector<HTMLElement>('#settings')!;
  private readonly colors: HTMLButtonElement[];
  private readonly teams: HTMLButtonElement[];
  private shown = '';

  constructor(onChange: (settings: Settings) => void, onTeam: (team: number) => void) {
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
      onChange(settings);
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
        onTeam(i);
      });
      element.style.color = team.color;
      return element;
    });
  }

  show(visible: boolean): void {
    this.panel.hidden = !visible;
    this.toggle.setAttribute('aria-expanded', String(visible));
  }

  /** Shows which color and team are yours, and what other players have. */
  update(ships: ShipState[], own: ShipState): void {
    const state = JSON.stringify([own.color, own.side, ships.map((s) => [s.color, s.side])]);
    if (state === this.shown) return;
    this.shown = state;

    this.colors.forEach((button, i) => {
      const taken = i !== own.color && ships.some((s) => s.color === i);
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
  }
}
