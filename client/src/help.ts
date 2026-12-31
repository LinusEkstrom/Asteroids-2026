const LEVELS = ['None', 'Some', 'A lot'];
/** For the most help that the difficulty allows. */
const NOTES = [
  'Level 5 is the same for everyone, without help.',
  'You pick up things from farther away, heal 1 health in 5 seconds, and lose 3/8 of your coins instead of half when destroyed. Levels 1 and 2 allow more help.',
  'You pick up things from farther away, heal slowly, and lose fewer coins when destroyed. Some: 1 health in 5 seconds, 3/8 of your coins. A lot: 1 health in 2 seconds, a quarter of your coins. Only for you, not for the others.',
];

/** The most help in a new game on a level from 1 to 5. The same as MostHelp in server/Game/Pickup.cs. */
export function mostHelpFor(level: number): number {
  return level <= 2 ? 2 : level <= 4 ? 1 : 0;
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
      button.title = i > most ? NOTES[most]! : '';
    });
    this.note.textContent = NOTES[most]!;
  }
}
