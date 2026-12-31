const LEVELS = ['None', 'Some', 'A lot'];
/** What each choice means. The numbers are in server/Game/Pickup.cs and server/Game/Ship.cs. */
export const HELP_NOTES = [
  "No help: you pick things up when you touch them, don't heal by yourself, and lose half of your coins when destroyed.",
  'You pick things up from a little farther away, heal 1 health in 5 seconds, and lose 3/8 of your coins when destroyed. Only for you, on any difficulty.',
  'You pick things up from much farther away, heal 1 health in 2 seconds, and lose a quarter of your coins when destroyed. Only for you, on any difficulty.',
];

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

  /** @param help What the player has chosen. */
  show(help: number): void {
    this.buttons.forEach((button, i) => button.setAttribute('aria-pressed', String(i === help)));
    this.note.textContent = HELP_NOTES[help]!;
  }
}
