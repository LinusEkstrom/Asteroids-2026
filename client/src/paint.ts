let restored = 0;

/** Goes up whenever the browser gives back a picture that it had lost. */
export const timesRestored = (): number => restored;

/**
 * Paints a picture again when the browser has lost it. That happens to all of them at once when the graphics driver
 * or the browser's graphics process restarts, and the browser then gives them back empty.
 */
export function onRestored(canvas: HTMLCanvasElement, again: () => void): void {
  canvas.addEventListener('contextrestored', () => {
    again();
    restored++;
  });
}

/** Paints a picture once in advance.
 * @param draw Can be called again later, and has to paint the same picture then. */
export function paint(width: number, height: number, draw: (ctx: CanvasRenderingContext2D) => void): HTMLCanvasElement {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const ctx = canvas.getContext('2d')!;
  draw(ctx);
  onRestored(canvas, () => {
    ctx.reset();
    draw(ctx);
  });
  return canvas;
}
