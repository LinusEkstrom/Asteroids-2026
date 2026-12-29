import type { Input } from './protocol.ts';

const controls: Record<string, keyof Input> = {
  ArrowLeft: 'left', KeyA: 'left',
  ArrowRight: 'right', KeyD: 'right',
  ArrowUp: 'thrust', KeyW: 'thrust',
  ArrowDown: 'brake', KeyS: 'brake',
  Space: 'fire',
};

/** Calls onChange each time the set of pressed controls changes, onNumber for the keys 1 to 9, and onLetter for P, B, M, Q, E, R and F. */
export function listenToKeyboard(onChange: (input: Input) => void, onNumber: (number: number) => void, onLetter: (letter: string) => void): void {
  const held = new Set<string>();
  let last = '';

  const update = () => {
    const input: Input = { left: false, right: false, thrust: false, brake: false, fire: false };
    for (const key of held) input[controls[key]!] = true;
    const text = JSON.stringify(input);
    if (text === last) return;
    last = text;
    onChange(input);
  };

  addEventListener('keydown', (e) => {
    if (e.target instanceof HTMLInputElement && e.target.type === 'text') return; // Typing a name.
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    const number = /^(?:Digit|Numpad)([1-9])$/.exec(e.code);
    if (number && !e.repeat) onNumber(Number(number[1]));
    if (/^Key[PBMQERF]$/.test(e.code) && !e.repeat) onLetter(e.code.slice(3));
    if (!(e.code in controls)) return;
    e.preventDefault();
    held.add(e.code);
    update();
  });
  addEventListener('keyup', (e) => { if (held.delete(e.code)) update(); });
  // A window that loses focus never hears the key come up, so let go of everything.
  addEventListener('blur', () => { held.clear(); update(); });
}
