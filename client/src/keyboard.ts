import type { Input } from './protocol.ts';

const controls: Record<string, keyof Input> = {
  ArrowLeft: 'left', KeyA: 'left',
  ArrowRight: 'right', KeyD: 'right',
  ArrowUp: 'thrust', KeyW: 'thrust',
  ArrowDown: 'brake', KeyS: 'brake',
  Space: 'fire',
};

/** Calls onChange each time the set of pressed controls changes, and onWeapon with 0 to 4 for the keys 1 to 5. */
export function listenToKeyboard(onChange: (input: Input) => void, onWeapon: (weapon: number) => void, onPanel: () => void): void {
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
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    const weapon = /^(?:Digit|Numpad)([1-5])$/.exec(e.code);
    if (weapon && !e.repeat) onWeapon(Number(weapon[1]) - 1);
    if (e.code === 'KeyP' && !e.repeat) onPanel();
    if (!(e.code in controls)) return;
    e.preventDefault();
    held.add(e.code);
    update();
  });
  addEventListener('keyup', (e) => { if (held.delete(e.code)) update(); });
  // A window that loses focus never hears the key come up, so let go of everything.
  addEventListener('blur', () => { held.clear(); update(); });
}
