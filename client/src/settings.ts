import { icon } from './icons.ts';
import { KEYS, remember } from './account.ts';
import { HelpPicker } from './help.ts';
import type { Settings, ShipState, State } from './protocol.ts';
import { COLORS, nameOf } from './ships.ts';
import { type Sound, TRACKS } from './sound.ts';
import { TEAMS } from './teams.ts';

const STORAGE_KEY = KEYS.settings;
/** Kept for each browser tab, so that two windows on one computer can be on different teams. */
const TEAM_KEY = 'asteroids.team';

/** The team that you picked earlier in this tab, or null when the server may choose. */
export function savedTeam(): string | null {
  return sessionStorage.getItem(TEAM_KEY);
}

/** What you picked earlier in this tab, or else in this browser, so that two windows can be different. A color left empty means that the server chooses. */
export function savedSettings(): Settings {
  try {
    const saved = JSON.parse(sessionStorage.getItem(STORAGE_KEY) ?? localStorage.getItem(STORAGE_KEY) ?? '{}');
    return { color: saved.color ?? null, help: saved.help ?? 0 };
  } catch {
    return { color: null, help: 0 };
  }
}

/** Remembers a change, and returns all the settings. */
export function changeSettings(change: Partial<Settings>): Settings {
  const settings = { ...savedSettings(), ...change };
  sessionStorage.setItem(STORAGE_KEY, JSON.stringify(settings));
  localStorage.setItem(STORAGE_KEY, JSON.stringify(settings));
  remember(change);
  return settings;
}

const NAME_KEY = KEYS.name;

/** The nickname from this tab, or else the last one in this browser, so that two windows can have different names. */
export function savedName(): string {
  return sessionStorage.getItem(NAME_KEY) ?? localStorage.getItem(NAME_KEY) ?? '';
}

export function saveName(name: string): void {
  sessionStorage.setItem(NAME_KEY, name);
  localStorage.setItem(NAME_KEY, name);
  remember({ name });
}

const TAB_KEY = 'asteroids.tab';

/** A secret that names this tab, so that the server knows when it comes back after its connection broke. */
export function tabKey(): string {
  let key = sessionStorage.getItem(TAB_KEY);
  if (!key) {
    // randomUUID doesn't work on pages from another computer without https.
    key = [...crypto.getRandomValues(new Uint8Array(16))].map((n) => n.toString(16).padStart(2, '0')).join('');
    sessionStorage.setItem(TAB_KEY, key);
  }
  return key;
}

const JOINED_KEY = 'asteroids.joined';

/** Whether this tab is in the game already, so that reloading the page goes straight back. */
export function hasJoined(code: string): boolean {
  return sessionStorage.getItem(JOINED_KEY) === code.toUpperCase();
}

/** @param code Null after leaving. */
export function saveJoined(code: string | null): void {
  if (code) sessionStorage.setItem(JOINED_KEY, code);
  else sessionStorage.removeItem(JOINED_KEY);
}

/** Lets the server choose the team again, for another game. */
export function forgetTeam(): void {
  sessionStorage.removeItem(TEAM_KEY);
}

/** Comes back to this team after the page is loaded again. */
export function saveTeam(team: number): void {
  sessionStorage.setItem(TEAM_KEY, String(team));
}

/** How hard a game can be, from 1, easy, to 5, hard. */
export const LEVELS = [1, 2, 3, 4, 5];
/** What helps to tell what a level is like. */
export const LEVEL_NAMES = ['easy', 'a little harder than easy', 'moderate', 'a little easier than hard', 'hard'];
/** The numbers of the levels in saved scores and statistics. The two between easy, moderate and hard came later. */
const SAVED = [0, 3, 1, 4, 2];
export const savedNumber = (level: number): number => SAVED[level - 1]!;
/** The level of a saved score. Old scores without a difficulty come from games without computer ships, and those count as level 1. */
export const levelOf = (saved: number | null): number => Math.max(0, SAVED.indexOf(saved ?? 0)) + 1;

export interface SettingsActions {
  name: (name: string) => void;
  change: (settings: Settings) => void;
  team: (team: number) => void;
  /** Whether computer ships take the empty places. */
  computers: (wanted: boolean) => void;
  /** From 1 to 5. */
  level: (level: number) => void;
  /** Takes the player with this ship out of the game. */
  remove: (ship: number) => void;
}

/** "localhost" means something else on every computer, so others need the network address. */
export function linkTo(code: string, address: string | null): string {
  return `${isLocal(location.href) && address ? address : location.origin}/?game=${code}`;
}

/** Makes a button copy what is in a text field. */
export function copyFrom(field: HTMLInputElement, copy: HTMLButtonElement): void {
  copy.onclick = async () => {
    // Pages from another computer aren't allowed to use the clipboard directly, but copying a selection works.
    field.select();
    const copied = await navigator.clipboard?.writeText(field.value).then(() => true, () => false) || document.execCommand('copy');
    copy.textContent = copied ? 'Copied' : 'Press Ctrl+C';
    setTimeout(() => { copy.textContent = 'Copy'; }, 2000);
    if (copied) copy.focus();
    copy.blur();
  };
}

function isLocal(url: string): boolean {
  return ['localhost', '127.0.0.1', '[::1]'].includes(new URL(url).hostname);
}

/** The panel for choosing a color, a team, help and computer ships. */
export class SettingsPanel {
  private readonly toggle = document.querySelector<HTMLButtonElement>('#settings-button')!;
  private readonly panel = document.querySelector<HTMLElement>('#settings')!;
  private readonly colors: HTMLButtonElement[];
  private readonly teams: HTMLButtonElement[];
  private readonly levels: HTMLButtonElement[];
  private readonly computers = document.querySelector<HTMLInputElement>('#computers')!;
  private readonly help: HelpPicker;
  private readonly name = document.querySelector<HTMLInputElement>('#name')!;
  private readonly nameNote = document.querySelector<HTMLElement>('#name-note')!;
  private readonly link = document.querySelector<HTMLInputElement>('#link')!;
  private shown = '';
  private readonly remove: (ship: number) => void;

  constructor(actions: SettingsActions, sound: Sound) {
    const { toggle } = this;
    this.remove = actions.remove;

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
    const pick = (change: Partial<Settings>) => actions.change(changeSettings(change));

    toggle.onclick = () => {
      this.show(this.panel.hidden !== false);
      toggle.blur();
    };
    this.colors = COLORS.map((color, i) => {
      const element = button('#colors', () => pick({ color: i }));
      element.style.background = color.value;
      return element;
    });
    this.help = new HelpPicker('#help-level', (help) => pick({ help }));
    this.teams = TEAMS.map((team, i) => {
      const element = button('#teams', () => {
        saveTeam(i);
        actions.team(i);
      });
      element.style.color = team.color;
      return element;
    });
    this.name.value = savedName();
    this.name.onchange = () => {
      this.nameNote.hidden = true;
      saveName(this.name.value.trim());
      actions.name(this.name.value.trim());
    };
    this.name.onkeydown = (e) => { if (e.key === 'Enter') this.name.blur(); };
    copyFrom(this.link, document.querySelector<HTMLButtonElement>('#copy')!);
    document.querySelector<HTMLButtonElement>('#leave')!.onclick = () => { location.href = location.pathname; };
    this.addSound(sound);
    this.levels = LEVELS.map((level) => {
      const element = button('#difficulty', () => actions.level(level));
      element.textContent = String(level);
      return element;
    });
    this.computers.onchange = () => {
      actions.computers(this.computers.checked);
      this.computers.blur(); // Or space would change it again instead of firing.
    };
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
    // In the corner of every screen, also before a game has started.
    const corner = document.querySelector<HTMLButtonElement>('#sound-button')!;
    for (const button of [mute, corner]) button.onclick = () => {
      button.blur(); // Or space would press it again instead of firing.
      sound.change({ muted: !settings.muted });
      this.showSound();
    };
    this.showSound = () => {
      tracks.forEach((button, i) => button.setAttribute('aria-pressed', String(i === settings.track)));
      mute.textContent = settings.muted ? 'Sound is off (M)' : 'Turn sound off (M)';
      mute.setAttribute('aria-pressed', String(settings.muted));
      const label = settings.muted ? 'Turn sound on' : 'Turn sound off';
      corner.title = `${label} (M)`;
      corner.setAttribute('aria-label', label);
      corner.replaceChildren(icon(settings.muted ? 'soundOff' : 'soundOn'));
    };
    this.showSound();
  }

  /** Shows the sound settings again, after M has changed them. */
  showSound: () => void = () => {};

  show(visible: boolean): void {
    this.panel.hidden = !visible;
    this.toggle.setAttribute('aria-expanded', String(visible));
  }

  /** Goes back to the name from before, and says why. */
  refuseName(before: string): void {
    saveName(before);
    this.name.value = before;
    this.nameNote.hidden = false;
  }

  /** Shows the link to this game. */
  showGame({ code, address }: { code: string; address: string | null }): void {
    this.nameNote.hidden = true;
    this.name.value = savedName();
    this.link.value = linkTo(code, address);
    document.querySelector<HTMLElement>('#link-note')!.hidden = !isLocal(this.link.value);
  }

  /** Shows which color and team are yours, and what other players have. */
  update({ ships, room, match }: State, own: ShipState): void {
    const isPlaying = match.phase === 1; // The server refuses a change of team then.
    const state = JSON.stringify([own.color, own.help, own.side, ships.map((s) => [s.id, s.name, s.color, s.side, s.computer]), room.teamSize, room.computers, room.level, room.mostHelp, room.host, isPlaying]);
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
    this.help.show(own.help, room.mostHelp);
    this.teams.forEach((button, i) => {
      const players = ships.filter((s) => s.side === i && !s.computer).length;
      button.textContent = `${TEAMS[i]!.name} (${players} of ${room.teamSize})`;
      button.disabled = i !== own.side && (isPlaying || players >= room.teamSize);
      button.setAttribute('aria-pressed', String(i === own.side));
    });
    document.querySelector<HTMLElement>('#teams-note')!.hidden = !isPlaying;
    const isHost = room.host === own.id;
    const refusal = 'Only the first player can change this';
    this.levels.forEach((button, i) => {
      button.setAttribute('aria-pressed', String(i + 1 === room.level));
      button.disabled = !isHost;
      button.title = isHost ? LEVEL_NAMES[i]! : refusal;
    });
    this.computers.checked = room.computers;
    this.computers.disabled = !isHost;
    this.computers.parentElement!.title = isHost ? '' : refusal;
    this.showOthers(isHost ? ships.filter((s) => !s.computer && s !== own) : [], own);
  }

  /** The players that we can remove from the game. It takes two clicks. */
  private showOthers(others: ShipState[], own: ShipState): void {
    document.querySelector<HTMLElement>('#others')!.hidden = others.length === 0;
    document.querySelector('#others-list')!.replaceChildren(...others.map((ship) => {
      const button = document.createElement('button');
      const name = nameOf(ship, own.id);
      let sure = false;
      button.type = 'button';
      button.textContent = `Remove ${name}`;
      button.onclick = () => {
        button.blur();
        if (sure) this.remove(ship.id);
        sure = true;
        button.textContent = `Click again to remove ${name}`;
      };
      return button;
    }));
  }
}
