/** Everyone sees equally much of the world, 1600 by 900 units, but in the shape of their own window. */
const AREA = 1600 * 900;
/** Wider or taller than this and the same thing could be seen twice, or the background would run out. */
const MAX = { width: 2600, height: 1700 };

/** How much of the world to show in a window of this shape. Only extremely narrow or wide windows show less than others. */
export function viewFor(windowWidth: number, windowHeight: number): { width: number; height: number } {
  const shape = Math.max(1, windowWidth) / Math.max(1, windowHeight);
  const width = Math.min(Math.sqrt(AREA * shape), MAX.width, MAX.height * shape);
  return { width, height: width / shape };
}
