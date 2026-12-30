import { drawShip } from './ships.ts';

/** Drawings of 48 by 48. The colors are those of the power-ups with the same weapon. */
const ICONS = {
  fire: ['#ffffff', '<circle cx="24" cy="24" r="13"/><path d="M24 4v10M24 34v10M4 24h10M34 24h10"/>'],
  dash: ['currentColor', '<path d="M9 10l14 14-14 14M25 10l14 14-14 14"/>'],
  ghost: ['currentColor', '<path d="M10 42V22a14 14 0 0 1 28 0v20l-5-4-4.500 4-4.500-4-4.500 4-4.500-4z"/><path d="M19 22v1M29 22v1"/>'],
  pack: ['currentColor', '<path d="M24 5l16 6v11c0 10-7 17-16 21C15 39 8 32 8 22V11z"/><path d="M24 16v14M17 23h14"/>'],
  umbrella: ['currentColor', '<path d="M5 25a19 19 0 0 1 38 0zM24 25v13a4 4 0 0 0 8 0"/>'],
  magnet: ['currentColor', '<path d="M10 8v16a14 14 0 0 0 28 0V8M10 15h8M30 15h8M18 8v16a6 6 0 0 0 12 0V8"/>'],
  hole: ['currentColor', '<circle cx="24" cy="24" r="6" fill="currentColor"/><path d="M24 7a17 17 0 0 1 17 17M24 41A17 17 0 0 1 7 24"/>'],
  rock: ['currentColor', '<path d="M17 14l13-4 10 9-2 14-13 6-12-8zM4 18h6M4 28h5"/>'],
  shower: ['currentColor', '<path d="M8 24h4M15 13l3 3M15 35l3-3"/><g fill="currentColor"><circle cx="38" cy="24" r="4"/><circle cx="30" cy="9" r="4"/><circle cx="30" cy="39" r="4"/></g>'],
  whistle: ['currentColor', '<circle cx="17" cy="29" r="11"/><path d="M17 18h26v9H27M20 6v5M29 6l-2 5"/>'],
  friend: ['currentColor', '<path d="M24 41C8 29 6 22 7 17c2-9 13-10 17-1 4-9 15-8 17 1 1 5-1 12-17 24z"/>'],
  shop: ['currentColor', '<path d="M6 8h6l5 22h20l4-16H14"/><circle cx="20" cy="39" r="2.500"/><circle cx="34" cy="39" r="2.500"/>'],
  grow: ['currentColor', '<path d="M18 7H7v11M30 7h11v11M18 41H7V30M30 41h11V30"/>'],
  shrink: ['currentColor', '<path d="M7 18h11V7M41 18H30V7M7 30h11v11M41 30H30v11"/>'],
  soundOn: ['currentColor', '<path d="M6 18h8l11-9v30l-11-9H6zM32 17a10 10 0 0 1 0 14M37 11a18 18 0 0 1 0 26"/>'],
  soundOff: ['currentColor', '<path d="M6 18h8l11-9v30l-11-9H6zM32 18l11 12M43 18L32 30"/>'],
  close: ['currentColor', '<path d="M12 12l24 24M36 12L12 36"/>'],
  basic: ['#e8eefa', '<path d="M8 24h5M21 24h6M35 24h5" stroke-width="5"/>'],
  heavy: ['#ff9b4a', '<g fill="currentColor" stroke="none"><circle cx="24" cy="11" r="6"/><circle cx="24" cy="24" r="6" opacity=".7"/><circle cx="24" cy="37" r="6" opacity=".4"/></g>'],
  laser: ['#c77dff', '<path d="M6 42L42 6" stroke-width="9"/><path d="M6 42L42 6" stroke="#fff" stroke-width="3.500"/>'],
  missile: ['#ff5d7d', '<path d="M42 6c-12 0-20 5-26 14l12 12c9-6 14-14 14-26z" fill="currentColor" stroke="none"/><path d="M16 20l-9 3 7 5M28 32l-3 9-5-7" stroke-width="3.500"/><path d="M14 34l-8 8" stroke="#ffb347" stroke-width="5"/><circle cx="31" cy="17" r="3.500" fill="#fff" stroke="none"/>'],
  cluster: ['#ffe03d', '<g fill="currentColor" stroke="none"><circle cx="24" cy="24" r="8"/><circle cx="24" cy="6" r="4"/><circle cx="41" cy="18" r="4"/><circle cx="35" cy="39" r="4"/><circle cx="13" cy="39" r="4"/><circle cx="7" cy="18" r="4"/></g>'],
  repair: ['#5fe08a', '<path d="M24 8v32M8 24h32" stroke-width="11" stroke-linecap="butt"/>'],
  shield: ['#58c8ff', '<path d="M24 4l17 6v12c0 11-7 18-17 22C14 40 7 33 7 22V10z" fill="currentColor" stroke="none"/>'],
  baseRepair: ['#5fe08a', '<path d="M6 24L24 8l18 16v17H6z" fill="currentColor" stroke="none"/><path d="M24 22v14M17 29h14" stroke="#101a2c" stroke-width="4.500"/>'],
  baseShield: ['#58c8ff', '<circle cx="24" cy="24" r="19" stroke-width="5"/><path d="M13 26l11-10 11 10v8H13z" fill="currentColor" stroke="none"/>'],
  drones: ['#6ff0c0', '<path d="M12 12l24 24M36 12L12 36"/><circle cx="24" cy="24" r="7" fill="currentColor"/><g stroke-width="3"><circle cx="11" cy="11" r="7"/><circle cx="37" cy="11" r="7"/><circle cx="11" cy="37" r="7"/><circle cx="37" cy="37" r="7"/></g>'],
  gun: ['#ffb45e', '<circle cx="17" cy="31" r="11" fill="currentColor" stroke="none"/><path d="M20 28L41 7" stroke-width="7"/>'],
} as const;
export type IconName = keyof typeof ICONS;

/** In the order of the keys 1 to 5. */
export const WEAPON_ICONS: IconName[] = ['basic', 'heavy', 'laser', 'missile', 'cluster'];

/** The skill and the big skill of each hero, in the order of HEROES. */
export const SKILL_ICONS: [IconName, IconName][] = [['dash', 'ghost'], ['pack', 'umbrella'], ['magnet', 'hole'], ['rock', 'shower'], ['whistle', 'friend']];

export function icon(name: IconName): SVGElement {
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  const [color, drawing] = ICONS[name];
  for (const [key, value] of Object.entries({ viewBox: '0 0 48 48', color, fill: 'none', stroke: 'currentColor', 'stroke-width': '4', 'stroke-linecap': 'round', 'stroke-linejoin': 'round', 'aria-hidden': 'true' })) {
    if (value !== 'currentColor' || key === 'stroke') svg.setAttribute(key, value);
  }
  svg.innerHTML = drawing;
  return svg;
}

const SHIP_SIZE = 150;

/** Draws a kind of ship the way it looks in the game, pointing up. */
export function paintShip(canvas: HTMLCanvasElement, level: number, color: number, hero: number): void {
  canvas.width = canvas.height = SHIP_SIZE;
  const ctx = canvas.getContext('2d')!;
  const size = [2.5, 2.2, 1.9][level]!;
  ctx.translate(SHIP_SIZE / 2, SHIP_SIZE / 2 + 5);
  ctx.scale(size, size);
  ctx.rotate(-Math.PI / 2);
  drawShip(ctx, { level, color, hero, thrust: false, brake: false, shield: 0, hit: false, shieldHit: false, shieldUp: false, protectedFor: 0, dashing: false, heroLevel: 1, ghost: false }, 0);
}
