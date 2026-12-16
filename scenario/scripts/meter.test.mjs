// node --test scenario/scripts/meter.test.mjs   (plays the meter against a small stand-in for Voxta's chat object)
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";

const source = readFileSync(new URL("./meter.js", import.meta.url), "utf8")
  .replace('import { chat } from "@voxta";', "const chat = globalThis.chat;");
let copies = 0;

async function open(link = "ready", ui = "en", more = {}) {
  const listeners = {}, timers = new Map(), vars = {};
  let handle = 0;
  const chat = {
    time: 0, flags: new Set(["toypace_toy_fast", "toy_inserted", "toy_link_nodevice"]), draws: 0, notes: [], secrets: [], contexts: {}, hud: null,
    addEventListener: (n, f) => (listeners[n] ??= []).push(f),
    get: (k, d) => vars[k] ?? d,
    set: (k, v) => { vars[k] = v; },
    setFlag: (f) => (f[0] === "!" ? chat.flags.delete(f.slice(1)) : chat.flags.add(f)),
    setFlags: (...f) => f.forEach(chat.setFlag),
    unsetFlag: (f) => chat.flags.delete(f),
    hasFlag: (f) => chat.flags.has(f),
    note: (t) => chat.notes.push(t),
    secret: (t) => chat.secrets.push(t),
    setContext: (k, t) => { chat.contexts[k] = t; },
    appTrigger: (n, a) => { assert.equal(n, "SetHud"); chat.hud = a; chat.draws++; },
    setTimeout: (f, s) => { assert.ok(s > 0); timers.set(++handle, { f, at: chat.time + s }); return handle; },
    setInterval: (f, s) => { assert.ok(s > 0); timers.set(++handle, { f, at: chat.time + s, every: s }); return handle; },
    clearTimeout: (h) => timers.delete(h),
    clearInterval: (h) => timers.delete(h),
    fire: (n, e = {}) => (listeners[n] ?? []).forEach((f) => f(e)),
    press: (button) => chat.fire("buttonPressed", { button }),
    meter: () => vars.toy_meter,
    run(seconds) {
      const end = chat.time + seconds;
      while (chat.time < end) {
        chat.time += 0.5;
        for (const [h, t] of [...timers]) {
          if (t.at > chat.time || !timers.has(h)) continue;
          if (t.every) t.at += t.every; else timers.delete(h);
          t.f();
        }
      }
    },
    timers,
  };
  globalThis.chat = chat;
  const url = "data:text/javascript," + encodeURIComponent(source + `\n// ${copies++}`);
  const { startMeter } = await import(url);
  const screen = (l) => ({
    title: "T", meter: "M", status: "S", pace: l + "P", notInserted: "outside", pulledOut: "pulled out", hint: "hint", recovering: "wait {0}",
    paces: { toypace_toy_stop: "stopped", toypace_toy_fast: "fast" },
    link: { label: "D", missing: l + "missing", noserver: "noserver", nodevice: "nodevice", test: "test", taken: "taken" },
  });
  startMeter({
    stopFlags: ["toypace_toy_stop", "!toypace_toy_fast"],
    screen: { ja: screen("ja-"), en: screen("") },
    talk: { cum: "IN", cumOut: "OUT", cumAgain: "IN2", cumOutAgain: "OUT2",
      reactAgain: { 30: "a30", 60: "a60", 80: "a80" },
      react: { 30: "r30", 60: "r60", 80: "r80" }, ...more.talk },
    solo: more.solo,
  });
  if (ui) chat.setFlag("toy_ui_" + ui);
  chat.fire("init");
  chat.fire("start");
  if (link) chat.setFlag("toy_link_" + link);
  return chat;
}
const up = (chat, n) => { for (let i = 0; i < n; i++) chat.press("toy_btn_limit_up"); };

test("buttons move the meter, the HUD and what she knows", async () => {
  const chat = await open();
  assert.equal(chat.meter(), 0);
  up(chat, 2);
  chat.press("toy_btn_limit_down");
  assert.equal(chat.meter(), 10);
  assert.equal(chat.hud.sections[0].items[0].value, 10);
  assert.match(chat.contexts.toy_meter, /10\/100/);
  chat.press("toy_btn_limit_down");
  chat.press("toy_btn_limit_down");
  assert.equal(chat.meter(), 0);
  chat.press("toy_btn_kiss");
  assert.equal(chat.meter(), 0);
});

test("she reacts once, to the highest mark passed", async () => {
  const chat = await open();
  up(chat, 6);
  chat.run(5);
  assert.deepEqual(chat.secrets, ["r60"]);
  assert.ok(chat.flags.has("toy_reply"));
  chat.flags.delete("toy_reply");
  up(chat, 1);
  chat.run(5);
  assert.equal(chat.secrets.length, 1);
});

test("the reaction waits until she stops talking, but not forever", async () => {
  const chat = await open();
  chat.fire("generating");
  up(chat, 3);
  chat.run(10);
  assert.equal(chat.secrets.length, 0);
  chat.fire("speechStart");
  chat.fire("generatingComplete");
  chat.run(5);
  assert.equal(chat.secrets.length, 0);
  chat.fire("speechComplete");
  chat.run(2);
  assert.deepEqual(chat.secrets, ["r30"]);

  const stuck = await open();
  stuck.fire("generating");
  up(stuck, 3);
  stuck.run(40);
  assert.deepEqual(stuck.secrets, ["r30"]);
});

test("100 stops, tells her, and recovers after a minute", async () => {
  const chat = await open();
  up(chat, 10);
  assert.equal(chat.meter(), 100);
  assert.ok(chat.flags.has("toy_spent") && chat.flags.has("toypace_toy_stop") && chat.flags.has("toy_reply"));
  assert.ok(!chat.flags.has("toypace_toy_fast"));
  assert.deepEqual(chat.notes, ["IN"]);
  chat.run(50);
  assert.equal(chat.hud.sections[2].items[0].label, "wait 10");
  assert.equal(chat.meter(), 100);
  assert.equal(chat.secrets.length, 0);
  chat.run(11);
  assert.equal(chat.meter(), 0);
  assert.ok(!chat.flags.has("toy_spent"));
  assert.equal(chat.timers.size, 1); // only the one that watches the motion
});

test("before insertion the note is another one", async () => {
  const chat = await open();
  chat.flags.delete("toy_inserted");
  up(chat, 10);
  assert.deepEqual(chat.notes, ["OUT"]);
});

test("minus ends the recovery early, for good", async () => {
  const chat = await open();
  chat.press("toy_btn_cum");
  assert.deepEqual(chat.notes, []); // the button brings its own note
  chat.press("toy_btn_limit_down");
  assert.equal(chat.meter(), 90);
  assert.ok(!chat.flags.has("toy_spent"));
  chat.run(120);
  assert.equal(chat.meter(), 90);
});

test("the second time, she knows about the first", async () => {
  const chat = await open();
  up(chat, 10);
  assert.doesNotMatch(chat.contexts.toy_meter, /AGAIN|already/);
  assert.ok(!chat.flags.has("toy_came"));
  chat.run(61);
  assert.ok(chat.flags.has("toy_came"));
  assert.match(chat.contexts.toy_meter, /0\/100.*already climaxed together once /);
  up(chat, 3);
  chat.run(5);
  assert.deepEqual(chat.secrets, ["a30"]);
  up(chat, 7);
  assert.deepEqual(chat.notes, ["IN", "IN2"]);
  assert.match(chat.contexts.toy_meter, /climaxed together AGAIN: they had already come once .*this makes 2\./);
  chat.run(61);
  assert.match(chat.contexts.toy_meter, /already climaxed together twice /);
  chat.unsetFlag("toy_inserted");
  chat.press("toy_btn_cum_out_again");
  assert.equal(chat.meter(), 100);
  chat.fire("init"); // reopened in the middle of the recovery: she still remembers
  assert.ok(chat.flags.has("toy_came") && !chat.flags.has("toy_spent"));
  assert.match(chat.contexts.toy_meter, /already climaxed together 3 times /);
});

test("the voice is milder, and cannot end the recovery", async () => {
  const chat = await open();
  chat.fire("action:toy_limit_up");
  chat.fire("action:toy_limit_close");
  assert.equal(chat.meter(), 20);
  chat.fire("action:toy_limit_down");
  assert.equal(chat.meter(), 10);
  chat.fire("action:toy_limit_cum");
  assert.equal(chat.meter(), 100);
  chat.fire("action:toy_limit_down");
  assert.equal(chat.meter(), 100);
  assert.ok(chat.flags.has("toy_spent"));
});

test("the window shows the motion, whoever changed it, and draws only on a change", async () => {
  const chat = await open();
  const shown = () => chat.hud.sections[1].items[0].label;
  assert.equal(shown(), "P: fast");
  chat.setFlags("!toypace_toy_fast", "toypace_toy_stop"); // the module, after a long silence
  chat.run(1);
  assert.equal(shown(), "P: stopped");
  const draws = chat.draws;
  chat.run(30);
  assert.equal(chat.draws, draws);
  chat.setFlag("!toypace_toy_stop");
  chat.run(1);
  assert.equal(shown(), "P: stopped");
  chat.unsetFlag("toy_inserted");
  chat.run(1);
  assert.equal(shown(), "P: outside");
  chat.setFlag("toy_out");
  chat.run(1);
  assert.equal(shown(), "P: pulled out");
});

test("reopening a chat starts from zero", async () => {
  const chat = await open();
  chat.fire("action:toy_climax");
  assert.equal(chat.meter(), 100);
  chat.fire("init");
  assert.equal(chat.meter(), 0);
  assert.ok(!chat.flags.has("toy_spent"));
});

test("the window says why the device does not move", async () => {
  const warned = (c) => c.hud.sections[3]?.items[0].label;
  const chat = await open(null); // the module is not here, and the flag from the last time does not count
  chat.run(9);
  assert.equal(warned(chat), undefined);
  chat.run(2);
  assert.equal(warned(chat), "missing");
  for (const link of ["noserver", "nodevice", "test", "taken"]) {
    chat.setFlag("toy_link_" + link);
    chat.run(1);
    assert.equal(warned(chat), link);
    chat.unsetFlag("toy_link_" + link);
  }
  chat.setFlag("toy_link_ready");
  chat.run(1);
  assert.equal(warned(chat), undefined);

  const stuck = await open("connecting");
  stuck.run(5);
  assert.equal(warned(stuck), undefined);
  stuck.run(6);
  assert.equal(warned(stuck), "noserver");
});

test("the window waits for its language, and follows it", async () => {
  const chat = await open(null, null);
  assert.equal(chat.hud, null);
  chat.setFlags("toy_ui_ja", "toy_link_ready");
  chat.run(1);
  assert.equal(chat.hud.sections[1].items[0].label, "ja-P: fast");
  chat.setFlags("!toy_ui_ja", "toy_ui_en");
  chat.run(1);
  assert.equal(chat.hud.sections[1].items[0].label, "P: fast");

  const alone = await open(null, null); // without the module
  alone.run(5);
  assert.equal(alone.hud.sections[1].items[0].label, "P: fast");
  alone.run(6);
  assert.equal(alone.hud.sections[3].items[0].label, "missing");
  assert.ok(alone.flags.has("toy_missing")); // the button that says it in the character's language
  alone.setFlag("toy_link_connecting");
  alone.run(1);
  assert.ok(!alone.flags.has("toy_missing"));
});

test("the module sets how long they recover", async () => {
  const chat = await open();
  chat.setFlag("toy_rest_120");
  up(chat, 10);
  chat.run(110);
  assert.equal(chat.meter(), 100);
  chat.run(11);
  assert.equal(chat.meter(), 0);
});

test("the module sets the step of the buttons and the strength of the voice", async () => {
  const chat = await open();
  chat.setFlags("toy_step_25", "toy_voice_200");
  up(chat, 1);
  assert.equal(chat.meter(), 25);
  chat.fire("action:toy_limit_close");
  assert.equal(chat.meter(), 55);
  chat.fire("action:toy_limit_down");
  assert.equal(chat.meter(), 35);
  chat.setFlags("!toy_voice_200", "toy_voice_0");
  chat.fire("action:toy_limit_up");
  assert.equal(chat.meter(), 35);
  up(chat, 3); // past the end stays at the end
  assert.equal(chat.meter(), 100);
});

test("alone, only he climaxes, and the note says where", async () => {
  const chat = await open("ready", "en", { solo: true, talk: { cumMouth: "MOUTH", cumMouthAgain: "MOUTH2" } });
  chat.setFlag("toy_mouth");
  for (let i = 0; i < 10; i++) chat.press("toy_btn_limit_up");
  assert.deepEqual(chat.notes, ["MOUTH"]);
  assert.match(chat.contexts.toy_meter, /He has just climaxed\./);
  assert.doesNotMatch(chat.contexts.toy_meter, /together/);
  chat.press("toy_btn_limit_down");
  assert.match(chat.contexts.toy_meter, /already climaxed once/);
  chat.setFlag("!toy_mouth");
  chat.press("toy_btn_limit_up");
  assert.deepEqual(chat.notes, ["MOUTH", "IN2"]);
});
