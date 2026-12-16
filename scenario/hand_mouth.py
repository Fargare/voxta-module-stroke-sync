"""
The second scenario: she kneels in front of him and uses her hand or her mouth. build_scenario.py builds it.

Motions, meter and buttons are those of the first one. The flags mean: toy_inserted = she is at it, toy_out = she let
go, toy_mouth = with her mouth (without it: with her hand). Here only he climaxes. voice.js muffles her voice.
Texts: lang-hand-mouth/<language>.json, over those of lang/. What is in neither is in English.
"""
import copy
import json

import build_scenario as base
from build_scenario import (BUTTON_PACES, CAME_FLAG, CAN_INSERT, CAN_MOVE, CAN_PULL_OUT, FALLBACK, FLAG_PREFIX, HERE,
                            INSERT_FLAG, INSERT_PACE, LIMIT_ACTIONS, LIMIT_LAYER, MISSING_FLAG, OUT_FLAG, SPENT_FLAG,
                            in_chat, on_screen, pace_effect)

MOUTH_FLAG = "toy_mouth"
NAME = "Stroker Play with Intiface (HJ & BJ)"
DESCRIPTION = ("Requires Intiface Central and the Stroke Sync module. Play with a stroker (The Handy, etc.) and any "
    "character. She kneels in front of you and uses her hand or her mouth.")
README = ("A scenario that links Voxta to a stroker (The Handy, etc.) through Intiface Central.\n\n"
    "Requires:\n"
    "- Intiface Central (free), running with its server started\n"
    "- a stroker that Intiface supports\n"
    "- the Stroke Sync module\n\n"
    "Premise: you sit on a chair and the character kneels in front of you, not touching you yet. She starts when she "
    "wants to (the AI reads it from her reply) or when you press \"🖐 Hand\" or \"👄 Mouth\". The same buttons switch "
    "between the two later, and she may switch by herself. The device's up/down matches her strokes: up is the tip, "
    "down is the base.\n\n"
    "1. Start Intiface Central, connect your device, and turn on Stroke Sync in the character's Augmentations\n"
    "2. Start a chat with any character using this scenario\n"
    "3. The AI picks a motion to match her replies. The on-screen buttons switch it too, "
    "and she answers when you press one\n"
    "4. The climax meter (0-100) is yours. Raise or lower it with ➕ ➖ or by voice "
    "(\"feels good\", \"I'm close\", \"wait\"...). At 100 you come and the motion stops\n"
    "5. Her voice sounds muffled while her mouth is moving on you\n\n"
    "Language: the buttons and the meter follow the Language setting of the Stroke Sync module (8 languages). "
    "What goes into the conversation follows the character's language.")

DEVICE_CONTEXT = (
    "Scene premise: {{ user }} is sitting on a chair, and {{ char }} is kneeling on the floor between his knees. "
    "She pleasures him with her hand or with her mouth; she is never on top of him and there is no intercourse in this "
    "scene. At the start she is NOT touching his cock yet; she begins only when she or {{ user }} wants it. "
    "{{ user }} is wearing a real, connected stroker device that physically reproduces what she does: "
    "when her hand or lips move up, he feels it at the tip; when they move down, he feels it at the base. "
    "So describe her rhythm and depth to match the current motion. "
    "When she changes her pace in the story (stops, teases, slows down, speeds up, goes all out), the device follows her. "
    "{{ user }} may also ask for a pace; then she decides how to give it to him."
)
NOT_STARTED = ("Current state: NOT touching him yet. {{ char }} is kneeling between {{ user }}'s knees, but neither her "
    "hand nor her mouth is on his cock. She can only tease him with words, looks and her breath, or touch his legs. She "
    "begins only when she decides to, or when {{ user }} wants it and she agrees.")
LET_GO = ("Current state: she let go. After he climaxed, {{ char }} took her hand and mouth off {{ user }}. She is still "
    "kneeling between his knees. She can talk, tease or touch his legs. She begins AGAIN only when she decides to, or when "
    "{{ user }} wants it and she agrees.")
WITH_HAND = ("Current state: {{ char }} is using her HAND on {{ user }}'s cock. Her mouth is free, so she can talk, "
    "smile and look up at him.")
WITH_MOUTH = ("Current state: {{ char }} has {{ user }}'s cock in her MOUTH and is moving. She cannot talk clearly: let her words come "
    "out short and muffled, or when she comes off him for a breath, and say more with her eyes, hums and breathing.")
MOUTH_STILL = ("Current state: {{ char }} is using her MOUTH on {{ user }}, but she is not moving right now. His cock is at her "
    "lips, not in her mouth, so she talks clearly and normally, without muffled words.")

# {w}: "with her hand" / "with her mouth"
PACE_TEXT = {
    "toy_stop": "Right now {{ char }} is not moving at all.",
    "toy_tease": "Right now {{ char }} is teasing {{ user }} {w}, lightly and slowly, only around the tip.",
    "toy_tip": "Right now {{ char }} is working quickly on just the tip of {{ user }}'s cock {w}.",
    "toy_slow": "Right now {{ char }} is pleasuring {{ user }} {w} in slow, deep strokes, taking her time.",
    "toy_deep_slow": "Right now {{ char }} is pleasuring {{ user }} {w} in very slow, full-length strokes, from the base to the tip.",
    "toy_base": "Right now {{ char }} stays down at the base of {{ user }}'s cock {w}, with short, deep movements.",
    "toy_medium": "Right now {{ char }} is pleasuring {{ user }} {w} at a steady, moderate pace.",
    "toy_riding": "Right now {{ char }} is drawing up slowly and then going down hard on {{ user }} {w}, over and over.",
    "toy_wave": "Right now {{ char }} is pleasuring {{ user }} {w} in waves, from slow to fast and back again.",
    "toy_pulse": "Right now {{ char }} is pleasuring {{ user }} {w} in bursts: quick rushes, then slower strokes.",
    "toy_build_up": "Right now {{ char }} is steadily speeding up {w}, building {{ user }} toward the edge.",
    "toy_fast": "Right now {{ char }} is pleasuring {{ user }} {w} fast and eagerly.",
    "toy_edging": "Right now {{ char }} is edging {{ user }} {w}: fast to the brink, then suddenly still, then starting again.",
    "toy_playful": "Right now {{ char }} is playing with {{ user }} {w} unpredictably, changing speed and depth on a whim.",
    "toy_intense": "Right now {{ char }} is pleasuring {{ user }} {w} as fast and hard as she can, pushing him to the edge.",
    "toy_squeeze": "Right now {{ char }} holds {{ user }} tight at the base {w}, squeezing with tiny, quick movements.",
    "toy_climax": "{{ user }} has just climaxed while {{ char }} pleasured him {w}.",
    "toy_afterglow": "Right now {{ char }} is soothing {{ user }} {w} after his climax, very gently and slowly.",
}
ACTION_DESC = {
    "toy_keep": "Nothing about how she is moving changed in this message; the current rhythm simply continues.",
    "toy_stop": "She stops moving and holds still, or it is over.",
    "toy_tease": "She teases lightly and slowly, only around the tip.",
    "toy_tip": "She works quickly on just the tip.",
    "toy_slow": "She goes slowly, deeply and sensually, taking her time.",
    "toy_deep_slow": "She goes in very slow, full-length strokes from the base to the tip.",
    "toy_base": "She stays down at the base with short, deep movements.",
    "toy_medium": "She keeps a steady, moderate pace; things are heating up.",
    "toy_riding": "She draws up slowly and goes down hard, over and over.",
    "toy_wave": "Her pace swells from slow to fast and eases back again, in waves.",
    "toy_pulse": "She goes in bursts: quick rushes alternating with slower strokes.",
    "toy_build_up": "She starts slow and steadily speeds up, pushing him toward the edge.",
    "toy_fast": "She goes fast and eagerly.",
    "toy_edging": "She edges the user: fast to the brink, then suddenly still, then starting again.",
    "toy_playful": "She is unpredictable, changing speed and depth on a whim.",
    "toy_intense": "She goes as fast and hard as possible, to make him come.",
    "toy_squeeze": "She holds him tight at the base, squeezing with tiny, quick movements.",
    "toy_climax": "The user reaches orgasm / climax right now.",
    "toy_afterglow": "She soothes him very gently and slowly after his climax.",
}


def merged(over: dict, under: dict) -> dict:
    out = copy.deepcopy(under)
    for k, v in over.items():
        out[k] = merged(v, out.get(k, {})) if isinstance(v, dict) else v
    return out


def texts() -> dict:
    own = {p.stem: json.loads(p.read_text(encoding="utf-8")) for p in sorted((HERE / "lang-hand-mouth").glob("*.json"))}
    for lang in own:
        base.same_shape(own[lang], own[FALLBACK], "hand-mouth " + lang)
    return {lang: merged(own.get(lang, own[FALLBACK]), tx) for lang, tx in base.TEXT.items()}


TEXT = texts()


def uid(name: str) -> str:
    return base.uid("hand-mouth:" + name)


def said(group: str, key: str = "") -> str:
    return in_chat({lang: tx[group][key] if key else tx[group] for lang, tx in TEXT.items()})


def index_script(pace_names: list[str]) -> str:
    talk = {name + ("Again" if again else ""): said("notes", key + again)
            for name, key in (("cum", "climax"), ("cumMouth", "climax_mouth"), ("cumOut", "climax_outside"))
            for again in ("", "_again")}
    talk["react"] = {at: said("react", at) for at in TEXT[FALLBACK]["react"]}
    talk["reactAgain"] = {at: said("react_again", at) for at in TEXT[FALLBACK]["react_again"]}
    return 'import "./voice";\n' + base.index_script(pace_names, TEXT, talk, solo=True, new_chat=[MOUTH_FLAG])


def button(key, name, filt, eff, **more):
    e = base.button("missing", name, filt, eff, **more)
    return {**e, "Id": uid("event:" + name), "Description": on_screen({lang: tx["buttons"][key] for lang, tx in TEXT.items()})}


def build(actions: list[dict]) -> str:
    pace_names = [a["name"] for a in actions if not a.get("keep")]

    def effect(pace=None, note="", flags=()):
        e = pace_effect(pace, pace_names, said("notes", note) if note else "")
        if flags:
            e["SetFlags"] = [*flags, *e.get("SetFlags", [])]
        return e

    def action(name, desc, filt, eff, timing="AfterAssistantMessage", layer="toy"):
        return {"Layer": layer, "Arguments": [], "FinalLayer": False, "Id": uid("action:" + name), "Name": name,
                "Timing": base.TIMING[timing], "CancelReply": False, "Description": desc, "Disabled": False,
                "Once": False, "FlagsFilter": filt, "Effect": eff}

    mouth, hand = MOUTH_FLAG, "!" + MOUTH_FLAG
    begin = [INSERT_FLAG, "!" + OUT_FLAG]
    let_go = ["!" + INSERT_FLAG, OUT_FLAG]

    sc_actions = [action(a["name"], ACTION_DESC[a["name"]], "" if a.get("keep") or a["name"] == "toy_stop" else CAN_MOVE,
                         effect(None if a.get("keep") else "toy_stop" if a["name"] == "toy_climax" else a["name"]))
                  for a in actions]
    sc_actions += [
        action("toy_start_hand", "In this message she takes his cock in her hand, for the first time or again after she "
               "had let go.", CAN_INSERT, effect(INSERT_PACE, flags=[*begin, hand])),
        action("toy_start_mouth", "In this message she takes his cock in her mouth or starts licking it, for the first "
               "time or again after she had let go.", CAN_INSERT, effect(INSERT_PACE, flags=[*begin, mouth])),
        action("toy_to_mouth", "She was using her hand, and in this message she clearly takes him into her mouth.",
               f"{CAN_MOVE} && {hand}", effect(flags=[mouth])),
        action("toy_to_hand", "She was using her mouth, and in this message she clearly takes her mouth off him and goes "
               "on with her hand. Coming up for a short breath does NOT count.", f"{CAN_MOVE} && {mouth}", effect(flags=[hand])),
        action("toy_let_go", "In this message she clearly takes her hand and mouth off him after his climax. Resting or "
               "holding still does NOT count.", CAN_PULL_OUT, effect("toy_stop", flags=let_go)),
    ]
    sc_actions += [action(name, desc, "", effect(), "AfterUserMessage", LIMIT_LAYER) for name, desc in LIMIT_ACTIONS]

    events = [
        button("missing", "toy_btn_missing", MISSING_FLAG, effect(), DisabledFlagsFilter=MISSING_FLAG),
        button("start_hand", "toy_btn_start_hand", CAN_INSERT, effect(INSERT_PACE, "start_hand", [*begin, hand])),
        button("start_mouth", "toy_btn_start_mouth", CAN_INSERT, effect(INSERT_PACE, "start_mouth", [*begin, mouth])),
        button("start_hand", "toy_btn_to_hand", f"{CAN_MOVE} && {mouth}", effect(note="to_hand", flags=[hand])),
        button("start_mouth", "toy_btn_to_mouth", f"{CAN_MOVE} && {hand}", effect(note="to_mouth", flags=[mouth])),
        button("let_go", "toy_btn_let_go", CAN_PULL_OUT, effect("toy_stop", "let_go", let_go)),
        *(button(p, p.replace("toy_", "toy_btn_"), INSERT_FLAG if p == "toy_stop" else CAN_MOVE, effect(p, p))
          for p in BUTTON_PACES),
        button("pat", "toy_btn_pat", "", effect(note="pat")),
        button("meter_up", "toy_btn_limit_up", "!" + SPENT_FLAG, effect()),
        button("meter_down", "toy_btn_limit_down", "", effect()),
    ]
    for name, note, where in (("", "", f"{INSERT_FLAG} && {hand}"), ("_mouth", "_mouth", f"{INSERT_FLAG} && {mouth}"),
                              ("_out", "_outside", "!" + INSERT_FLAG)):
        for again, came in (("", "!" + CAME_FLAG), ("_again", CAME_FLAG)):
            events.append(button("climax", "toy_btn_cum" + name + again, f"{where} && {came} && !{SPENT_FLAG}",
                                 effect("toy_stop", "climax" + note + again)))

    def ctx(name, text, filt=""):
        return {"Id": uid("context:" + name), "Name": name, "Text": text, "Disabled": False, "FlagsFilter": filt}
    contexts = [ctx("toy_device", DEVICE_CONTEXT), ctx("toy_reply_style", said("reply_style")),
                ctx("toy_not_started", NOT_STARTED, f"!{INSERT_FLAG} && !{OUT_FLAG}"),
                ctx("toy_let_go", LET_GO, f"!{INSERT_FLAG} && {OUT_FLAG}"),
                ctx("toy_with_hand", WITH_HAND, f"{INSERT_FLAG} && {hand}"),
                ctx("toy_with_mouth", WITH_MOUTH, f"{INSERT_FLAG} && {mouth} && !{FLAG_PREFIX}toy_stop"),
                ctx("toy_mouth_still", MOUTH_STILL, f"{INSERT_FLAG} && {mouth} && {FLAG_PREFIX}toy_stop")]
    for n in pace_names:
        for where, filt, words in (("hand", hand, "with her hand"), ("mouth", mouth, "with her mouth")):
            contexts.append(ctx(f"toy_now_{n}_{where}", PACE_TEXT[n].replace("{w}", words),
                                f"{FLAG_PREFIX}{n} && {INSERT_FLAG} && {filt}"))

    return base.scenario_json(NAME, DESCRIPTION, README, uid("scenario"), sc_actions, contexts, events,
                              {"index": index_script(pace_names),
                               **{s: (HERE / "scripts" / f"{s}.js").read_text(encoding="utf-8") for s in ("meter", "voice")}})
