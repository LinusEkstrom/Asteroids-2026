import { StateBuffer } from './interpolation.ts';
import { listenToKeyboard } from './keyboard.ts';
import type { Input, State, Welcome } from './protocol.ts';
import { Renderer } from './render.ts';

const canvas = document.querySelector<HTMLCanvasElement>('#game')!;
const status = document.querySelector<HTMLElement>('#status')!;

let socket: WebSocket | null = null;
let input: Input = { left: false, right: false, thrust: false, brake: false };
let game: { id: number; buffer: StateBuffer; renderer: Renderer } | null = null;

function connect(): void {
  const ws = new WebSocket(`${location.protocol === 'https:' ? 'wss' : 'ws'}://${location.host}/ws`);
  socket = ws;

  ws.onmessage = (event) => {
    const message = JSON.parse(event.data) as Welcome | State;
    if (message.type === 'welcome') {
      game = { id: message.id, buffer: new StateBuffer(message), renderer: new Renderer(canvas, message) };
      sendInput();
    } else {
      game?.buffer.add(message, performance.now());
      const others = message.ships.length - 1;
      status.textContent = others === 0
        ? 'Only you are here. Open this page in another window to add a ship.'
        : `${message.ships.length} players`;
    }
  };

  ws.onclose = (event) => {
    game = null;
    status.textContent = event.reason === 'full' ? 'The game is full. Trying again…' : 'Lost the server. Trying again…';
    setTimeout(connect, 1500);
  };
}

function sendInput(): void {
  if (socket?.readyState === WebSocket.OPEN) socket.send(JSON.stringify(input));
}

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
