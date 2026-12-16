// Her voice is muffled while her mouth moves on him, not when she holds still or he has come. Voxta's own effect, which works in the browser and the desktop app.
import { chat } from "@voxta";

let sent = null;

function follow(again = false) {
  const busy = chat.hasFlag("toy_inserted") && chat.hasFlag("toy_mouth") && !chat.hasFlag("toypace_toy_stop") && !chat.hasFlag("toy_spent");
  const voice = busy ? "muffled" : "";
  if (voice === sent && !again) return;
  sent = voice;
  chat.appTrigger("SetAudioEnvironment", voice); // empty: the normal voice
}

// Buttons, the AI and a new chat all change the flags, and no event tells: look at them.
chat.addEventListener("init", () => chat.setInterval(() => follow(), 0.2));
// The app forgets the effect when its page is opened again. Sending it twice does nothing.
for (const name of ["start", "resume", "generating", "speechStart"]) chat.addEventListener(name, () => follow(true));
