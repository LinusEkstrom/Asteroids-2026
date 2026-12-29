import { seededRandom } from './random.ts';
import { delta, wrap } from './wrap.ts';

/** Anything painted once in advance and then placed in the sky. */
interface SkyObject { x: number; y: number; image: HTMLCanvasElement; size: number }
interface Star { x: number; y: number; size: number; color: string; twinkle: number }
/** depth is how much a layer follows the ship: 0 stands still, 1 moves with the world. */
interface Layer { depth: number; width: number; height: number; stars: Star[]; objects: SkyObject[] }
interface Size { width: number; height: number }

const STAR_COLORS = ['#ffffff', '#cfe0ff', '#a9c8ff', '#fff0d0', '#ffd3b0'];
const NEBULA = { width: 3000, height: 2200, depth: 0.05, scale: 0.15 };

/**
 * The background. Far layers move slower than near ones, which gives depth. They follow the distance
 * flown rather than the place in the world, so nothing gives away where the world's edges meet.
 */
export class Space {
  private readonly world: Size;
  private readonly nebula = paintNebula();
  private readonly layers: Layer[];
  private readonly dust: Star[];
  private flownX = 0;
  private flownY = 0;
  private last: { x: number; y: number } | null = null;

  constructor(world: Size) {
    this.world = world;
    this.layers = [
      { depth: 0.08, width: 2600, height: 1900, stars: makeStars(11, 420, 2600, 1900, 0.5, 1.3), objects: galaxies() },
      { depth: 0.2, width: 3000, height: 2200, stars: makeStars(23, 170, 3000, 2200, 0.9, 1.9), objects: [] },
      { depth: 0.32, width: 5600, height: 4000, stars: [], objects: planets() },
    ];
    // Fixed in the world, so that they show your true speed.
    this.dust = makeStars(37, Math.round((world.width * world.height) / 26000), world.width, world.height, 0.8, 2);
  }

  draw(ctx: CanvasRenderingContext2D, ship: { x: number; y: number }, view: Size, now: number): void {
    this.follow(ship);
    const left = -view.width / 2;
    const top = -view.height / 2;

    ctx.imageSmoothingQuality = 'high';
    const startX = left - wrap(this.flownX * NEBULA.depth, NEBULA.width);
    const startY = top - wrap(this.flownY * NEBULA.depth, NEBULA.height);
    for (let x = startX; x < -left; x += NEBULA.width) {
      for (let y = startY; y < -top; y += NEBULA.height) ctx.drawImage(this.nebula, x, y, NEBULA.width, NEBULA.height);
    }

    for (const layer of this.layers) {
      const cameraX = this.flownX * layer.depth;
      const cameraY = this.flownY * layer.depth;
      drawStars(ctx, layer.stars, cameraX, cameraY, layer, view, now);
      for (const o of layer.objects) {
        const x = delta(cameraX, o.x, layer.width);
        const y = delta(cameraY, o.y, layer.height);
        if (Math.abs(x) - o.size / 2 > view.width / 2 || Math.abs(y) - o.size / 2 > view.height / 2) continue;
        ctx.drawImage(o.image, x - o.size / 2, y - o.size / 2, o.size, o.size);
      }
    }
    drawStars(ctx, this.dust, ship.x, ship.y, this.world, view, now);
  }

  /** Adds up the movement. A big jump means that the ship came back somewhere else, which the sky ignores. */
  private follow(ship: { x: number; y: number }): void {
    if (this.last) {
      const x = delta(this.last.x, ship.x, this.world.width);
      const y = delta(this.last.y, ship.y, this.world.height);
      if (Math.hypot(x, y) < 150) {
        this.flownX += x;
        this.flownY += y;
      }
    }
    this.last = { x: ship.x, y: ship.y };
  }
}

function drawStars(ctx: CanvasRenderingContext2D, stars: Star[], cameraX: number, cameraY: number, area: Size, view: Size, now: number): void {
  for (const star of stars) {
    const x = delta(cameraX, star.x, area.width);
    const y = delta(cameraY, star.y, area.height);
    if (Math.abs(x) > view.width / 2 || Math.abs(y) > view.height / 2) continue;
    ctx.globalAlpha = 0.6 + 0.3 * Math.sin(now / 900 + star.twinkle);
    ctx.fillStyle = star.color;
    ctx.fillRect(x, y, star.size, star.size);
  }
  ctx.globalAlpha = 1;
}

function makeStars(seed: number, count: number, width: number, height: number, min: number, max: number): Star[] {
  const random = seededRandom(seed);
  return Array.from({ length: count }, () => ({
    x: random() * width,
    y: random() * height,
    size: min + random() ** 3 * (max - min),
    color: STAR_COLORS[Math.floor(random() * STAR_COLORS.length)]!,
    twinkle: random() * 2 * Math.PI,
  }));
}

export function paint(width: number, height: number, draw: (ctx: CanvasRenderingContext2D) => void): HTMLCanvasElement {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  draw(canvas.getContext('2d')!);
  return canvas;
}

/**
 * Soft clouds of color on a nearly black sky, painted small and stretched. Each pixel is worked out exactly and
 * then rounded up or down at random, because plain gradients this dark show visible steps.
 */
function paintNebula(): HTMLCanvasElement {
  const width = Math.round(NEBULA.width * NEBULA.scale);
  const height = Math.round(NEBULA.height * NEBULA.scale);
  const random = seededRandom(5);
  const areas = [
    { x: 0.2, y: 0.3, color: [74, 30, 130] }, { x: 0.62, y: 0.68, color: [20, 62, 120] },
    { x: 0.88, y: 0.2, color: [115, 28, 84] }, { x: 0.4, y: 0.9, color: [14, 92, 94] },
  ];
  const clouds = areas.flatMap(({ x, y, color }) => Array.from({ length: 10 }, () => {
    const angle = random() * 2 * Math.PI;
    const away = random() * width * 0.2;
    return {
      x: x * width + Math.cos(angle) * away * 1.4,
      y: y * height + Math.sin(angle) * away * 0.7,
      spread: 2 * (width * (0.025 + random() * 0.05)) ** 2,
      color: color.map((c) => c * (0.07 + random() * 0.12)),
    };
  }));
  return paint(width, height, (ctx) => {
    const image = ctx.createImageData(width, height);
    for (let y = 0, i = 0; y < height; y++) {
      for (let x = 0; x < width; x++, i += 4) {
        const light = [4, 6, 14];
        for (const cloud of clouds) {
          // Using delta here makes the picture repeat without a seam.
          const strength = Math.exp(-(delta(x, cloud.x, width) ** 2 + delta(y, cloud.y, height) ** 2) / cloud.spread);
          for (let c = 0; c < 3; c++) light[c]! += cloud.color[c]! * strength;
        }
        for (let c = 0; c < 3; c++) image.data[i + c] = Math.floor(light[c]! + random());
        image.data[i + 3] = 255;
      }
    }
    ctx.putImageData(image, 0, 0);
  });
}

function galaxies(): SkyObject[] {
  return [
    { x: 500, y: 420, size: 250, image: paintGalaxy(3, 215, 0.42, -0.5) },
    { x: 1500, y: 1450, size: 170, image: paintGalaxy(8, 28, 0.6, 0.7) },
    { x: 2150, y: 640, size: 120, image: paintGalaxy(13, 290, 0.3, 0.25) },
  ];
}

/** A spiral of tiny stars around a glowing middle, seen at an angle. */
function paintGalaxy(seed: number, hue: number, flatness: number, tilt: number): HTMLCanvasElement {
  const random = seededRandom(seed);
  return paint(400, 400, (ctx) => {
    ctx.translate(200, 200);
    ctx.rotate(tilt);
    ctx.scale(1, flatness);
    ctx.globalCompositeOperation = 'lighter';
    const glow = ctx.createRadialGradient(0, 0, 0, 0, 0, 190);
    glow.addColorStop(0, `hsla(${hue}, 60%, 88%, 0.6)`);
    glow.addColorStop(0.12, `hsla(${hue}, 65%, 65%, 0.26)`);
    glow.addColorStop(0.5, `hsla(${hue}, 70%, 50%, 0.07)`);
    glow.addColorStop(1, `hsla(${hue}, 70%, 50%, 0)`);
    ctx.fillStyle = glow;
    ctx.fillRect(-200, -200, 400, 400);
    for (let i = 0; i < 1500; i++) {
      const along = random();
      const angle = along * 7 + (i % 2) * Math.PI + (random() - 0.5) * 0.7;
      const distance = 12 + along * 170 + (random() - 0.5) * 22;
      ctx.fillStyle = `hsla(${hue + (random() - 0.5) * 50}, 75%, 78%, ${0.4 * (1 - along) + 0.06})`;
      ctx.beginPath();
      ctx.arc(Math.cos(angle) * distance, Math.sin(angle) * distance, 0.6 + random() * 1.3, 0, 2 * Math.PI);
      ctx.fill();
    }
  });
}

function planets(): SkyObject[] {
  return [
    { x: 620, y: 260, size: 430, image: paintPlanet({ seed: 4, hue: 32, bands: 11, ring: true }) },
    { x: 3300, y: 900, size: 300, image: paintPlanet({ seed: 9, hue: 205, bands: 7 }) },
    { x: 1900, y: 2500, size: 230, image: paintPlanet({ seed: 15, hue: 350, bands: 0 }) },
    { x: 4500, y: 2900, size: 380, image: paintPlanet({ seed: 21, hue: 275, bands: 9 }) },
    { x: 5000, y: 700, size: 130, image: paintPlanet({ seed: 27, hue: 45, bands: 0 }) },
    { x: 3400, y: 3500, size: 170, image: paintPlanet({ seed: 31, hue: 160, bands: 0 }) },
  ];
}

/** A planet lit from the upper left: striped with bands, or spotted without. Dim, so that it stays in the background. */
function paintPlanet(planet: { seed: number; hue: number; bands: number; ring?: boolean }): HTMLCanvasElement {
  const { hue, bands, ring } = planet;
  const random = seededRandom(planet.seed);
  const radius = ring ? 130 : 230;

  const drawRing = (ctx: CanvasRenderingContext2D, from: number, to: number) => {
    ctx.save();
    ctx.rotate(-0.35);
    ctx.scale(1, 0.27);
    for (let r = radius * 1.35; r < radius * 1.95; r += 4) {
      ctx.strokeStyle = `hsla(${hue + 8}, 35%, 62%, ${0.08 + 0.3 * random()})`;
      ctx.lineWidth = 4;
      ctx.beginPath();
      ctx.arc(0, 0, r, from, to);
      ctx.stroke();
    }
    ctx.restore();
  };

  return paint(520, 520, (ctx) => {
    ctx.translate(260, 260);
    if (ring) drawRing(ctx, Math.PI, 2 * Math.PI);

    ctx.save();
    ctx.beginPath();
    ctx.arc(0, 0, radius, 0, 2 * Math.PI);
    ctx.clip();
    ctx.fillStyle = `hsl(${hue}, 38%, 40%)`;
    ctx.fillRect(-radius, -radius, radius * 2, radius * 2);
    ctx.rotate(-0.35);
    for (let i = 0; i < bands; i++) {
      const y = -radius + ((i + random() * 0.6) * 2 * radius) / bands;
      ctx.fillStyle = `hsla(${hue + (random() - 0.5) * 30}, 45%, ${28 + random() * 34}%, 0.55)`;
      ctx.beginPath();
      ctx.ellipse(0, y, radius * 1.2, radius * (0.04 + random() * 0.09), 0, 0, 2 * Math.PI);
      ctx.fill();
    }
    if (bands === 0) {
      for (let i = 0; i < 34; i++) {
        const size = radius * (0.03 + random() ** 2 * 0.24);
        ctx.fillStyle = `hsla(${hue + (random() - 0.5) * 24}, 34%, ${24 + random() * 26}%, 0.5)`;
        ctx.beginPath();
        ctx.arc((random() - 0.5) * 2 * radius, (random() - 0.5) * 2 * radius, size, 0, 2 * Math.PI);
        ctx.fill();
      }
    }
    ctx.rotate(0.35);
    // Night side.
    const shade = ctx.createRadialGradient(-radius * 0.45, -radius * 0.45, radius * 0.1, -radius * 0.25, -radius * 0.25, radius * 1.35);
    shade.addColorStop(0, 'rgba(4, 6, 14, 0.38)');
    shade.addColorStop(0.5, 'rgba(4, 6, 14, 0.62)');
    shade.addColorStop(1, 'rgba(4, 6, 14, 0.97)');
    ctx.fillStyle = shade;
    ctx.fillRect(-radius, -radius, radius * 2, radius * 2);
    ctx.restore();

    // A thin glow of air around the lit side.
    const air = ctx.createRadialGradient(-6, -6, radius * 0.96, -6, -6, radius * 1.09);
    air.addColorStop(0, `hsla(${hue}, 70%, 70%, 0.22)`);
    air.addColorStop(1, `hsla(${hue}, 70%, 70%, 0)`);
    ctx.globalCompositeOperation = 'lighter';
    ctx.fillStyle = air;
    ctx.beginPath();
    ctx.arc(-6, -6, radius * 1.09, 0, 2 * Math.PI);
    ctx.arc(0, 0, radius, 0, 2 * Math.PI, true);
    ctx.fill();
    ctx.globalCompositeOperation = 'source-over';

    if (ring) drawRing(ctx, 0, Math.PI);
  });
}
