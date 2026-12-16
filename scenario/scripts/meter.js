// The shared climax meter (0-100). It lives here, in the chat variable toy_meter, so that Voxta can draw it.
// The module never sees the number: it only holds the device still while the flag toy_spent is set, and asks the
// character for a reply when the flag toy_reply is set.
// toy_climaxes counts how often they came in this chat. It stays when the chat is reopened.
import { chat } from "@voxta";

export const REACT_AT = [30, 60, 80];
const REACT_DELAY = 1.5;
const REACT_MAX_WAIT = 30;
const LINK_WAIT = 10; // seconds the module gets to report, and then to connect

// Set by the module. Without any of them it is not in this chat: the character does not have it turned on.
const LINK = "toy_link_";
const UI = "toy_ui_"; // + language of the screen, set by the module from its settings
const UI_WAIT = 3; // seconds the window waits for it, not to show up in one language and switch to another
const FALLBACK = "en";
// Numbers from the module's settings. It sets a flag for each, the name and the number: toy_rest_60. The sliders there
// have the same limits and steps. "or" is for a chat without the module.
const SETTINGS = {
  toy_rest_: { from: 10, to: 600, by: 10, or: 60 }, // seconds they recover after a climax
  toy_step_: { from: 5, to: 50, by: 5, or: 10 }, // what ➕ and ➖ add and take
  toy_voice_: { from: 0, to: 300, by: 50, or: 100 }, // strength of what the user says, in %
};
const MISSING = "toy_missing"; // shows a button that says so in the character's language, which this window cannot know
const LINKS = ["connecting", "ready", "test", "noserver", "nodevice", "taken"];

const BUTTONS = { toy_btn_limit_up: 1, toy_btn_limit_down: -1 }; // times the step
const VOICE = { toy_limit_up: 5, toy_limit_close: 15, toy_limit_down: -10 };

function setting(name) {
  const { from, to, by, or } = SETTINGS[name];
  for (let n = from; n <= to; n += by) if (chat.hasFlag(name + n)) return n;
  return or;
}

// screen: language -> texts of the window, with paces: flag of each motion -> its name
// talk: what goes into the conversation, as templates that follow the character's language
// solo: the meter is his alone; she only brings him there
export function startMeter({ screen, talk, stopFlags, solo = false }) {
  const state = { generating: false, speaking: false, reactTo: 0, reactTimer: null, recoverTimer: null, recoverAt: 0, pace: "", linkFrom: 0, drawn: "" };
  const value = () => chat.get("toy_meter", 0);
  const climaxes = () => chat.get("toy_climaxes", 0);
  const times = (n) => (n === 1 ? "once" : n === 2 ? "twice" : `${n} times`);

  const language = () => Object.keys(screen).find((l) => chat.hasFlag(UI + l));

  function pace(text) {
    state.pace = Object.keys(text.paces).find((f) => chat.hasFlag(f)) ?? state.pace; // between two motions: the last one
    if (!chat.hasFlag("toy_inserted")) return chat.hasFlag("toy_out") ? text.pulledOut : text.notInserted;
    return text.paces[state.pace] ?? "";
  }

  // What keeps the device from moving, or "".
  function warning(text) {
    const link = LINKS.find((l) => chat.hasFlag(LINK + l));
    if (link === "ready") return "";
    if (link && link !== "connecting") return text.link[link];
    if (chat.time - state.linkFrom < LINK_WAIT) return "";
    if (link) return text.link.noserver;
    return text.link.missing;
  }

  function soloContext(v) {
    const before = climaxes() - (v >= 100 ? 1 : 0); // without the one that is happening now
    const now =
      v >= 100
        ? `He has just climaxed${before > 0 ? ` AGAIN: he had already come ${times(before)} earlier in this same encounter` : ""}. ` +
          "The device has stopped; he is spent and oversensitive, and needs a little time to recover before anything starts again."
        : v >= 80 ? "He is on the very edge, barely holding back; a little more and he will come."
        : v >= 60 ? "He is getting close to climax."
        : v >= 30 ? "He is clearly aroused and feeling it."
        : "He is still far from his limit.";
    return `The user's climax meter is ${v}/100; at 100 he climaxes. It is his alone: she does not climax with him, but she ` +
      `notices every sign of it and enjoys what she does to him. ${now} Her words and reactions must match this meter. ` +
      "She may tease, slow down to make it last, or finish him off." +
      (before > 0 && v < 100
        ? ` IMPORTANT: he has already climaxed ${times(before)} earlier in this same encounter, rested, and they went on. ` +
          "Both remember it, and he is still sensitive from it. Never treat it as the first time."
        : "");
  }

  function context(v) {
    if (solo) return soloContext(v);
    const before = climaxes() - (v >= 100 ? 1 : 0); // without the one that is happening now
    let now;
    if (v >= 100 && before > 0)
      now = `They have just climaxed together AGAIN: they had already come ${times(before)} earlier in this same encounter, ` +
        `so this makes ${before + 1}. The device has stopped; both are even more spent and oversensitive than the last ` +
        "time, and need a little time to recover before anything starts again.";
    else if (v >= 100)
      now = "They have just climaxed together: he came at the same moment she came (the meter hit 100). The device has " +
        "stopped; both are spent, trembling in the afterglow, and need a little time to recover before anything starts again.";
    else if (v >= 80) now = "Both are on the very edge, barely holding back; a little more and they will come together.";
    else if (v >= 60) now = "Both are getting close to climax.";
    else if (v >= 30) now = "Both are clearly aroused and feeling it.";
    else now = "Both are still far from their limit.";
    return `The shared climax meter is ${v}/100. The user and the character are always in sync: their arousal rises ` +
      `together and at 100 they climax at the same time. ${now} Her voice, breathing and reactions must match this ` +
      "meter. She may tease, slow down to make it last, or push both of them over the edge." +
      (before > 0
        ? ` IMPORTANT: they have already climaxed together ${times(before)} earlier in this same encounter, rested, and ` +
          "went on. Both of them remember it. She must talk and react with that in mind: their bodies are still " +
          "sensitive from it, and building up or coming now is doing it AGAIN. Never treat it as the first time."
        : "");
  }

  // What the window shows besides the meter.
  function view() {
    const text = screen[language() ?? FALLBACK];
    return { text, pace: pace(text), warning: warning(text) };
  }

  const missing = () => !LINKS.some((l) => chat.hasFlag(LINK + l)) && chat.time - state.linkFrom >= LINK_WAIT;

  function draw() {
    if (!language() && chat.time - state.linkFrom < UI_WAIT) return; // watch() draws it
    const v = value();
    const now = view();
    const text = now.text;
    state.drawn = JSON.stringify(now);
    const left = Math.max(0, Math.ceil(state.recoverAt - chat.time));
    chat.appTrigger("SetHud", {
      title: text.title,
      sections: [
        {
          type: "bars", label: text.meter, icon: "💓", showWhenCollapsed: true,
          items: [{
            label: text.meter, icon: v >= 100 ? "💦" : "💓", value: v, max: 100,
            color: v >= 80 ? "#e5484d" : v >= 60 ? "#f76b15" : v >= 30 ? "#e54d9e" : "#8e8ce6",
          }],
        },
        { type: "badge", label: text.pace, items: [{ label: `${text.pace}: ${now.pace}`, icon: "🎵" }] },
        { type: "badge", label: text.status, items: [{ label: v >= 100 ? text.recovering.replace("{0}", left) : text.hint }] },
        ...(now.warning ? [{
          type: "badge", label: text.link.label, showWhenCollapsed: true,
          items: [{ label: now.warning, icon: "⚠️", color: "#f76b15", tooltip: now.warning }],
        }] : []),
      ],
    });
  }

  function write(v) {
    chat.set("toy_meter", v);
    chat.setContext("toy_meter", context(v));
    draw();
  }

  function cancelRecovery() {
    if (state.recoverTimer !== null) chat.clearInterval(state.recoverTimer);
    state.recoverTimer = null;
  }

  function recoveryTick() {
    if (chat.time < state.recoverAt) {
      draw();
      return;
    }
    set(0, "recover");
  }

  function react() {
    state.reactTimer = null;
    const v = value();
    const at = state.reactTo;
    if (!at || v >= 100) return;
    if ((state.generating || state.speaking) && state.waited < REACT_MAX_WAIT) { // let her finish
      state.waited += 1;
      state.reactTimer = chat.setTimeout(react, 1);
      return;
    }
    state.reactTo = 0;
    chat.secret((climaxes() > 0 ? talk.reactAgain : talk.react)[at]);
    chat.setFlag("toy_reply");
  }

  // source: "button" (➕ ➖), "cum_button" (its own note and reply come with it), "voice", "ai", "recover"
  function set(next, source) {
    const old = value();
    const v = Math.max(0, Math.min(100, next));
    if (v === old) return;

    if (old >= 100) {
      cancelRecovery();
      chat.setFlags("!toy_spent", "toy_came"); // toy_came: the 💦 button now has the note for another time
    }
    if (v >= 100) {
      state.reactTo = 0;
      state.recoverAt = chat.time + setting("toy_rest_");
      state.recoverTimer = chat.setInterval(recoveryTick, 5);
      chat.setFlags("toy_spent", ...stopFlags);
      const again = climaxes() > 0;
      chat.set("toy_climaxes", climaxes() + 1);
      if (source === "button") {
        const where = !chat.hasFlag("toy_inserted") ? "cumOut" : solo && chat.hasFlag("toy_mouth") ? "cumMouth" : "cum";
        chat.note(talk[where + (again ? "Again" : "")]);
        chat.setFlag("toy_reply");
      }
    } else if (source === "button") {
      const crossed = REACT_AT.filter((t) => old < t && t <= v);
      if (crossed.length) {
        state.reactTo = Math.max(...crossed);
        state.waited = 0;
        if (state.reactTimer !== null) chat.clearTimeout(state.reactTimer);
        state.reactTimer = chat.setTimeout(react, REACT_DELAY);
      }
    }
    write(v);
  }

  // The module changes the motion, the link and the language (silence, a lost device), and no event tells: look at the flags.
  function watch() {
    if (missing() !== chat.hasFlag(MISSING)) chat.setFlag((missing() ? "" : "!") + MISSING);
    if (JSON.stringify(view()) !== state.drawn) draw();
  }

  function reset() {
    chat.setFlags("!toy_spent", climaxes() > 0 ? "toy_came" : "!toy_came");
    // Left over from the last time. The module puts its own back at once, if it is here.
    chat.setFlags("!" + MISSING, ...LINKS.map((l) => "!" + LINK + l));
    state.linkFrom = chat.time;
    write(0);
    chat.setInterval(watch, 0.5);
  }

  chat.addEventListener("init", reset);
  chat.addEventListener("start", draw); // the screen may not have been there yet at init
  chat.addEventListener("resume", draw);

  chat.addEventListener("buttonPressed", (e) => {
    if (e.button in BUTTONS) set(value() + BUTTONS[e.button] * setting("toy_step_"), "button");
    else if (e.button?.startsWith("toy_btn_cum")) set(100, "cum_button");
  });
  for (const [name, delta] of Object.entries(VOICE))
    chat.addEventListener("action:" + name, () => {
      if (value() < 100) set(value() + Math.round(delta * setting("toy_voice_") / 100), "voice"); // "wait" after the climax must not restart the motion
    });
  chat.addEventListener("action:toy_limit_cum", () => set(100, "voice"));
  chat.addEventListener("action:toy_climax", () => set(100, "ai"));

  chat.addEventListener("generating", () => { state.generating = true; });
  chat.addEventListener("generatingComplete", () => {
    state.generating = false;
    draw(); // a page refresh clears the HUD: this brings it back
  });
  chat.addEventListener("speechStart", () => { state.speaking = true; });
  chat.addEventListener("speechComplete", () => { state.speaking = false; });
}
