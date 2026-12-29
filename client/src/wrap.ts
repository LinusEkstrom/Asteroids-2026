// The world's opposite edges are joined. server/Game/WrapMath.cs holds the same two
// functions; testcases/wrap.json checks both.

/** Moves a coordinate back into the range [0, size). */
export function wrap(value: number, size: number): number {
  let wrapped = value % size;
  if (wrapped < 0) wrapped += size;
  // A tiny negative value plus size can round up to size itself.
  return wrapped >= size ? 0 : wrapped;
}

/** Shortest signed distance from a to b, going across an edge if that is closer. */
export function delta(a: number, b: number, size: number): number {
  const d = b - a;
  return d - size * Math.floor(d / size + 0.5);
}
