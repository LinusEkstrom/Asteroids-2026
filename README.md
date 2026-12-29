# Asteroids-2026

A multiplayer Asteroids game for the browser with a C# server. So far: up to 8 ships flying in one wrapping world. Ships that collide bounce off each other and lose health, more the harder they hit. Pick your color and one of three ships (the tougher it is, the bigger and slower) under "Your ship". Shots cost 10 health each. Rocks arrive in waves and split into smaller ones when they break. No coins or power-ups yet.

## Play

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). `dotnet --list-sdks` shows what you have.

1. Double-click `start.cmd`, or run `dotnet run --project server`.
2. Open http://localhost:3000 in two browser windows side by side.
3. Click a window and fly: turn with ← → or A D, thrust with ↑ or W, brake with ↓ or S, fire with space.

The world has no edges: fly far enough in one direction and you come back to where you started. Only your own computer can reach the game for now.

## Change it

| Folder | What is in it |
| --- | --- |
| `server/Game/` | The rules: movement, wrapping, ships. No networking |
| `server/` | Game loop, connections, and serving the page |
| `server.tests/` | Tests for the rules |
| `client/` | The browser part: drawing, keyboard, smoothing |
| `testcases/` | Examples that the C# and TypeScript wrapping code must both pass |

Speed, turning and drag are constants at the top of `server/Game/Ship.cs`. Rock sizes are in `server/Game/Rock.cs`, and bounce and crash damage in `server/Game/Collisions.cs`.

The browser part needs [Node.js](https://nodejs.org) 22.18 or later, but only when you change it:

```
cd client
npm install
npm run dev      # http://localhost:5173, reloads as you edit; the server must be running too
npm run build    # updates the page that the server serves, in server/wwwroot
```

The built page is committed, so playing doesn't require Node.js. Run `npm run build` before committing a browser change.

Tests: `dotnet test` in the main folder and `npm test` in `client`.

## License

[MIT](LICENSE)
