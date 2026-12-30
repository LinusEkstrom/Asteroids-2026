import type { MonsterState, ShipState, State } from './protocol.ts';
import { delta } from './wrap.ts';

/** What is needed to draw a monster. The body is relative to its head. */
export type MonsterLook = Pick<MonsterState, 'angle' | 'age'> & { body: [number, number][]; hit: boolean };

/** Radius from the middle of the head to where a health bar fits. */
export const WORM_REACH = 30;

/** Draws a rock worm with its head at (0, 0) of ctx. It is drawn from the tail so that each ring lies over the one behind it. */
export function drawWorm(ctx: CanvasRenderingContext2D, { angle, age, body, hit }: MonsterLook, now: number): void {
  const emerging = Math.min(1, 0.4 + age);
  for (let i = body.length - 1; i > 0; i--) {
    const [x, y] = body[i]!;
    const [aheadX, aheadY] = body[i - 1]!;
    const taper = 1 - Math.max(0, i - body.length + 4) * 0.17;
    const radius = 17 * taper * emerging;
    ctx.save();
    ctx.translate(x, y);
    ctx.rotate(Math.atan2(aheadY - y, aheadX - x));
    // Light from inside shows between the plates, and runs along the body.
    const pulse = 0.55 + 0.45 * Math.sin(now / 160 + i * 0.9);
    ctx.fillStyle = `rgba(255, 140, 40, ${0.35 + 0.5 * pulse})`;
    ctx.beginPath();
    ctx.ellipse(0, 0, radius * 0.85, radius * 0.92, 0, 0, 2 * Math.PI);
    ctx.fill();
    const shell = ctx.createLinearGradient(0, -radius, 0, radius);
    shell.addColorStop(0, hit ? '#ffe9d0' : '#5c4a52');
    shell.addColorStop(0.45, hit ? '#ffffff' : '#a98a80');
    shell.addColorStop(1, hit ? '#ffd9b0' : '#33262f');
    ctx.fillStyle = shell;
    ctx.strokeStyle = 'rgba(20, 10, 14, 0.9)';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.ellipse(-radius * 0.12, 0, radius * 0.62, radius, 0, 0, 2 * Math.PI);
    ctx.fill();
    ctx.stroke();
    // A spike on each side.
    ctx.fillStyle = hit ? '#ffffff' : '#d9c3a5';
    for (const side of [-1, 1]) {
      ctx.beginPath();
      ctx.moveTo(4 * taper, side * radius * 0.86);
      ctx.lineTo(-9 * taper, side * (radius + 8 * taper));
      ctx.lineTo(-6 * taper, side * radius * 0.8);
      ctx.fill();
    }
    ctx.restore();
  }

  ctx.save();
  ctx.rotate(angle);
  ctx.scale(emerging, emerging);
  const jaw = 0.32 + 0.24 * Math.sin(now / 130);
  const glow = ctx.createRadialGradient(10, 0, 2, 10, 0, 44);
  glow.addColorStop(0, 'rgba(255, 150, 50, 0.55)');
  glow.addColorStop(1, 'rgba(255, 110, 20, 0)');
  ctx.fillStyle = glow;
  ctx.fillRect(-36, -46, 92, 92);
  // Pincers that open and close.
  ctx.fillStyle = hit ? '#ffffff' : '#e8d5b5';
  ctx.strokeStyle = 'rgba(20, 10, 14, 0.9)';
  ctx.lineWidth = 1.5;
  for (const side of [-1, 1]) {
    ctx.save();
    ctx.translate(12, side * 11);
    ctx.rotate(side * jaw);
    ctx.beginPath();
    ctx.moveTo(-2, side * -5);
    ctx.quadraticCurveTo(18, side * 6, 25, side * -9);
    ctx.quadraticCurveTo(12, side * -5, 4, side * -7);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
    ctx.restore();
  }
  const head = ctx.createRadialGradient(-5, -8, 3, 0, 0, 24);
  head.addColorStop(0, hit ? '#ffffff' : '#c7a596');
  head.addColorStop(0.6, hit ? '#ffe9d0' : '#7c5f60');
  head.addColorStop(1, hit ? '#ffd9b0' : '#3a2a33');
  ctx.fillStyle = head;
  ctx.beginPath();
  ctx.ellipse(0, 0, 21, 19, 0, 0, 2 * Math.PI);
  ctx.fill();
  ctx.stroke();
  // The mouth is a furnace.
  ctx.fillStyle = '#ff7a1e';
  ctx.beginPath();
  ctx.ellipse(14, 0, 5, 9 + jaw * 5, 0, 0, 2 * Math.PI);
  ctx.fill();
  ctx.fillStyle = '#ffe08a';
  ctx.beginPath();
  ctx.ellipse(15, 0, 2.5, 5 + jaw * 4, 0, 0, 2 * Math.PI);
  ctx.fill();
  for (const [x, y, size] of [[4, 10, 3.4], [4, -10, 3.4], [-4, 11, 2.2], [-4, -11, 2.2]] as const) {
    ctx.fillStyle = '#170a10';
    ctx.beginPath();
    ctx.arc(x, y, size + 1, 0, 2 * Math.PI);
    ctx.fill();
    ctx.fillStyle = '#ffd34d';
    ctx.beginPath();
    ctx.arc(x + 0.6, y, size * 0.7, 0, 2 * Math.PI);
    ctx.fill();
  }
  ctx.restore();
}

/** In the order of the server. */
export const [WORM, MOTH, RAY, KRAKEN, GULPER] = [0, 1, 2, 3, 4];

/** How far below the middle of each kind its health bar fits. */
export const REACH = [WORM_REACH, 16, 30, 84, 78];

/** Draws a glow moth at (0, 0) of ctx, with a light that everyone can see in the dark. */
export function drawMoth(ctx: CanvasRenderingContext2D, { angle, age, hit }: { angle: number; age: number; hit: boolean }, id: number, now: number): void {
  const grown = Math.min(1, 0.3 + age);
  const flap = 0.55 + 0.45 * Math.sin(now / 38 + id * 2);
  ctx.save();
  ctx.scale(grown, grown);
  const glow = ctx.createRadialGradient(0, 0, 1, 0, 0, 30);
  glow.addColorStop(0, 'rgba(110, 255, 214, 0.55)');
  glow.addColorStop(1, 'rgba(60, 220, 190, 0)');
  ctx.fillStyle = glow;
  ctx.fillRect(-30, -30, 60, 60);
  ctx.rotate(angle);
  for (const side of [-1, 1]) {
    ctx.save();
    ctx.scale(1, side * flap);
    ctx.fillStyle = hit ? '#ffffff' : 'rgba(120, 245, 215, 0.85)';
    ctx.strokeStyle = 'rgba(8, 50, 48, 0.9)';
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.moveTo(4, 1);
    ctx.bezierCurveTo(12, 10, 8, 21, -1, 19);
    ctx.bezierCurveTo(-4, 17, -4, 14, -5, 12);
    ctx.bezierCurveTo(-13, 17, -15, 7, -5, 1);
    ctx.fill();
    ctx.stroke();
    ctx.fillStyle = '#ffe27a';
    ctx.beginPath();
    ctx.arc(2, 12, 2.6, 0, 2 * Math.PI);
    ctx.fill();
    ctx.restore();
  }
  ctx.fillStyle = hit ? '#ffffff' : '#17403f';
  ctx.beginPath();
  ctx.ellipse(-1, 0, 9, 3.2, 0, 0, 2 * Math.PI);
  ctx.fill();
  ctx.strokeStyle = '#9ff7dd';
  ctx.lineWidth = 1.2;
  ctx.beginPath();
  for (const side of [-1, 1]) {
    ctx.moveTo(7, side);
    ctx.quadraticCurveTo(12, side * 2, 14, side * 6);
  }
  ctx.stroke();
  ctx.restore();
}

/** Seconds that a spot of a ray's trail burns, as in server/Game/CoinRay.cs. */
const BURNS = 2.5;

/** A burning spot at (0, 0) of ctx. */
export function drawEmber(ctx: CanvasRenderingContext2D, age: number, now: number, seed: number): void {
  const left = Math.max(0, 1 - age / BURNS);
  const radius = (13 + 5 * Math.sin(now / 70 + seed * 1.7)) * (0.5 + 0.5 * left);
  ctx.save();
  ctx.globalCompositeOperation = 'lighter';
  const fire = ctx.createRadialGradient(0, 0, 0, 0, 0, radius * 1.5);
  fire.addColorStop(0, `rgba(255, 236, 150, ${0.85 * left})`);
  fire.addColorStop(0.4, `rgba(255, 140, 30, ${0.6 * left})`);
  fire.addColorStop(1, 'rgba(255, 60, 0, 0)');
  ctx.fillStyle = fire;
  ctx.fillRect(-radius * 1.5, -radius * 1.5, radius * 3, radius * 3);
  ctx.restore();
}

/** Draws a coin ray at (0, 0) of ctx: a golden manta that slowly beats its wings. */
export function drawRay(ctx: CanvasRenderingContext2D, { angle, age, hit }: { angle: number; age: number; hit: boolean }, now: number): void {
  const beat = 0.86 + 0.14 * Math.sin(now / 260);
  ctx.save();
  ctx.globalAlpha = Math.min(1, age);
  ctx.rotate(angle);
  ctx.strokeStyle = hit ? '#ffffff' : '#b98420';
  ctx.lineWidth = 3;
  ctx.lineCap = 'round';
  ctx.beginPath();
  ctx.moveTo(-18, 0);
  ctx.quadraticCurveTo(-38, 8 * Math.sin(now / 200), -62, 10 * Math.sin(now / 200 - 1));
  ctx.stroke();
  ctx.scale(1, beat);
  const skin = ctx.createRadialGradient(4, 0, 3, 0, 0, 44);
  skin.addColorStop(0, hit ? '#ffffff' : '#ffe58a');
  skin.addColorStop(0.45, hit ? '#fff4cf' : '#d99a26');
  skin.addColorStop(1, hit ? '#ffe9b0' : '#6b3f12');
  ctx.fillStyle = skin;
  ctx.strokeStyle = 'rgba(255, 226, 140, 0.8)';
  ctx.lineWidth = 1.5;
  ctx.beginPath();
  ctx.moveTo(24, 5);
  ctx.quadraticCurveTo(20, 0, 24, -5);
  ctx.quadraticCurveTo(16, -18, -8, -44);
  ctx.quadraticCurveTo(-8, -18, -22, 0);
  ctx.quadraticCurveTo(-8, 18, -8, 44);
  ctx.quadraticCurveTo(16, 18, 24, 5);
  ctx.fill();
  ctx.stroke();
  // Coins that it has swallowed shimmer on its back.
  for (const [i, [x, y]] of ([[2, -13], [2, 13], [-8, 0], [-4, -25], [-4, 25]] as const).entries()) {
    ctx.fillStyle = `rgba(255, 246, 190, ${0.45 + 0.4 * Math.sin(now / 240 + i * 1.3)})`;
    ctx.beginPath();
    ctx.arc(x, y, 3.6, 0, 2 * Math.PI);
    ctx.fill();
  }
  ctx.fillStyle = '#1c0f04';
  for (const side of [-1, 1]) {
    ctx.beginPath();
    ctx.arc(16, side * 8, 2.4, 0, 2 * Math.PI);
    ctx.fill();
  }
  ctx.restore();
}

/** As in server/Game/StarKraken.cs. */
const [WARNING, LIFETIME] = [0.9, 1.4];

/** Draws the Star Kraken at (0, 0) of ctx. Before it wakes up it only shows as a whirl. */
export function drawKraken(ctx: CanvasRenderingContext2D, { age, wakesIn, strikes, hit }: Pick<MonsterState, 'age' | 'wakesIn' | 'strikes'> & { hit: boolean }, now: number): void {
  const awake = wakesIn <= 0;
  ctx.save();
  const whirl = ctx.createRadialGradient(0, 0, 10, 0, 0, 170);
  whirl.addColorStop(0, 'rgba(150, 70, 255, 0.55)');
  whirl.addColorStop(1, 'rgba(90, 30, 200, 0)');
  ctx.fillStyle = whirl;
  ctx.fillRect(-170, -170, 340, 340);
  if (!awake) {
    ctx.strokeStyle = 'rgba(214, 170, 255, 0.7)';
    ctx.lineWidth = 3;
    for (let arm = 0; arm < 3; arm++) {
      ctx.beginPath();
      for (let i = 0; i < 40; i++) {
        const turn = (arm / 3) * 2 * Math.PI + i * 0.13 - now / 500;
        ctx.lineTo(Math.cos(turn) * i * 3.4, Math.sin(turn) * i * 3.4);
      }
      ctx.stroke();
    }
    ctx.globalAlpha = 0.15 + 0.35 * Math.min(1, age / 30);
  }

  if (awake) for (const strike of strikes) if (strike.age < WARNING) {
    // Where the arm is about to strike.
    const soon = strike.age / WARNING;
    ctx.save();
    ctx.rotate(strike.angle);
    const lane = ctx.createLinearGradient(0, 0, strike.length, 0);
    lane.addColorStop(0, `rgba(255, 70, 120, ${0.15 + 0.4 * soon})`);
    lane.addColorStop(1, `rgba(255, 70, 120, ${0.08 + 0.3 * soon})`);
    ctx.fillStyle = lane;
    ctx.fillRect(40, -22, strike.length - 40, 44);
    ctx.strokeStyle = `rgba(255, 150, 180, ${0.4 + 0.5 * soon})`;
    ctx.lineWidth = 1.5;
    ctx.setLineDash([10, 8]);
    ctx.strokeRect(40, -22, strike.length - 40, 44);
    ctx.restore();
  }

  for (let i = 0; i < 9; i++) drawArm(ctx, (i / 9) * 2 * Math.PI + 0.2 * Math.sin(now / 900 + i), 125 + 18 * Math.sin(now / 700 + i * 2), 13, 0.5, now + i * 700, hit);
  if (awake) for (const { angle, length, age: old } of strikes) {
    if (old < WARNING) continue;
    const t = (old - WARNING) / (LIFETIME - WARNING);
    // Out in a flash, and slowly back.
    const out = t < 0.15 ? t / 0.15 : 1 - ((t - 0.15) / 0.85) ** 2;
    drawArm(ctx, angle, Math.max(60, length * out), 21, 0.12, now * 2, hit);
  }

  const head = ctx.createRadialGradient(-16, -20, 6, 0, 0, 66);
  head.addColorStop(0, hit ? '#ffffff' : '#c79bff');
  head.addColorStop(0.55, hit ? '#f0dcff' : '#6d35c9');
  head.addColorStop(1, hit ? '#d7b0ff' : '#28104f');
  ctx.fillStyle = head;
  ctx.strokeStyle = 'rgba(224, 190, 255, 0.8)';
  ctx.lineWidth = 2.5;
  ctx.beginPath();
  for (let i = 0; i < 36; i++) {
    const turn = (i / 36) * 2 * Math.PI;
    const reach = 58 + 6 * Math.cos(turn * 9) + 2 * Math.sin(now / 400);
    ctx.lineTo(Math.cos(turn) * reach, Math.sin(turn) * reach);
  }
  ctx.closePath();
  ctx.fill();
  ctx.stroke();
  // One big eye that is a star, and smaller ones around it.
  ctx.fillStyle = '#12041f';
  ctx.beginPath();
  ctx.arc(0, 0, 27, 0, 2 * Math.PI);
  ctx.fill();
  if (awake) {
    ctx.fillStyle = '#ffdf6b';
    ctx.beginPath();
    for (let i = 0; i < 10; i++) {
      const turn = (i / 10) * 2 * Math.PI + now / 2500;
      const reach = i % 2 === 0 ? 22 + 2 * Math.sin(now / 180) : 9;
      ctx.lineTo(Math.cos(turn) * reach, Math.sin(turn) * reach);
    }
    ctx.fill();
    ctx.fillStyle = '#12041f';
    ctx.beginPath();
    ctx.arc(0, 0, 5, 0, 2 * Math.PI);
    ctx.fill();
  }
  for (let i = 0; i < 6; i++) {
    const turn = (i / 6) * 2 * Math.PI + 0.3;
    ctx.fillStyle = awake ? '#ff7ab0' : '#40205f';
    ctx.beginPath();
    ctx.arc(Math.cos(turn) * 41, Math.sin(turn) * 41, 4.5, 0, 2 * Math.PI);
    ctx.fill();
  }
  ctx.restore();
}

/** One arm from the middle outwards, thinner towards the tip, with suckers. */
function drawArm(ctx: CanvasRenderingContext2D, angle: number, length: number, thickness: number, bend: number, now: number, hit: boolean): void {
  ctx.save();
  ctx.rotate(angle);
  const joints = Math.max(12, Math.round(length / 9));
  const at = (i: number) => {
    const t = i / joints;
    return [t * length, Math.sin(now / 420 + t * 4) * bend * 60 * t * t] as const;
  };
  for (const [color, grow] of [['#1d0b3a', 2], [hit ? '#f0dcff' : '#7d43dd', 0]] as const) {
    ctx.fillStyle = color;
    ctx.beginPath();
    for (let i = 0; i <= joints; i++) {
      const [x, y] = at(i);
      ctx.lineTo(x, y - (thickness * (1 - i / joints) + 2 + grow));
    }
    for (let i = joints; i >= 0; i--) {
      const [x, y] = at(i);
      ctx.lineTo(x, y + thickness * (1 - i / joints) + 2 + grow);
    }
    ctx.fill();
  }
  ctx.fillStyle = 'rgba(255, 170, 214, 0.85)';
  for (let i = Math.ceil((55 / length) * joints); i < joints; i += 2) {
    const [x, y] = at(i);
    const size = thickness * (1 - i / joints);
    ctx.beginPath();
    ctx.arc(x, y + size * 0.4, Math.max(1, size * 0.3), 0, 2 * Math.PI);
    ctx.fill();
  }
  ctx.restore();
}

/** Draws how far the Gravity Gulper pulls, with streaks that are sucked towards its middle at (0, 0) of ctx. */
export function drawPull(ctx: CanvasRenderingContext2D, { size, reach }: Pick<MonsterState, 'size' | 'reach'>, now: number): void {
  ctx.save();
  const dark = ctx.createRadialGradient(0, 0, size, 0, 0, reach);
  dark.addColorStop(0, 'rgba(190, 30, 70, 0.34)');
  dark.addColorStop(0.45, 'rgba(120, 20, 60, 0.14)');
  dark.addColorStop(1, 'rgba(90, 10, 50, 0.03)');
  ctx.fillStyle = dark;
  ctx.beginPath();
  ctx.arc(0, 0, reach, 0, 2 * Math.PI);
  ctx.fill();
  ctx.strokeStyle = 'rgba(255, 120, 140, 0.6)';
  ctx.lineWidth = 2;
  ctx.setLineDash([4, 12]);
  ctx.lineDashOffset = now / 90;
  ctx.stroke();
  ctx.setLineDash([]);
  ctx.lineCap = 'round';
  for (let i = 0; i < 46; i++) {
    // Each starts somewhere on the edge and falls faster and faster.
    const fall = (now / 2600 + Math.abs(Math.sin(i * 12.9) * 437.5)) % 1;
    const at = (part: number) => {
      const distance = size + (reach - size) * (1 - part ** 2.2);
      const turn = i * 2.4 + part * 1.1;
      return [Math.cos(turn) * distance, Math.sin(turn) * distance] as const;
    };
    ctx.strokeStyle = `rgba(255, 176, 170, ${0.5 * Math.sin(Math.PI * fall)})`;
    ctx.lineWidth = 1 + fall * 1.4;
    ctx.beginPath();
    ctx.moveTo(...at(fall));
    ctx.lineTo(...at(Math.max(0, fall - 0.035)));
    ctx.stroke();
  }
  ctx.restore();
}

/** Draws the Gravity Gulper at (0, 0) of ctx: a ball of old rocks around a throat with rings of teeth. Before it wakes up its mouth is shut. */
export function drawGulper(ctx: CanvasRenderingContext2D, { age, wakesIn, size, hit }: Pick<MonsterState, 'age' | 'wakesIn' | 'size'> & { hit: boolean }, now: number): void {
  const awake = wakesIn <= 0;
  const open = awake ? 0.94 + 0.06 * Math.sin(now / 420) : 0.12;
  ctx.save();
  if (!awake) ctx.globalAlpha = 0.35 + 0.5 * Math.min(1, age / 30);
  ctx.scale(size / 52, size / 52);
  // A crust of rocks that got stuck on their way in.
  const lump = (i: number) => 1 + 0.5 * Math.sin(i * 7.3);
  for (let i = 0; i < 17; i++) {
    const turn = (i / 17) * 2 * Math.PI;
    const [x, y, radius] = [Math.cos(turn) * 55, Math.sin(turn) * 55, 11 + 4 * lump(i)];
    const stone = ctx.createRadialGradient(x - radius * 0.4, y - radius * 0.5, 1, x, y, radius);
    stone.addColorStop(0, hit ? '#d3d8e8' : '#8c93a8');
    stone.addColorStop(1, hit ? '#6a5468' : '#2b2f42');
    ctx.fillStyle = stone;
    ctx.strokeStyle = 'rgba(8, 8, 18, 0.9)';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    for (let corner = 0; corner < 8; corner++) {
      const around = (corner / 8) * 2 * Math.PI + i;
      const out = radius * (0.86 + 0.14 * Math.sin(corner * 5 + i * 3));
      ctx.lineTo(x + Math.cos(around) * out, y + Math.sin(around) * out);
    }
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
  }
  // Lips, and then the throat, darker the farther in.
  const lips = ctx.createRadialGradient(0, 0, 34, 0, 0, 56);
  lips.addColorStop(0, hit ? '#c23a5e' : '#7d1838');
  lips.addColorStop(0.6, hit ? '#ffa3b4' : '#d8496a');
  lips.addColorStop(1, hit ? '#a8405c' : '#4a0f28');
  ctx.fillStyle = lips;
  ctx.beginPath();
  for (let i = 0; i < 60; i++) {
    const turn = (i / 60) * 2 * Math.PI;
    const out = 53 + 1.8 * Math.sin(turn * 10 + now / 500);
    ctx.lineTo(Math.cos(turn) * out, Math.sin(turn) * out);
  }
  ctx.closePath();
  ctx.fill();
  ctx.save();
  ctx.scale(open, open);
  const throat = ctx.createRadialGradient(0, 0, 3, 0, 0, 45);
  throat.addColorStop(0, '#000000');
  throat.addColorStop(0.35, '#1a0310');
  throat.addColorStop(1, '#8a1636');
  ctx.fillStyle = throat;
  ctx.beginPath();
  ctx.arc(0, 0, 45, 0, 2 * Math.PI);
  ctx.fill();
  // Three rings of teeth that point inwards and turn against each other.
  for (const [ring, [from, length, count]] of ([[46, 17, 18], [31, 11, 13], [19, 7, 9]] as const).entries()) {
    const spin = (now / (5200 - ring * 1300)) * (ring % 2 === 0 ? 1 : -1);
    const bite = length * (0.88 + 0.12 * Math.sin(now / 240 + ring * 1.8));
    ctx.fillStyle = hit ? '#ffffff' : ['#fbf1d6', '#dcc9a4', '#a68c72'][ring]!;
    ctx.strokeStyle = 'rgba(48, 6, 20, 0.85)';
    ctx.lineWidth = 1;
    for (let i = 0; i < count; i++) {
      const turn = (i / count) * 2 * Math.PI + spin;
      const half = (Math.PI / count) * 0.78;
      const tip = from - bite * (i % 2 === 0 ? 1 : 0.78);
      ctx.beginPath();
      ctx.moveTo(Math.cos(turn - half) * from, Math.sin(turn - half) * from);
      ctx.quadraticCurveTo(Math.cos(turn - half * 0.3) * (from - bite * 0.5), Math.sin(turn - half * 0.3) * (from - bite * 0.5), Math.cos(turn + half * 0.35) * tip, Math.sin(turn + half * 0.35) * tip);
      ctx.lineTo(Math.cos(turn + half) * from, Math.sin(turn + half) * from);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
    }
  }
  ctx.restore();
  // Small eyes between the stones, that blink one at a time.
  for (let i = 0; i < 7; i++) {
    const turn = (i / 7) * 2 * Math.PI + 0.4;
    const shut = !awake || Math.sin(now / 700 + i * 2.1) > 0.96;
    ctx.save();
    ctx.translate(Math.cos(turn) * 60, Math.sin(turn) * 60);
    ctx.rotate(turn);
    ctx.fillStyle = '#10121c';
    ctx.beginPath();
    ctx.arc(0, 0, 6.5, 0, 2 * Math.PI);
    ctx.fill();
    ctx.fillStyle = '#b6ff5c';
    ctx.beginPath();
    ctx.ellipse(0, 0, shut ? 0.8 : 4.6, 4.6, 0, 0, 2 * Math.PI);
    ctx.fill();
    if (!shut) {
      ctx.fillStyle = '#10121c';
      ctx.beginPath();
      ctx.ellipse(1.2 * Math.sin(now / 900 + i), 1.2 * Math.cos(now / 900 + i), 1.3, 3, 0, 0, 2 * Math.PI);
      ctx.fill();
    }
    ctx.restore();
  }
  ctx.restore();
}

/** Whether the Gravity Gulper pulls at a ship. */
export function isPulled(ship: Pick<ShipState, 'x' | 'y' | 'health' | 'inBase' | 'ghost' | 'protectedFor'>, monsters: MonsterState[], world: { width: number; height: number }): boolean {
  if (ship.health <= 0 || ship.inBase || ship.ghost || ship.protectedFor > 0) return false;
  return monsters.some((m) => m.reach > 0 && m.wakesIn <= 0 && !m.frozen && Math.hypot(delta(m.x, ship.x, world.width), delta(m.y, ship.y, world.height)) < m.reach);
}

/** What to say when something happens with the Gravity Gulper, or null. */
export function gulperNews(before: Pick<State, 'monsters' | 'match'>, now: Pick<State, 'monsters' | 'match'>): string | null {
  if (now.match.phase !== 1) return null;
  const [was, is] = [before, now].map((s) => s.monsters.find((m) => m.kind === GULPER));
  if (!was && is) return 'The Gravity Gulper wakes in 30 seconds. Follow the red mouth';
  if (was && was.wakesIn > 0 && is && is.wakesIn <= 0) return 'The Gravity Gulper is awake! Shoot it from far away';
  if (was && !is) return 'The Gravity Gulper is beaten, and everything it swallowed flies out';
  return null;
}

/** What to say when something happens with the Star Kraken, or null. */
export function krakenNews(before: Pick<State, 'monsters' | 'bases'>, now: Pick<State, 'monsters' | 'bases'>, side: number): string | null {
  const [was, is] = [before, now].map((s) => s.monsters.find((m) => m.kind === KRAKEN));
  if (!was && is) return 'The Star Kraken wakes in 30 seconds. Follow the purple star';
  if (was && was.wakesIn > 0 && is && is.wakesIn <= 0) return 'The Star Kraken is awake!';
  if (was && !is) {
    if (now.bases[1 - side]!.weakFor > before.bases[1 - side]!.weakFor) return 'Your team beat the Star Kraken: 50 coins each, and double damage to the other base';
    if (now.bases[side]!.weakFor > before.bases[side]!.weakFor) return 'The other team beat the Star Kraken. Your base takes double damage for a while';
  }
  return null;
}
