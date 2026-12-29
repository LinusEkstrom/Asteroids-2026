import { StateBuffer } from './interpolation.ts';
import { listenToKeyboard } from './keyboard.ts';
import type { Input, Settings, ShipState, State, Welcome } from './protocol.ts';
import { Renderer } from './render.ts';
import { savedSettings, SettingsPanel } from './settings.ts';

const canvas = document.querySelector<HTMLCanvasElement>('#game')!;
const status = document.querySelector<HTMLElement>('#status')!;
const health = document.querySelector<HTMLElement>('#health')!;
const notice = document.querySelector<HTMLElement>('#notice')!;

let socket: WebSocket | null = null;
let wasPlaying = false;
let input: Input = { left: false, right: false, thrust: false, brake: false, fire: false };
let game: { id: number; buffer: StateBuffer; renderer: Renderer } | null = null;

function connect(): void {
  const ws = new WebSocket(`${location.protocol === 'https:' ? 'wss' : 'ws'}://${location.host}/ws`);
  socket = ws;

  // The server was probably restarted, perhaps with new code, so fetch the page again.
  ws.onopen = () => { if (wasPlaying) location.reload(); };

  ws.onmessage = (event) => {
    const message = JSON.parse(event.data) as Welcome | State;
    if (message.type === 'welcome') {
      game = { id: message.id, buffer: new StateBuffer(message), renderer: new Renderer(canvas, message) };
      sendSettings(savedSettings());
      sendInput();
    } else {
      game?.buffer.add(message, performance.now());
      const players = message.ships.length === 1 ? '1 player' : `${message.ships.length} players`;
      status.textContent = message.wave === 0 ? `${players} · Rocks are coming` : `${players} · Wave ${message.wave}`;
      const own = message.ships.find((s) => s.id === game?.id);
      if (own) {
        showCondition(own);
        settingsPanel.update(message.ships, own);
      }
    }
  };

  ws.onclose = (event) => {
    if (game) wasPlaying = true;
    game = null;
    notice.textContent = '';
    status.textContent = event.reason === 'full' ? 'The game is full. Trying again…' : 'Lost the server. Trying again…';
    setTimeout(connect, 1500);
  };
}

function showCondition(own: ShipState): void {
  health.textContent = `Health ${Math.ceil(own.health)} of ${own.maxHealth}${own.shield > 0 ? ` · Shield ${Math.ceil(own.shield)}` : ''}`;
  health.classList.toggle('low', own.health <= own.maxHealth * 0.3);
  if (own.ghost) notice.textContent = `You start here in ${Math.max(1, Math.ceil(own.respawnIn))}…`;
  else if (own.health <= 0) notice.textContent = 'Your ship was destroyed';
  else if (own.protectedFor > 0) notice.textContent = `Nothing can hit you for ${Math.ceil(own.protectedFor)}…`;
  else notice.textContent = '';
}

function sendInput(): void {
  if (socket?.readyState === WebSocket.OPEN) socket.send(JSON.stringify({ type: 'input', ...input }));
}

function sendSettings(settings: Settings): void {
  if (socket?.readyState === WebSocket.OPEN) socket.send(JSON.stringify({ type: 'settings', ...settings }));
}

const settingsPanel = new SettingsPanel(sendSettings);

listenToKeyboard((changed) => {
  input = changed;
  sendInput();
});

function frame(now: number): void {
  if (game) game.renderer.draw(game.buffer.at(now), game.id, now);
  requestAnimationFrame(frame);
}

connect();
requestAnimationFrame(frame);
