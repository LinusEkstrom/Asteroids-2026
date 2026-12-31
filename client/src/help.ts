const LEVELS = ['None', 'Some', 'A lot'];
/** For the most help that the difficulty allows. */
const NOTES = [
  'Hard games are the same for everyone, without help.',
  'You pick up things from farther away and heal slowly by yourself: 1 health in 5 seconds. Easy games allow more help.',
  'You pick up things from farther away and heal slowly by yourself: 1 health in 5 seconds with some help, in 2 with a lot. Only for you, not for the others.',
];

/** The most help in a new game, by its computer ships: 0 is none, and 1, easy, to 3. The same as MostHelp in server/Game/Pickup.cs. */
export function mostHelpFor(computers: number): number {
  return computers < 2 ? 2 : 3 - computers;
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
