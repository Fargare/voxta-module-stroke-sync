"""
Builds the scenarios of the module: "Stroker Play" here, the one with hand and mouth in hand_mouth.py. Each is one
scenario for every language.

    python scenario/build_scenario.py            writes the scenario to scenario/out (then run pack.py)
    python scenario/build_scenario.py --check    fails when it is out of date

Motions come from the module's actions.json. A motion the AI or a button picks sets the flag toypace_<motion>, which the
module follows. The climax meter is a script (scripts/meter.js). The ids differ from the scenario of the Python version,
so both can be installed.

The module sets toy_ui_<language> from its settings: buttons and the meter window follow it. What goes into the
conversation follows the character's language instead, so that a button never pulls her into another one.
To add a language: a file in scenario/lang, and the choice in ModuleConfigurationProvider.cs.
"""
import hashlib
import json
import re
import sys
import uuid
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
VOXTA_UI_SCENARIO = "53958f45-47be-40d1-d2eb-dd5b476769fa"  # Voxta UI 標準シナリオ / default Voxta UI scenario
MODULE = ROOT / "Voxta.Modules.StrokeSync"
# Voxta updates an installed scenario only when its version changes, so it always has the module's.
VERSION = json.loads((MODULE / "module.json").read_text(encoding="utf-8"))["version"]
CREATED = "2026-12-16T00:00:00+00:00"  # fixed: the same sources always give the same file
FLAG_PREFIX = "toypace_"
SCENARIO_FLAG = "toy_scenario"
UI_FLAG_PREFIX = "toy_ui_"  # language of the screen, set by the module
FALLBACK = "en"
REPLY_FLAG = "toy_reply"
INSERT_FLAG = "toy_inserted"
OUT_FLAG = "toy_out"  # pulled out after a climax, not just "not yet" / 抜いたあと
MISSING_FLAG = "toy_missing"  # set by meter.js when the module does not answer
INSERT_PACE = "toy_slow"
BUTTON_PACES = ["toy_stop", "toy_slow", "toy_medium", "toy_fast", "toy_intense", "toy_wave", "toy_edging"]
CAN_MOVE = "toy_inserted && !toy_spent"
CAN_INSERT = "!toy_inserted && !toy_spent"
CAN_PULL_OUT = "toy_inserted && toy_spent"
# Voxta の FunctionTiming（ファイル形式では数値）/ numeric FunctionTiming values
TIMING = {"AfterUserMessage": 0, "AfterAssistantMessage": 2, "Button": 4}
CAME_FLAG = "toy_came"  # climaxed before in this chat / このチャットですでに絶頂した
SPENT_FLAG = "toy_spent"  # just climaxed: the module holds the device still
LIMIT_LAYER = "limit"
# 声（ユーザーの発言）から AI が選ぶ。増減は meter.js / chosen from what the user says; meter.js moves the meter
LIMIT_ACTIONS = [
    ("toy_limit_same", "DEFAULT. Choose this unless one of the other options clearly and explicitly applies: the user "
                       "did not plainly say how close he is to coming (requests, desires, impatience, dirty talk, "
                       "questions and general excitement all count as no change)."),
    ("toy_limit_up", "The user explicitly says it feels really good or moans with pleasure."),
    ("toy_limit_close", "The user explicitly says he is about to come / is close to coming (e.g. \"I'm going to come\", "
                        "\"I'm close\"). Wanting more or being impatient does NOT count."),
    ("toy_limit_down", "The user explicitly asks to slow down, wait or stop because he wants to hold back."),
    ("toy_limit_cum", "The user explicitly says he is coming / ejaculating right now."),
]

# ---------------------------------------------------------------------------
# キャラクター（LLM）に伝える文: 両方の版で英語 / text for the LLM (English in both editions)
# ストローク機器の「上」= 腰を浮かせて先端近くまで抜ける、「下」= 腰を落として根元まで入る
# ---------------------------------------------------------------------------
PACE_TEXT = {
    "toy_stop": "Right now {{ char }} is not moving her hips at all.",
    "toy_tease": "Right now {{ char }} is on top of {{ user }}, teasing him by sinking down only onto the tip "
                 "and rising off it again, slowly and playfully, never taking him deeper.",
    "toy_tip": "Right now {{ char }} is bouncing quickly and shallowly on just the tip of {{ user }}'s cock, "
               "keeping only the head inside her.",
    "toy_slow": "Right now {{ char }} is riding {{ user }} slowly and deeply, lowering herself all the way down "
                "and rising up again, taking her time.",
    "toy_deep_slow": "Right now {{ char }} is riding {{ user }} in very slow, full-length motions: lifting until only "
                     "the tip is inside, pausing, then sinking all the way down to the base.",
    "toy_base": "Right now {{ char }} is seated all the way down on {{ user }}, grinding her hips with short, "
                "deep movements so he stays buried inside her.",
    "toy_medium": "Right now {{ char }} is riding {{ user }} at a steady, rhythmic, moderate pace.",
    "toy_riding": "Right now {{ char }} is bouncing on {{ user }}: rising slowly, then dropping her hips down hard "
                  "onto him, over and over.",
    "toy_wave": "Right now {{ char }} is riding {{ user }} in rolling waves, her hips swelling from slow to fast "
                "and easing back again.",
    "toy_pulse": "Right now {{ char }} is riding {{ user }} in pulsing bursts: quick rushes of fast bouncing, "
                 "then slower, deeper strokes.",
    "toy_build_up": "Right now {{ char }} is riding {{ user }} and steadily speeding up her hips, stroke by stroke, "
                    "building him toward the edge.",
    "toy_fast": "Right now {{ char }} is riding {{ user }} fast and eagerly, bouncing hard on his cock.",
    "toy_edging": "Right now {{ char }} is edging {{ user }} from on top: riding him fast to the brink, then "
                  "suddenly freezing with him inside her and holding still, then starting again.",
    "toy_playful": "Right now {{ char }} is riding {{ user }} unpredictably, changing speed and depth on a whim "
                   "to keep him guessing.",
    "toy_intense": "Right now {{ char }} is riding {{ user }} as fast and hard as she can, slamming her hips down, "
                   "pushing him to the edge.",
    "toy_squeeze": "Right now {{ char }} is seated deep on {{ user }}, squeezing tight around him and rocking "
                   "her hips in tiny, quick movements.",
    "toy_climax": "{{ user }} has just come inside {{ char }} while she rode him through it at full speed.",
    "toy_afterglow": "Right now {{ char }} is still on top of {{ user }} in the afterglow, rocking her hips "
                     "very gently and lingeringly with him still inside her.",
}
ACTION_DESC = {
    "toy_keep": "Nothing about how she is moving her hips changed in this message; the current rhythm simply continues.",
    "toy_stop": "She stops moving her hips, holds still, gets off the user, or the sex is over.",
    "toy_insert": "In this message his cock goes inside her, for the first time or again after it came out: she guides him in and sinks down onto "
                  "him, or she lets the user push inside her (because he asked for it or she wants it).",
    "toy_pull_out": "In this message his cock clearly and completely comes out of her after the climax: she lifts herself "
                    "off him, or he pulls out. Resting, trembling or holding still with him inside does NOT count.",
    "toy_tease": "She teases from on top: sinks onto only the tip and rises off again, slowly and playfully.",
    "toy_tip": "She bounces quickly and shallowly with only the tip inside her.",
    "toy_slow": "She rides slowly, deeply and sensually, taking her time.",
    "toy_deep_slow": "She rides in very slow, full-length strokes, lifting to the tip and sinking all the way down.",
    "toy_base": "She sits all the way down and grinds her hips with short, deep movements.",
    "toy_medium": "She rides at a steady, rhythmic, moderate pace; things are heating up.",
    "toy_riding": "She bounces: rising slowly and dropping her hips down hard, over and over.",
    "toy_wave": "Her riding swells from slow to fast and eases back again, in waves.",
    "toy_pulse": "She rides in bursts: quick rushes of fast bouncing alternating with slower strokes.",
    "toy_build_up": "She starts slow and steadily speeds up her riding, pushing toward the edge.",
    "toy_fast": "She rides fast and eagerly; she is excited and passionate.",
    "toy_edging": "She edges the user: rides him fast to the brink, then suddenly freezes and holds still, then starts again.",
    "toy_playful": "She rides unpredictably, changing speed and depth on a whim.",
    "toy_intense": "She rides as fast and hard as possible, wild and rough, approaching climax.",
    "toy_squeeze": "She stays seated deep, squeezing tight and rocking her hips in tiny, quick movements.",
    "toy_climax": "The user (or she) reaches orgasm / climax right now.",
    "toy_afterglow": "Calm afterglow: she slows to a very gentle rocking on top after climax.",
}
DEVICE_CONTEXT = (
    "Scene premise: {{ char }} is on top of {{ user }} in the cowgirl position, straddling him while he lies on "
    "his back. At the start he is NOT inside her yet; he goes inside only when she or {{ user }} wants it. "
    "Once inside, {{ char }} controls the pace with her hips. "
    "{{ user }} is wearing a real, connected stroker device that physically reproduces her riding: "
    "when she rises, he feels himself slide out toward the tip; when she sinks down, he feels himself go deep. "
    "So describe her hips, depth and rhythm to match the current motion. "
    "When she changes her pace in the story (stops, teases, slows down, speeds up, goes all out), "
    "the device follows her. "
    "Sometimes {{ user }} takes the initiative himself, gripping her hips and thrusting up from below at his own pace; "
    "then the device follows him, and {{ char }} reacts to being taken that way."
)
NOT_INSERTED_CONTEXT = (
    "Current state: NOT inserted yet. {{ char }} is straddling {{ user }} in the cowgirl position, but his cock is "
    "not inside her. She can only rub against him, tease him with her body, kiss him or talk; she cannot ride him yet. "
    "He goes inside her only when she decides to take him in, or when {{ user }} wants it and she lets him."
)
PULLED_OUT_CONTEXT = (
    "Current state: pulled out. After they climaxed together, {{ user }}'s cock came out of {{ char }}. She is still "
    "straddling him in the cowgirl position, but he is not inside her now. She can rub against him, kiss him or talk, "
    "but she cannot ride him. He goes inside her AGAIN only when she decides to take him back in, or when {{ user }} "
    "wants it and she lets him."
)
INSERTED_CONTEXT = "Current state: inserted. {{ user }}'s cock is inside {{ char }} while she straddles him in the cowgirl position."

# シナリオ一覧に出る文は英語だけ / what the scenario list shows: English only
NAME = "Stroker Play with Intiface"  # "Stroker Play" is the one of the Python version
DESCRIPTION = ("Requires Intiface Central and the Stroke Sync module. Play with a stroker (The Handy, etc.) and any character "
    "(cowgirl position, starting before insertion).")
README = ("A scenario that links Voxta to a stroker (The Handy, etc.) through Intiface Central.\n\n"
    "Requires:\n"
    "- Intiface Central (free), running with its server started\n"
    "- a stroker that Intiface supports\n"
    "- the Stroke Sync module\n\n"
    "Premise: the character straddles you in the cowgirl position, but you are not inside her yet. "
    "Insertion happens when she wants it (the AI reads it from her reply) or when you press \"🍆 Insert\"; "
    "then the motion starts. The motion buttons appear after insertion. The device's up/down matches her "
    "hips rising (out to the tip) and sinking (all the way down).\n\n"
    "1. Start Intiface Central, connect your device, and turn on Stroke Sync in the character's Augmentations\n"
    "2. Start a chat with any character using this scenario\n"
    "3. The AI picks a motion to match her replies. The on-screen buttons switch it too, "
    "and she answers when you press one\n"
    "4. The climax meter (0-100) is shared by both of you. Raise or lower it with ➕ ➖ or by voice "
    "(\"feels good\", \"I'm close\", \"wait\"...). At 100 you both come and the motion stops\n\n"
    "Language: the buttons and the meter follow the Language setting of the Stroke Sync module (8 languages). "
    "What goes into the conversation follows the character's language.")

# 画面と会話の文: 言語ごとに1ファイル / texts of the screen and of the conversation, one file per language
TEXT = {p.stem: json.loads(p.read_text(encoding="utf-8")) for p in sorted((HERE / "lang").glob("*.json"))}


def same_shape(a, b, where: str):
    """Every language has the texts of the fallback, with the same {{ names }} in them."""
    assert type(a) is type(b), where
    if isinstance(a, dict):
        assert a.keys() == b.keys(), f"{where}: {a.keys() ^ b.keys()}"
        for k in a:
            same_shape(a[k], b[k], f"{where}.{k}")
    else:
        assert a.strip(), f"{where} is empty"
        assert set(re.findall(r"{.*?}", a)) <= set(re.findall(r"{.*?}", b)) | {"{{ user }", "{{ char }"}, where


for _lang in TEXT:
    same_shape(TEXT[_lang], TEXT[FALLBACK], _lang)


def uid(name: str) -> str:
    # "ja" from when there was one scenario per language: the Japanese one became this one
    return str(uuid.uuid5(uuid.UUID("8f3b6a10-2c4d-4e5f-9a7b-1c2d3e4f5a6b"), f"stroke-sync:ja:{name}"))


def choose(by_lang: dict[str, str], *tests: str) -> str:
    """One Voxta template that shows the text of the first language whose test holds, and FALLBACK without any."""
    cases = [(test.format(lang), text) for test in tests for lang, text in by_lang.items()
             if lang != FALLBACK or test != tests[-1]]
    return "".join(f"{{{{ {'else if' if i else 'if'} {test} }}}}{text}" for i, (test, text) in enumerate(cases)) \
        + f"{{{{ else }}}}{by_lang[FALLBACK]}{{{{ end }}}}"


def on_screen(by_lang: dict[str, str]) -> str:
    return choose(by_lang, f'has_flag "{UI_FLAG_PREFIX}{{}}"', 'lang == "{}"')


def in_chat(by_lang: dict[str, str]) -> str:
    return choose(by_lang, 'lang == "{}"')


def label(key: str) -> str:
    return on_screen({lang: tx["buttons"][key] for lang, tx in TEXT.items()})


def said(group: str, key: str = "") -> str:
    return in_chat({lang: tx[group][key] if key else tx[group] for lang, tx in TEXT.items()})


def stroker_play_script(pace_names: list[str]) -> str:
    talk = {"cum": said("notes", "climax"), "cumOut": said("notes", "climax_outside"),
            "cumAgain": said("notes", "climax_again"), "cumOutAgain": said("notes", "climax_outside_again"),
            "react": {at: said("react", at) for at in TEXT[FALLBACK]["react"]},
            "reactAgain": {at: said("react_again", at) for at in TEXT[FALLBACK]["react_again"]}}
    return index_script(pace_names, TEXT, talk)


def index_script(pace_names: list[str], text: dict, talk: dict, *, solo=False, new_chat=()) -> str:
    stop = [FLAG_PREFIX + "toy_stop"] + [f"!{FLAG_PREFIX}{n}" for n in pace_names if n != "toy_stop"]
    meter = {"screen": {lang: dict(tx["window"], paces={FLAG_PREFIX + n: tx["paces"][n] for n in pace_names})
                        for lang, tx in text.items()},
             "talk": talk, "stopFlags": stop, **({"solo": True} if solo else {})}
    cleared = "".join(f', "!{flag}"' for flag in (INSERT_FLAG, OUT_FLAG, *new_chat))[2:]
    return f"""import {{ chat }} from "@voxta";
import "../base/index"; // the default Voxta UI scenario (avatars, expressions)
import {{ startMeter }} from "./meter";

const meter = {json.dumps(meter, ensure_ascii=False, indent=2)};

// Always begin stopped, with nothing left over from the last time.
function begin() {{
  chat.setFlags("{SCENARIO_FLAG}", "!{REPLY_FLAG}", ...meter.stopFlags);
}}
chat.addEventListener("init", begin);
// Only a new chat: a resumed one keeps its position, and the meter window closed if the user closed it.
chat.addEventListener("start", () => {{
  chat.setFlags({cleared});
  chat.appTrigger("ShowHud"); // the app remembers the window's X for every later chat
}});

startMeter(meter);
"""


def pace_effect(pace: str | None, pace_names: list[str], note: str = "") -> dict:
    e = {"MaxSentences": 2 if note else 0, "MaxTokens": 0}
    if pace:
        e["SetFlags"] = [FLAG_PREFIX + pace] + ["!" + FLAG_PREFIX + n for n in pace_names if n != pace]
    if note:
        e["Note"] = note  # 画面に文字で出す（ナレーターは使わない）/ shown on screen, no narrator
        e["SetFlags"] = e.get("SetFlags", []) + [REPLY_FLAG]  # モジュールに返答を頼む / ask the module for a reply
    return e


def button(key, name, filt, eff, **more):
    return {"EvaluateNextEvent": False, "Id": uid("event:" + name), "Name": name, "Timing": TIMING["Button"],
            "Description": label(key), "Disabled": False, "Once": False, "FlagsFilter": filt, "Effect": eff, **more}


def build(actions: list[dict]) -> str:
    pace_names = [a["name"] for a in actions if not a.get("keep")]

    def action(name, desc, timing, layer, filt, eff):
        return {"Layer": layer, "Arguments": [], "FinalLayer": False, "Id": uid("action:" + name), "Name": name,
                "Timing": TIMING[timing], "CancelReply": False, "Description": desc, "Disabled": False,
                "Once": False, "FlagsFilter": filt, "Effect": eff}

    # 動き: 止める・そのままはいつでも、ほかは挿入してから / stop & keep always, others after insertion
    sc_actions = [action(a["name"], ACTION_DESC.get(a["name"], a.get("description", "")), "AfterAssistantMessage",
                         "toy", "" if a.get("keep") or a["name"] == "toy_stop" else CAN_MOVE,
                         # 絶頂は meter.js が 100 にして止める / meter.js turns a climax into 100, which stops
                         pace_effect(None if a.get("keep") else "toy_stop" if a["name"] == "toy_climax" else a["name"],
                                     pace_names)) for a in actions]
    eff = pace_effect(INSERT_PACE, pace_names)
    eff["SetFlags"] = [INSERT_FLAG, "!" + OUT_FLAG] + eff["SetFlags"]
    sc_actions.append(action("toy_insert", ACTION_DESC["toy_insert"], "AfterAssistantMessage", "toy",
                             CAN_INSERT, eff))
    eff = pace_effect("toy_stop", pace_names)
    eff["SetFlags"] = ["!" + INSERT_FLAG, OUT_FLAG] + eff["SetFlags"]
    sc_actions.append(action("toy_pull_out", ACTION_DESC["toy_pull_out"], "AfterAssistantMessage", "toy",
                             CAN_PULL_OUT, eff))
    # 限界ポイント: 声 / climax meter by voice
    for name, desc in LIMIT_ACTIONS:
        sc_actions.append(action(name, desc, "AfterUserMessage", LIMIT_LAYER, "", pace_effect(None, pace_names)))

    # ボタン / buttons
    # モジュールがいないという知らせ。押せない / says that the module is not here; cannot be pressed
    events = [button("missing", "toy_btn_missing", MISSING_FLAG, pace_effect(None, pace_names),
                     DisabledFlagsFilter=MISSING_FLAG)]
    eff = pace_effect(INSERT_PACE, pace_names, said("notes", "toy_insert"))
    eff["SetFlags"] = [INSERT_FLAG, "!" + OUT_FLAG] + eff["SetFlags"]
    events.append(button("toy_insert", "toy_btn_insert", CAN_INSERT, eff))
    eff = pace_effect("toy_stop", pace_names, said("notes", "toy_pull_out"))
    eff["SetFlags"] = ["!" + INSERT_FLAG, OUT_FLAG] + eff["SetFlags"]
    events.append(button("toy_pull_out", "toy_btn_pull_out", CAN_PULL_OUT, eff))
    for pace in BUTTON_PACES:
        events.append(button(pace, pace.replace("toy_", "toy_btn_"), INSERT_FLAG if pace == "toy_stop" else CAN_MOVE,
                             pace_effect(pace, pace_names, said("notes", pace))))
    events.append(button("toy_kiss", "toy_btn_kiss", "", pace_effect(None, pace_names, said("notes", "toy_kiss"))))
    events.append(button("meter_up", "toy_btn_limit_up", "!" + SPENT_FLAG, pace_effect(None, pace_names)))
    events.append(button("meter_down", "toy_btn_limit_down", "", pace_effect(None, pace_names)))
    # 挿入前と挿入後、1回目と2回目からで文を変える / different text before/after insertion, and from the second time on
    for name, note, inside in (("", "", INSERT_FLAG), ("_out", "_outside", "!" + INSERT_FLAG)):
        for again, came in (("", "!" + CAME_FLAG), ("_again", CAME_FLAG)):
            events.append(button("climax", "toy_btn_cum" + name + again, f"{inside} && {came} && !{SPENT_FLAG}",
                                 pace_effect("toy_stop", pace_names, said("notes", "climax" + note + again))))

    def ctx(name, text, filt=""):
        return {"Id": uid("context:" + name), "Name": name, "Text": text, "Disabled": False, "FlagsFilter": filt}
    contexts = [ctx("toy_device", DEVICE_CONTEXT), ctx("toy_reply_style", said("reply_style")),
                ctx("toy_not_inserted", NOT_INSERTED_CONTEXT, f"!{INSERT_FLAG} && !{OUT_FLAG}"),
                ctx("toy_pulled_out", PULLED_OUT_CONTEXT, f"!{INSERT_FLAG} && {OUT_FLAG}"),
                ctx("toy_inserted", INSERTED_CONTEXT, INSERT_FLAG)]
    for n in pace_names:
        contexts.append(ctx("toy_now_" + n, PACE_TEXT.get(n, next(a.get("description", "") for a in actions
                                                                  if a["name"] == n)), FLAG_PREFIX + n))

    return scenario_json(NAME, DESCRIPTION, README, uid("scenario"), sc_actions, contexts, events,
                         {"index": stroker_play_script(pace_names),
                          "meter": (HERE / "scripts" / "meter.js").read_text(encoding="utf-8")})


def scenario_json(name, description, readme, scenario_id, actions, contexts, events, scripts: dict[str, str]) -> str:
    scenario = {
        "ParentId": VOXTA_UI_SCENARIO, "Client": "Voxta.Talk",
        "AppConfiguration": {"Voxta.Talk": {"view": "stage"}},  # the meter window shows only there
        "Creator": "fargare", "Description": description, "Variables": [],
        "SharedScripts": [{"Name": n, "Content": content} for n, content in scripts.items()],
        "Actions": actions, "Contexts": contexts, "ExplicitContent": 1, "ChatFlow": 0, "ChatStyle": 4,
        "Template": "", "Messages": "", "SystemPromptOverrideType": 0, "MemoryBooks": [], "Roles": [],
        "Events": events, "Name": name, "Readme": readme, "Version": VERSION,
        "DateCreated": CREATED, "DateModified": CREATED, "Id": scenario_id,
    }
    return json.dumps(scenario, ensure_ascii=False, indent=2) + "\n"


class Output:
    """The files of one scenario. pack.py turns the .json and the picture into the .voxpak."""

    def __init__(self, name: str, thumbnail: str):
        self.name = name
        self.json = HERE / "out" / f"{name}.json"
        self.pak = MODULE / "Assets" / f"{name}.voxpak"
        self.files = {"thumbnail.png": HERE / thumbnail}  # path in the package -> file. 576x384, from the .svg beside it

    def digests(self, text: str) -> dict:
        files = hashlib.sha256()
        for path, file in self.files.items():
            files.update(path.encode() + file.read_bytes())
        return {"scenario": hashlib.sha256(text.encode()).hexdigest(), "files": files.hexdigest()}


PLAY = Output("StrokerPlay", "thumbnail.png")
HAND_MOUTH = Output("StrokerPlayHandMouth", "thumbnail-hand-mouth.png")
OUTPUTS = [PLAY, HAND_MOUTH]
PACKED = HERE / "out" / "packed.json"  # pack.py notes here what each .voxpak was made from


def main():
    import hand_mouth  # it uses this file
    actions = json.loads((MODULE / "Assets" / "actions.json").read_text(encoding="utf-8"))["actions"]
    texts = {PLAY: build(actions), HAND_MOUTH: hand_mouth.build(actions)}
    packed = json.loads(PACKED.read_text(encoding="utf-8")) if PACKED.exists() else {}
    for output, text in texts.items():
        if "--check" not in sys.argv:
            output.json.parent.mkdir(exist_ok=True)
            output.json.write_text(text, encoding="utf-8", newline="\n")
        elif (not output.json.exists() or output.json.read_text(encoding="utf-8") != text
              or packed.get(output.name) != output.digests(text)):
            raise SystemExit("Out of date, run scenario/build_scenario.py and scenario/pack.py")
        print(f"{output.name} {VERSION}: OK")


if __name__ == "__main__":
    main()
