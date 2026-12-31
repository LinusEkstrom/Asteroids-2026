const LEVELS = ['None', 'Some', 'A lot'];
/** What each choice means. The numbers are in server/Game/Pickup.cs and server/Game/Ship.cs. */
const HELP_NOTES = [
  "No help: you pick things up when you touch them, don't heal by yourself, and lose half of your coins when destroyed.",
  'You pick things up from a little farther away, heal 1 health in 5 seconds, and lose 3/8 of your coins when destroyed. Only for you.',
  'You pick things up from much farther away, heal 1 health in 2 seconds, and lose a quarter of your coins when destroyed. Only for you.',
];

/** Why there isn't more to choose, for the most help that the difficulty allows. */
const LIMITS = ['Level 5 is the same for everyone, without help.', 'Levels 3 and 4 allow only some help.', ''];

/** The most help in a new game on a level from 1 to 5. The same as MostHelp in server/Game/Pickup.cs. */
export function mostHelpFor(level: number): number {
  return level <= 2 ? 2 : level <= 4 ? 1 : 0;
}

/** Explains the choice that counts, and why there isn't more to choose. */
export function helpNote(help: number, most: number): string {
  return `${HELP_NOTES[Math.min(help, most)]!} ${LIMITS[most]!}`.trim();
}

/** Buttons for how much help you want. Each screen where you can choose has its own. */
export class HelpPicker {
  private readonly buttons: HTMLButtonElement[];
  private readonly note: HTMLElement;

  /** @param id Of an empty element for the buttons. The one for the explanation has the same id with -note. */
  constructor(id: string, pick: (help: number) => void) {
    this.buttons = LEVELS.map((name, i) => {
      const button = document.createElement('button');
      button.type = 'button';
      button.textContent = name;
      button.onclick = () => {
        pick(i);
        button.blur(); // Give the keyboard back to the game.
      };
      return button;
    });
    document.querySelector(id)!.append(...this.buttons);
    this.note = document.querySelector<HTMLElement>(`${id}-note`)!;
  }

  /** @param help What the player wants. When that is more than the most, the most is what they get. */
  show(help: number, most: number): void {
    this.buttons.forEach((button, i) => {
      button.setAttribute('aria-pressed', String(i === Math.min(help, most)));
      button.disabled = i > most;
      button.title = i > most ? LIMITS[most]! : '';
    });
    this.note.textContent = helpNote(help, most);
  }
}
