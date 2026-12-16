// node --test scenario/scripts/voice.test.mjs
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";

test("her voice is muffled only while her mouth moves", async () => {
  const flags = new Set(), sent = [], on = {};
  let tick;
  globalThis.chat = {
    hasFlag: (f) => flags.has(f),
    appTrigger: (name, voice) => { assert.equal(name, "SetAudioEnvironment"); sent.push(voice); },
    addEventListener: (n, f) => { on[n] = f; },
    setInterval: (f) => { tick = f; },
  };
  const source = readFileSync(new URL("./voice.js", import.meta.url), "utf8").replace('import { chat } from "@voxta";', "const chat = globalThis.chat;");
  await import("data:text/javascript," + encodeURIComponent(source));
  const after = (...now) => { flags.clear(); now.forEach((f) => flags.add(f)); sent.length = 0; tick(); tick(); return [...sent]; };
  on.init();
  assert.deepEqual(after(), [""]);
  assert.deepEqual(after("toy_inserted"), [], "hand");
  assert.deepEqual(after("toy_inserted", "toy_mouth"), ["muffled"]);
  sent.length = 0;
  on.resume();
  assert.deepEqual(sent, ["muffled"], "the page was opened again");
  assert.deepEqual(after("toy_inserted"), [""], "back to the hand");
  after("toy_inserted", "toy_mouth");
  assert.deepEqual(after("toy_inserted", "toy_mouth", "toypace_toy_stop"), [""], "holds still");
  after("toy_inserted", "toy_mouth");
  assert.deepEqual(after("toy_inserted", "toy_mouth", "toy_spent"), [""], "he has come");
  after("toy_inserted", "toy_mouth");
  assert.deepEqual(after("toy_mouth", "toy_out"), [""], "let go");
});
