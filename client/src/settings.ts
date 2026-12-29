import type { Settings, ShipState } from './protocol.ts';
import { COLORS, DESIGNS, drawShip } from './ships.ts';

const STORAGE_KEY = 'asteroids.settings';

/** What you picked earlier in this browser. A color left empty means that the server chooses. */
export function savedSettings(): Settings {
  try {
    const saved = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '{}');
    return { color: saved.color ?? null, level: saved.level ?? null };
  } catch {
    return { color: null, level: null };
  }
}

/** The panel for choosing a color and a ship. */
export class SettingsPanel {
  private readonly colors: HTMLButtonElement[];
  private readonly ships: { button: HTMLButtonElement; canvas: HTMLCanvasElement }[];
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
    this.ships = DESIGNS.map((design, i) => {
      const element = button('#ships', () => pick({ level: i }));
      const canvas = document.createElement('canvas');
      canvas.width = canvas.height = 168;
      element.append(canvas, design.name);
      return { button: element, canvas };
    });
  }

  /** Shows which choices are yours and which colors other players have. */
  update(ships: ShipState[], own: ShipState): void {
    const state = JSON.stringify([own.color, own.level, ships.map((s) => s.color)]);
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
    this.ships.forEach(({ button, canvas }, i) => {
      button.setAttribute('aria-pressed', String(i === own.level));
      const ctx = canvas.getContext('2d')!;
      ctx.clearRect(0, 0, canvas.width, canvas.height);
      ctx.save();
      ctx.translate(canvas.width / 2, canvas.height / 2);
      ctx.scale(2, 2);
      ctx.rotate(-Math.PI / 2);
      drawShip(ctx, { level: i, color: own.color, thrust: false, brake: false, shield: 0, hit: false, ghost: false, protectedFor: 0 }, 0);
      ctx.restore();
    });
  }
}
