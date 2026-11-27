// Isolated real native sockets/reducers: two rooms, each one human plus one bot.
// No DOM/visual or VPS performance claim. The owner PowerShell runner stops its server.
import fs from 'node:fs/promises';
import assert from 'node:assert/strict';
import {makeNativeClient} from './native-test-client.mjs';
const [root, base, readyFile] = process.argv.slice(2);
const clients = [];
async function until(test) {
  const end = performance.now() + 15000;
  while (!test()) {
    assert.ok(performance.now() < end, 'native client enters actual isolated room');
    await new Promise(resolve => setTimeout(resolve, 25));
  }
}
try {
  for (let index = 0; index < 2; index++) {
    const client = await makeNativeClient(root, base);
    clients.push(client);
    await client.saveBotSetup({mode:'pk_robo', allies:[], enemies:[6], enemy_tank_ids:[10000077],
      bot_ai:'legacy', bot_ai_allies:'legacy', bot_ai_enemies:'legacy', bot_difficulty:'easy'});
    await client.createRoom();
    await client.startMatch();
    await client.selectTank(10000064);
    await client.confirmTank();
    await until(() => client.canControl());
    assert.equal(client.state.play.scene.mapId, 19);
  }
  await fs.writeFile(readyFile, JSON.stringify({rooms:2, humans:2, bots:2}));
  await new Promise(resolve => setTimeout(resolve, 20000));
  console.log('PASS live metric fixture: two real isolated native rooms, two humans/two bots; no visual or VPS claim');
} finally {
  for (const client of clients) {
    try { await client.leaveRoom(); } catch {}
    try { await client.logout(); } catch {}
  }
}
