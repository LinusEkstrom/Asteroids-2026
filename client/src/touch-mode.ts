let touching = false;

/** Whether the player uses the screen rather than a keyboard. The page then shows a joystick and buttons, and doesn't talk about keys. */
export const usesTouch = (): boolean => touching;

function setTouch(on: boolean): void {
  touching = on;
  document.body.classList.toggle('touch', on);
}

/** Starts with what the device has, and follows what the player does: a tablet can have a keyboard. */
export function noticeTouch(): void {
  setTouch(matchMedia('(pointer: coarse)').matches);
  addEventListener('pointerdown', (e) => { if (e.pointerType === 'touch' && !touching) setTouch(true); }, true);
}

/** Called when a key that steers is pressed. */
export function noticeKeys(): void {
  if (touching) setTouch(false);
}
