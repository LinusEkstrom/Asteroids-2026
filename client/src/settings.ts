import type { Settings, ShipState } from './protocol.ts';
import { COLORS } from './ships.ts';

const STORAGE_KEY = 'asteroids.settings';

/** What you picked earlier in this browser. A color left empty means that the server chooses. */
export function savedSettings(): Settings {
  try {
    const saved = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '{}');
    return { color: saved.color ?? null };
  } catch {
    return { color: null };
  }
}

/** The panel for choosing a color. */
export class SettingsPanel {
  private readonly colors: HTMLButtonElement[];
  private shown = '';

  constructor(onChange: (settings: Settings) => void) {
    const toggle = document.querySelector<HTMLButtonElement>('#settings-button')!;
    const panel = document.querySelector<HTMLElement>('#settings')!;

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
      panel.hidden = !panel.hidden;
      toggle.setAttribute('aria-expanded', String(!panel.hidden));
      toggle.blur();
    };
    this.colors = COLORS.map((color, i) => {
      const element = button('#colors', () => pick({ color: i }));
      element.style.background = color.value;
      return element;
    });
  }

  /** Shows which color is yours and which colors other players have. */
  update(ships: ShipState[], own: ShipState): void {
    const state = JSON.stringify([own.color, ships.map((s) => s.color)]);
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
  }
}
