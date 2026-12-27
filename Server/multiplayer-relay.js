/**
 * Capital Racing Game (Abuja Rush) — Lightweight Multiplayer & Challenge Relay Server
 * Zero external npm dependencies (Node 18+ built-in http module).
 *
 * Run locally or deploy to Render / Railway / Fly.io:
 *   node Server/multiplayer-relay.js
 */
const http = require("http");

const PORT = process.env.PORT || 8088;
const rooms = new Map(); // code -> { code, hostName, courseIndex, challengeMode, createdAt, players: Map<id, state> }

function cleanupRooms() {
  const now = Date.now();
  for (const [code, room] of rooms.entries()) {
    for (const [pid, p] of room.players.entries()) {
      if (now - p.updatedAt > 15000) room.players.delete(pid);
    }
    if (room.players.size === 0 && now - room.createdAt > 60000) {
      rooms.delete(code);
    }
  }
}
setInterval(cleanupRooms, 10000);

function sendJson(res, status, data) {
  res.writeHead(status, {
    "Content-Type": "application/json",
    "Access-Control-Allow-Origin": "*",
    "Access-Control-Allow-Methods": "GET,POST,OPTIONS",
    "Access-Control-Allow-Headers": "Content-Type"
  });
  res.end(JSON.stringify(data));
}

function readBody(req) {
  return new Promise((resolve) => {
    let raw = "";
    req.on("data", (chunk) => (raw += chunk));
    req.on("end", () => {
      try {
        resolve(raw ? JSON.parse(raw) : {});
      } catch {
        resolve({});
      }
    });
  });
}

const server = http.createServer(async (req, res) => {
  if (req.method === "OPTIONS") return sendJson(res, 200, { ok: true });
  const url = new URL(req.url, `http://localhost:${PORT}`);

  if (url.pathname === "/health") {
    return sendJson(res, 200, { ok: true, rooms: rooms.size });
  }

  if (url.pathname === "/rooms" && req.method === "GET") {
    cleanupRooms();
    const list = [];
    for (const room of rooms.values()) {
      list.push({
        code: room.code,
        hostName: room.hostName,
        courseIndex: room.courseIndex,
        challengeMode: room.challengeMode,
        players: room.players.size
      });
    }
    return sendJson(res, 200, { rooms: list });
  }

  if (url.pathname === "/rooms/host" && req.method === "POST") {
    const body = await readBody(req);
    const code = (body.code || Math.random().toString(36).substring(2, 6)).toUpperCase();
    const room = {
      code,
      hostName: body.playerName || "AbujaHost",
      courseIndex: Number(body.courseIndex || 0),
      challengeMode: body.challengeMode || "1v1 Sprint",
      createdAt: Date.now(),
      players: new Map()
    };
    rooms.set(code, room);
    return sendJson(res, 200, { ok: true, code });
  }

  if (url.pathname === "/rooms/sync" && req.method === "POST") {
    const body = await readBody(req);
    const code = String(body.code || "").toUpperCase();
    const room = rooms.get(code);
    if (!room) return sendJson(res, 404, { error: "Room not found" });

    const playerId = String(body.playerId || "");
    if (playerId) {
      room.players.set(playerId, {
        playerId,
        name: body.name || "Racer",
        x: Number(body.x || 0),
        y: Number(body.y || 0),
        z: Number(body.z || 0),
        yaw: Number(body.yaw || 0),
        speed: Number(body.speed || 0),
        nitro: Boolean(body.nitro),
        checkpoint: Number(body.checkpoint || 0),
        lap: Number(body.lap || 1),
        finished: Boolean(body.finished),
        updatedAt: Date.now()
      });
    }

    const peers = [];
    for (const [pid, p] of room.players.entries()) {
      if (pid !== playerId) peers.push(p);
    }
    return sendJson(res, 200, {
      ok: true,
      code: room.code,
      courseIndex: room.courseIndex,
      challengeMode: room.challengeMode,
      peers
    });
  }

  return sendJson(res, 404, { error: "Not found" });
});

server.listen(PORT, () => {
  console.log(`Capital Racing Game Multiplayer Relay listening on port ${PORT}`);
});
