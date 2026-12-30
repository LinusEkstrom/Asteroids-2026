import type { RockState } from './protocol.ts';
import { paint } from './paint.ts';
import { seededRandom } from './random.ts';

/** From huge to tiny, as in server/Game/Rock.cs. */
export const ROCK_RADIUS = [60, 35, 18, 9];

const VARIANTS = 6;
/** Pixels from the middle to the edge of a picture, and how much of that the average rock fills. */
const PICTURE = 180;
const FILL = 0.8;
const pictures: HTMLCanvasElement[] = [];

/** Draws a slowly turning rock at (0, 0) of ctx. Its id decides its shape and spin, so everyone sees the same rock. */
export function drawRock(ctx: CanvasRenderingContext2D, rock: RockState, now: number, hit: boolean): void {
  const variant = rock.id % VARIANTS;
  const image = (pictures[variant] ??= paintRock(variant));
  const reach = ROCK_RADIUS[rock.size]! / FILL;
  const spin = (((rock.id * 37) % 21) - 10) / 10;
  ctx.save();
  ctx.imageSmoothingQuality = 'high';
  ctx.rotate(rock.id * 1.7 + (now / 1000) * spin * (0.25 + rock.size * 0.3));
  ctx.drawImage(image, -reach, -reach, reach * 2, reach * 2);
  if (rock.glow > 0) drawCracks(ctx, rock, now);
  if (hit) {
    ctx.globalCompositeOperation = 'lighter';
    ctx.globalAlpha = 0.7;
    ctx.drawImage(image, -reach, -reach, reach * 2, reach * 2);
  }
  ctx.restore();
}

/** Something lives in this rock, and its light shines through the cracks. */
function drawCracks(ctx: CanvasRenderingContext2D, rock: RockState, now: number): void {
  const random = seededRandom(rock.id);
  const radius = ROCK_RADIUS[rock.size]!;
  // Worms glow like a furnace, and moths like the northern lights.
  const [light, pale] = rock.inside === 1 ? ['60 230 190', '#d8fff2'] : ['255 135 35', '#fff0b8'];
  const breath = 0.7 + 0.3 * Math.sin(now / 350 + rock.id);
  const cracks = new Path2D();
  for (let i = 0; i < 5; i++) {
    let angle = ((i + random() * 0.6) / 5) * 2 * Math.PI;
    cracks.moveTo(0, 0);
    for (let step = 1; step <= 4; step++) {
      angle += (random() - 0.5) * 0.6;
      cracks.lineTo(Math.cos(angle) * radius * step * 0.23, Math.sin(angle) * radius * step * 0.23);
    }
  }
  ctx.save();
  ctx.globalCompositeOperation = 'lighter';
  ctx.globalAlpha = rock.glow * breath;
  const inside = ctx.createRadialGradient(0, 0, 0, 0, 0, radius * 0.95);
  inside.addColorStop(0, `rgb(${light} / 0.75)`);
  inside.addColorStop(1, `rgb(${light} / 0)`);
  ctx.fillStyle = inside;
  ctx.fillRect(-radius, -radius, radius * 2, radius * 2);
  ctx.lineCap = ctx.lineJoin = 'round';
  for (const [width, color] of [[8, `rgb(${light} / 0.45)`], [3.5, `rgb(${light})`], [1.4, pale]] as const) {
    ctx.lineWidth = width;
    ctx.strokeStyle = color;
    ctx.stroke(cracks);
  }
  ctx.restore();
}

function paintRock(variant: number): HTMLCanvasElement {
  const radius = PICTURE * FILL;
  const hue = [28, 215, 18, 260, 35, 200][variant]!;
  return paint(PICTURE * 2, PICTURE * 2, (ctx) => {
    const random = seededRandom(1000 + variant * 77);
    ctx.translate(PICTURE, PICTURE);
    const corners = 15;
    const outline = Array.from({ length: corners }, (_, i) => {
      const angle = ((i + (random() - 0.5) * 0.6) / corners) * 2 * Math.PI;
      const distance = radius * (0.84 + random() * 0.3);
      return [Math.cos(angle) * distance, Math.sin(angle) * distance] as const;
    });
    const edge = new Path2D();
    for (const [x, y] of outline) edge.lineTo(x, y);
    edge.closePath();

    const body = ctx.createRadialGradient(-radius * 0.4, -radius * 0.45, radius * 0.1, 0, 0, radius * 1.25);
    body.addColorStop(0, `hsl(${hue}, 14%, 60%)`);
    body.addColorStop(0.55, `hsl(${hue}, 13%, 36%)`);
    body.addColorStop(1, `hsl(${hue}, 16%, 17%)`);
    ctx.fillStyle = body;
    ctx.fill(edge);

    ctx.save();
    ctx.clip(edge);
    // Flat faces of slightly different shade.
    for (let i = 0; i < corners; i++) {
      const [ax, ay] = outline[i]!;
      const [bx, by] = outline[(i + 1) % corners]!;
      const inner = 0.45 + random() * 0.2;
      ctx.fillStyle = random() < 0.5 ? `rgba(255, 255, 255, ${random() * 0.1})` : `rgba(0, 0, 0, ${random() * 0.2})`;
      ctx.beginPath();
      ctx.moveTo(ax, ay);
      ctx.lineTo(bx, by);
      ctx.lineTo(bx * inner, by * inner);
      ctx.lineTo(ax * inner, ay * inner);
      ctx.fill();
    }
    for (let i = 0; i < 9; i++) {
      const angle = random() * 2 * Math.PI;
      const away = Math.sqrt(random()) * radius * 0.78;
      const size = radius * (0.05 + random() ** 2 * 0.2);
      const [x, y] = [Math.cos(angle) * away, Math.sin(angle) * away];
      ctx.fillStyle = `hsla(${hue}, 15%, 12%, 0.6)`;
      ctx.beginPath();
      ctx.arc(x, y, size, 0, 2 * Math.PI);
      ctx.fill();
      ctx.strokeStyle = `hsla(${hue}, 15%, 72%, 0.4)`;
      ctx.lineWidth = size * 0.18;
      ctx.beginPath();
      ctx.arc(x, y, size, 0.1, Math.PI * 0.75);
      ctx.stroke();
    }
    ctx.restore();

    ctx.strokeStyle = `hsla(${hue}, 25%, 74%, 0.75)`;
    ctx.lineWidth = 5;
    ctx.lineJoin = 'round';
    ctx.stroke(edge);
  });
}

/** The tail of fire behind a rock that Flint has thrown. */
export function drawThrown(ctx: CanvasRenderingContext2D, rock: RockState): void {
  const radius = ROCK_RADIUS[rock.size]!;
  const length = radius + 110;
  ctx.save();
  ctx.rotate(Math.atan2(rock.vy, rock.vx));
  ctx.globalCompositeOperation = 'lighter';
  const tail = ctx.createLinearGradient(-length, 0, radius, 0);
  tail.addColorStop(0, 'rgba(255, 120, 20, 0)');
  tail.addColorStop(1, 'rgba(255, 200, 80, 0.8)');
  ctx.fillStyle = tail;
  ctx.beginPath();
  ctx.moveTo(-length, 0);
  ctx.lineTo(0, -radius * 1.15);
  ctx.arc(0, 0, radius * 1.15, -Math.PI / 2, Math.PI / 2);
  ctx.fill();
  ctx.restore();
}
