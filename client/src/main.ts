import { StateBuffer } from './interpolation.ts';
import { listenToKeyboard } from './keyboard.ts';
import { Panel } from './panel.ts';
import type { Input, Settings, ShipState, State, Welcome } from './protocol.ts';
import { Renderer } from './render.ts';
import { Shop } from './shop.ts';
import { Sound } from './sound.ts';
import { savedSettings, savedTeam, SettingsPanel } from './settings.ts';

const canvas = document.querySelector<HTMLCanvasElement>('#game')!;
const status = document.querySelector<HTMLElement>('#status')!;
const notice = document.querySelector<HTMLElement>('#notice')!;

let socket: WebSocket | null = null;
let wasPlaying = false;
let input: Input = { left: false, right: false, thrust: false, brake: false, fire: false };
let game: { id: number; world: Welcome; buffer: StateBuffer; renderer: Renderer } | null = null;

function connect(): void {
  const team = savedTeam();
  const ws = new WebSocket(`${location.protocol === 'https:' ? 'wss' : 'ws'}://${location.host}/ws${team === null ? '' : `?team=${team}`}`);
  socket = ws;

  // The server was probably restarted, perhaps with new code, so fetch the page again.
  ws.onopen = () => { if (wasPlaying) location.reload(); };

  ws.onmessage = (event) => {
    const message = JSON.parse(event.data) as Welcome | State;
    if (message.type === 'welcome') {
      game = { id: message.id, world: message, buffer: new StateBuffer(message), renderer: new Renderer(canvas, message) };
      shop.setPrices(message.prices);
      sendSettings(savedSettings());
      sendInput();
    } else {
      game?.buffer.add(message, performance.now());
      if (game) sound.hear(message, game.id, game.world);
      status.textContent = message.wave === 0 ? 'Rocks are coming' : `Wave ${message.wave}`;
      const own = message.ships.find((s) => s.id === game?.id);
      if (own) {
        showNotice(own);
        panel.update(message.ships, own, message.wave);
        settingsPanel.update(message, own);
        shop.update(own);
      }
    }
  };

  ws.onclose = (event) => {
    if (game) wasPlaying = true;
    game = null;
    panel.hide();
    shop.close();
    sound.stop();
    notice.textContent = '';
    status.textContent = event.reason === 'full' ? 'The game is full. Trying again…' : 'Lost the server. Trying again…';
    setTimeout(connect, 1500);
  };
}

function showNotice(own: ShipState): void {
  if (own.health <= 0) notice.textContent = `Your ship was destroyed. Back in your base in ${Math.max(1, Math.ceil(own.respawnIn))}…`;
  else if (own.canShop) notice.textContent = shop.isOpen ? '' : 'Safe in your base. Press B or click it to shop';
  else if (own.inBase) notice.textContent = 'Slow down to shop';
  else if (own.protectedFor > 0) notice.textContent = `Nothing can hit you for ${Math.ceil(own.protectedFor)}…`;
  else notice.textContent = '';
}

function sendInput(): void {
  send({ type: 'input', ...input });
}

function send(message: object): void {
  if (socket?.readyState === WebSocket.OPEN) socket.send(JSON.stringify(message));
}

function selectWeapon(weapon: number): void {
  send({ type: 'weapon', weapon });
}

function sendSettings(settings: Settings): void {
  send({ type: 'settings', ...settings });
}

const sound = new Sound();
const settingsPanel = new SettingsPanel({
  change: sendSettings,
  team: (team) => send({ type: 'team', team }),
  computers: (wanted) => send({ type: 'computers', ...wanted }),
}, sound);
const panel = new Panel(selectWeapon);
const shop = new Shop({
  buy: (item) => send({ type: 'buy', item }),
  change: (level) => send({ type: 'ship', level }),
  refuse: () => sound.play('refused'),
});

listenToKeyboard((changed) => {
  input = changed;
  sendInput();
}, (number) => {
  // In the shop the number keys buy, and outside it they choose a weapon.
  if (shop.isOpen) shop.press(number);
  else if (number <= 5) selectWeapon(number - 1);
}, (letter) => {
  if (letter === 'P') panel.toggle();
  else if (letter === 'M') {
    sound.change({ muted: !sound.settings.muted });
    settingsPanel.showSound();
    panel.say(sound.settings.muted ? 'Sound off' : 'Sound on');
  }
  else openShop();
});

function openShop(): void {
  if (!shop.toggle()) panel.say('Fly to your base and stop inside it to shop');
  // They share a corner of the screen.
  if (shop.isOpen) settingsPanel.show(false);
}

document.addEventListener('click', (e) => { if (e.target instanceof Element && e.target.closest('button')) sound.play('click'); });
canvas.onclick = (e) => { if (game?.renderer.isHome(e.clientX, e.clientY)) openShop(); };
canvas.onmousemove = (e) => { canvas.style.cursor = game?.renderer.isHome(e.clientX, e.clientY) ? 'pointer' : ''; };

function frame(now: number): void {
  if (game) game.renderer.draw(game.buffer.at(now), game.id, now);
  requestAnimationFrame(frame);
}

connect();
requestAnimationFrame(frame);
