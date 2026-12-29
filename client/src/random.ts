/** Repeatable random numbers from 0 to 1, so that the sky looks the same every time. */
export function seededRandom(seed: number): () => number {
  return () => {
    seed = (seed * 48271) % 2147483647;
    return seed / 2147483647;
  };
}
