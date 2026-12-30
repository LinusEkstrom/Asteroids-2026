import { percent } from './base.ts';
import type { State, StationState, FighterState } from './protocol.ts';

export const STATION_NAME = 'Hermit Station';
/** The color of the station, its Stingers and what they fire. */
export const STATION_COLOR = '#ffd166';
const ANGRY_COLOR = '#ff5d4a';
/** World units, as in server/Game/Station.cs. */
export const SHIELD_RADIUS = 130;
export const HULL = 96;
/** Seconds from the warning until it is there. */
const ARRIVES = 30;

/** Draws the neutral station at (0, 0) of ctx: an old eight-sided hull with lit windows, docking arms, and guns on a rail around it. */
export function drawStation(ctx: CanvasRenderingContext2D, station: StationState, hit: boolean, now: number): void {
  const here = station.arrivesIn <= 0;
  const shield = station.shield / station.maxShield;
  const wear = 1 - station.health / station.maxHealth;
  ctx.save();
  if (here) drawShield(ctx, shield, hit, now);
  else ctx.globalAlpha = 0.15 + 0.45 * (1 - station.arrivesIn / ARRIVES) + 0.06 * Math.sin(now / 130);

  ctx.save();
  ctx.rotate(now / 26000);
  // Docking arms, with the light at the end of each.
  for (let i = 0; i < 4; i++) {
    ctx.save();
    ctx.rotate((i * Math.PI) / 2 + Math.PI / 8);
    ctx.fillStyle = '#4b4238';
    ctx.fillRect(60, -9, 38, 18);
    ctx.fillStyle = '#857257';
    ctx.fillRect(60, -9, 38, 4);
    ctx.fillStyle = '#2c2620';
    ctx.fillRect(94, -13, 9, 26);
    ctx.fillStyle = station.angry ? ANGRY_COLOR : STATION_COLOR;
    ctx.globalAlpha *= 0.5 + 0.5 * Math.sin(now / 300 + i * 1.6);
    circle(ctx, 99, 0, 3.5);
    ctx.fill();
    ctx.restore();
  }
  // The hull, one plate for each side.
  for (let i = 0; i < 8; i++) {
    const [from, to] = [(i * Math.PI) / 4, ((i + 1) * Math.PI) / 4];
    const light = 0.5 + 0.5 * Math.cos(from + Math.PI / 8 + now / 26000 + 2.2);
    ctx.fillStyle = mix([58, 49, 42], [168, 143, 108], light);
    ctx.strokeStyle = '#1c1814';
    ctx.lineWidth = 2.5;
    ctx.beginPath();
    ctx.moveTo(Math.cos(from) * 82, Math.sin(from) * 82);
    ctx.lineTo(Math.cos(to) * 82, Math.sin(to) * 82);
    ctx.lineTo(Math.cos(to) * 44, Math.sin(to) * 44);
    ctx.lineTo(Math.cos(from) * 44, Math.sin(from) * 44);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
    // Two windows in each. They go out one by one as it is damaged.
    for (const [j, off] of [-0.17, 0.17].entries()) {
      const turn = (from + to) / 2 + off;
      const dark = ((i * 2 + j) * 7) % 16 < wear * 16;
      ctx.save();
      ctx.translate(Math.cos(turn) * 62, Math.sin(turn) * 62);
      ctx.rotate(turn);
      ctx.fillStyle = dark ? '#191512' : STATION_COLOR;
      if (!dark) {
        ctx.shadowColor = STATION_COLOR;
        ctx.shadowBlur = 8;
      }
      ctx.fillRect(-7, -4, 14, 8);
      ctx.restore();
    }
  }
  ctx.restore();

  if (here && wear > 0) drawBurns(ctx, wear, now);

  // The rail, and the guns that run on it.
  ctx.strokeStyle = '#26211c';
  ctx.lineWidth = 7;
  circle(ctx, 0, 0, 88);
  ctx.stroke();
  ctx.strokeStyle = '#a58d6c';
  ctx.lineWidth = 2;
  ctx.stroke();
  if (here) for (const angle of station.guns) {
    ctx.save();
    ctx.rotate(angle);
    ctx.fillStyle = '#d9c19a';
    ctx.strokeStyle = '#1c1814';
    ctx.lineWidth = 2;
    ctx.fillRect(90, -4.5, 26, 9);
    ctx.strokeRect(90, -4.5, 26, 9);
    circle(ctx, 88, 0, 11);
    ctx.fill();
    ctx.stroke();
    ctx.fillStyle = station.angry ? ANGRY_COLOR : STATION_COLOR;
    circle(ctx, 88, 0, 4);
    ctx.fill();
    ctx.restore();
  }

  // The lamp in the middle turns red when it is angry.
  const lamp = station.angry ? ANGRY_COLOR : STATION_COLOR;
  const glow = ctx.createRadialGradient(0, 0, 4, 0, 0, 44);
  glow.addColorStop(0, '#fffbe8');
  glow.addColorStop(0.35, lamp);
  glow.addColorStop(1, '#241d18');
  ctx.fillStyle = glow;
  ctx.strokeStyle = '#1c1814';
  ctx.lineWidth = 3;
  circle(ctx, 0, 0, 38 + (station.angry ? 2 * Math.sin(now / 90) : 0));
  ctx.fill();
  ctx.stroke();
  if (hit && shield <= 0) {
    ctx.fillStyle = 'rgba(255, 255, 255, 0.35)';
    circle(ctx, 0, 0, HULL);
    ctx.fill();
  }
  ctx.restore();

  if (here) drawStationBars(ctx, station);
  ctx.save();
  ctx.textAlign = 'center';
  ctx.fillStyle = STATION_COLOR;
  ctx.font = '600 15px system-ui, sans-serif';
  ctx.fillText(STATION_NAME, 0, SHIELD_RADIUS + 22);
  ctx.fillStyle = '#b8c4d6';
  ctx.font = '13px system-ui, sans-serif';
  ctx.fillText(!here ? `Arrives in ${Math.ceil(station.arrivesIn)}` : station.angry ? 'Under attack, and angry' : 'Leaves you alone if you leave it alone', 0, SHIELD_RADIUS + 40);
  ctx.restore();
}

function drawShield(ctx: CanvasRenderingContext2D, shield: number, hit: boolean, now: number): void {
  if (shield <= 0) return;
  ctx.save();
  const dome = ctx.createRadialGradient(0, 0, 50, 0, 0, SHIELD_RADIUS);
  dome.addColorStop(0, 'rgba(255, 209, 102, 0)');
  dome.addColorStop(0.8, 'rgba(255, 209, 102, 0.07)');
  dome.addColorStop(1, hit ? 'rgba(255, 244, 214, 0.6)' : 'rgba(255, 209, 102, 0.3)');
  ctx.globalAlpha = 0.35 + 0.65 * shield;
  ctx.fillStyle = dome;
  circle(ctx, 0, 0, SHIELD_RADIUS);
  ctx.fill();
  // Pieces of a ring instead of a whole one, so that it doesn't look like the shield of a home base.
  ctx.strokeStyle = hit ? '#fff4d6' : STATION_COLOR;
  ctx.lineWidth = 2 + 3 * shield;
  for (let i = 0; i < 8; i++) {
    const from = (i * Math.PI) / 4 - now / 9000;
    ctx.beginPath();
    ctx.arc(0, 0, SHIELD_RADIUS, from, from + 0.62);
    ctx.stroke();
  }
  ctx.restore();
}

/** Fires on the hull, more of them the more it is damaged. */
function drawBurns(ctx: CanvasRenderingContext2D, wear: number, now: number): void {
  const fires = Math.ceil(wear * 6);
  for (let i = 0; i < fires; i++) {
    const turn = i * 2.4 + now / 26000;
    const [x, y] = [Math.cos(turn) * 62, Math.sin(turn) * 62];
    const size = 13 + 3 * Math.sin(now / 80 + i * 2);
    const flame = ctx.createRadialGradient(x, y, 1, x, y, size);
    flame.addColorStop(0, 'rgba(255, 240, 180, 0.95)');
    flame.addColorStop(0.4, 'rgba(255, 130, 40, 0.75)');
    flame.addColorStop(1, 'rgba(120, 30, 10, 0)');
    ctx.fillStyle = flame;
    circle(ctx, x, y, size);
    ctx.fill();
  }
}

function drawStationBars(ctx: CanvasRenderingContext2D, { shield, maxShield, health, maxHealth }: StationState): void {
  const width = 130;
  ctx.save();
  ctx.font = '600 11px system-ui, sans-serif';
  ctx.textBaseline = 'middle';
  for (const [i, [value, full, color]] of ([[shield, maxShield, '#58c8ff'], [health, maxHealth, health < maxHealth * 0.3 ? '#ff7f7f' : '#5fe08a']] as const).entries()) {
    const top = -SHIELD_RADIUS - 36 + i * 13;
    ctx.fillStyle = '#0a1020cc';
    ctx.fillRect(-width / 2, top, width, 8);
    ctx.fillStyle = color;
    ctx.fillRect(-width / 2, top, (width * value) / full, 8);
    ctx.fillText(percent(value, full), width / 2 + 7, top + 4.5);
  }
  ctx.restore();
}

/** Draws a Stinger at (0, 0) of ctx, turned the way it flies: a small dart with two hooked wings. */
export function drawStinger(ctx: CanvasRenderingContext2D, stinger: FighterState, angry: boolean, hit: boolean, now: number): void {
  const color = angry ? ANGRY_COLOR : STATION_COLOR;
  ctx.save();
  ctx.rotate(stinger.angle);
  const flame = 9 + 3 * Math.sin(now / 45 + stinger.id);
  const fire = ctx.createLinearGradient(-9, 0, -9 - flame, 0);
  fire.addColorStop(0, '#fff3c4');
  fire.addColorStop(1, 'rgba(255, 140, 50, 0)');
  ctx.fillStyle = fire;
  ctx.fillRect(-9 - flame, -2.5, flame, 5);
  ctx.fillStyle = hit ? '#ffffff' : '#8f7a5c';
  ctx.strokeStyle = '#1c1814';
  ctx.lineWidth = 1.5;
  for (const side of [-1, 1]) {
    ctx.beginPath();
    ctx.moveTo(4, 3 * side);
    ctx.lineTo(-6, 15 * side);
    ctx.lineTo(8, 11 * side);
    ctx.lineTo(-3, 15 * side);
    ctx.lineTo(-10, 4 * side);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
  }
  ctx.fillStyle = hit ? '#ffffff' : '#d9c19a';
  ctx.beginPath();
  ctx.moveTo(16, 0);
  ctx.lineTo(-2, 5);
  ctx.lineTo(-10, 3);
  ctx.lineTo(-10, -3);
  ctx.lineTo(-2, -5);
  ctx.closePath();
  ctx.fill();
  ctx.stroke();
  ctx.fillStyle = color;
  circle(ctx, 2, 0, 2.6);
  ctx.fill();
  ctx.restore();
}

/** A small eight-sided lamp at (0, 0) of ctx, to show the way to the station from the edge of the view. */
export function drawStationPointer(ctx: CanvasRenderingContext2D, station: StationState, now: number): void {
  ctx.fillStyle = '#2c2620';
  ctx.strokeStyle = STATION_COLOR;
  ctx.lineWidth = 2.5;
  ctx.beginPath();
  for (let i = 0; i < 8; i++) ctx.lineTo(Math.cos((i + 0.5) * Math.PI / 4) * 14, Math.sin((i + 0.5) * Math.PI / 4) * 14);
  ctx.closePath();
  ctx.fill();
  ctx.stroke();
  ctx.fillStyle = station.angry ? ANGRY_COLOR : STATION_COLOR;
  circle(ctx, 0, 0, station.arrivesIn > 0 ? 5 + 2 * Math.sin(now / 200) : 6);
  ctx.fill();
}

/** What to say when something happens with the station, or null. */
export function stationNews(before: Pick<State, 'station' | 'match'>, now: Pick<State, 'station' | 'match'>): string | null {
  if (now.match.phase !== 1) return null;
  const [was, is] = [before.station, now.station];
  if (!was && is) return `The ${STATION_NAME} arrives in 30 seconds. Follow the yellow lamp`;
  if (was && was.arrivesIn > 0 && is && is.arrivesIn <= 0) return `The ${STATION_NAME} is here. It belongs to nobody, and is full of good things`;
  if (was && was.shield > 0 && is && is.shield <= 0) return `The shield of the ${STATION_NAME} is down!`;
  if (was && !is) return `The ${STATION_NAME} is destroyed. Grab what flies out!`;
  return null;
}

function mix(dark: number[], light: number[], share: number): string {
  return `rgb(${dark.map((d, i) => Math.round(d + (light[i]! - d) * share)).join(', ')})`;
}

function circle(ctx: CanvasRenderingContext2D, x: number, y: number, radius: number): void {
  ctx.beginPath();
  ctx.arc(x, y, radius, 0, 2 * Math.PI);
}
