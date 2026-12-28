"""Signature moves: one exaggerated ability per character, built on top of ordinary clips of the same body.

    python tools/character/signature.py <definition.json> --run <folder with 04-toon.glb and facts.json>
        --profile <profile.json> --clip Idle=Idle.fbx --clip Walk=Walking.fbx --clip Run=Running.fbx

The definition's "signature" is {"move": "stretch" | "shiver" | "dodge" | "inflate", "amount": 1}. A move adds helper
bones for the parts that change size and returns new clips. Big changes are prepared by a small opposite one and go past
their goal before settling, otherwise they read as a glitch instead of an ability.
"""

import argparse
import json
import os
import sys

import numpy as np

import character
import exaggerate
import game_profile
import glb
import model as steps
import motion
import rig

FPS = 60        # a shiver needs several samples per shake
LIMBS = {side + bone: side + child for side in ("Left", "Right")
         for bone, child in (("Arm", "ForeArm"), ("ForeArm", "Hand"), ("UpLeg", "Leg"), ("Leg", "Foot"))}
LEGS = tuple(side + bone for side in ("Left", "Right") for bone in ("UpLeg", "Leg", "Foot", "ToeBase"))
CHEST = ("Spine", "Spine1", "Spine2")


def curve(time, keys):
    """Smooth interpolation through (time, value) keys."""
    at, values = np.array(keys, float).T
    i = int(np.clip(np.searchsorted(at, time, "right") - 1, 0, len(at) - 2))
    u = np.clip((time - at[i]) / (at[i + 1] - at[i]), 0, 1)
    return values[i] + (values[i + 1] - values[i]) * u * u * (3 - 2 * u)


class Frame:
    """One pose being built: local rotations, hips, bone positions and scales, and how high the soles should be."""

    def __init__(self, skinned, base, time, speed=1.):
        length = base["times"][-1]
        self.skinned = skinned
        self.pose, self.hips, _, _ = motion.pose_at(skinned, base, (time * speed) % length)
        self.moves, self.scales, self.lift, self.x = {}, {}, 0., 0.
        self.sole = 0.      # height of the soles in the ordinary clip: lift a run by this, or it never lands

    def turn(self, bone, axis, degrees):
        if bone in self.pose:
            self.pose[bone] = rig.rotation(axis, degrees) @ self.pose[bone]

    def bend(self, bones, axis, degrees):
        for bone in bones:
            self.turn(bone, axis, degrees / len(bones))

    def calm(self, other, bones, share):
        """Blends bones towards another pose, for smaller steps."""
        for bone in bones:
            if bone in self.pose:
                a, b = rig.quaternion(self.pose[bone]), rig.quaternion(other[bone])
                mix = a * (1 - share) + b * share * (1 if a @ b >= 0 else -1)
                self.pose[bone] = rig.quat_matrix(mix / np.linalg.norm(mix))

    def longer(self, bone, child, factor, thin=.35):
        """Lengthens the skin of a limb bone and pushes the next joint away by the same factor."""
        rest = self.skinned.local[self.skinned.at[child]][:3, 3]
        self.moves[child] = rest * factor
        if bone + "Long" in self.skinned.at:
            side = factor ** -thin
            self.scales[bone + "Long"] = np.array([side, factor, side])


def bake(skinned, base, seconds, pose_frame, speed=1.):
    """Samples pose_frame(frame, time) over the clip and puts the soles where the ordinary clip has them."""
    times = np.arange(int(round(seconds * FPS)) + 1) / FPS
    ground = skinned.positions[:, 1].min()
    clip = {"times": times, "rotations": np.zeros((len(times), base["rotations"].shape[1], 4)), "hips": np.zeros((len(times), 3)),
            "moves": {}, "scales": {}}
    frames = []
    for time in times:
        # The last frame repeats the first exactly, or a loop would jump.
        frame = Frame(skinned, base, time, speed)
        sole = skinned.deform(frame.pose, frame.hips)[:, 1].min() - ground
        frame.sole = max(sole, 0)
        pose_frame(frame, time)
        low = skinned.deform(frame.pose, frame.hips, frame.moves, frame.scales)[:, 1].min() - ground
        frame.hips = frame.hips + [frame.x, sole + frame.lift - low, 0]
        frames.append(frame)
    moved = sorted({n for f in frames for n in f.moves})
    scaled = sorted({n for f in frames for n in f.scales})
    clip["moves"] = {n: np.array([f.moves.get(n, skinned.local[skinned.at[n]][:3, 3]) for f in frames]) for n in moved}
    clip["scales"] = {n: np.array([f.scales.get(n, np.ones(3)) for f in frames]) for n in scaled}
    for i, frame in enumerate(frames):
        clip["hips"][i] = frame.hips
        for b, name in enumerate(skinned.names[:base["rotations"].shape[1]]):
            q = rig.quaternion(frame.pose[name])
            clip["rotations"][i, b] = -q if i and clip["rotations"][i - 1, b] @ q < 0 else q
    return clip


def limb_bones(skinned):
    """Helper bones along both arms and legs, so that skin stretches evenly instead of at the joint."""
    spot = skinned.world()[:, :3, 3]
    bones = {}
    for bone, child in LIMBS.items():
        along = spot[skinned.at[child]] - spot[skinned.at[bone]]
        bones[bone + "Long"] = (bone, spot[skinned.at[bone]], motion.arc(np.array([0, 1., 0]), along),
                                ([skinned.at[bone]], np.ones(len(skinned.positions))))
    return rig.add_bones(skinned, bones)


def loop(base, least):
    """Whole repeats of a clip lasting at least this long."""
    length = base["times"][-1]
    return length * int(np.ceil(least / length - 1e-6))


def stretch(skinned, clips, amount, **_):
    skinned = limb_bones(skinned)
    tall = np.ptp(skinned.positions[:, 1])
    legs, arms = [(b, c) for b, c in LIMBS.items() if "Leg" in b], [(b, c) for b, c in LIMBS.items() if "Arm" in b]

    def grow(frame, leg, arm, neck):
        for bone, child in legs:
            frame.longer(bone, child, 1 + (leg - 1) * amount)
        for bone, child in arms:
            frame.longer(bone, child, 1 + (arm - 1) * amount)
        frame.moves["Head"] = skinned.local[skinned.at["Head"]][:3, 3] * (1 + (neck - 1) * amount)

    def rise(frame, time):
        size = curve(time, [(0, 1), (.35, .72), (.6, 2.75), (.75, 2.25), (.9, 2.5), (1.05, 2.4), (2., 2.4), (2.2, .8), (2.35, 1.1), (2.5, 1)])
        grow(frame, size, 1 + (size - 1) * .8, 1 + max(size - 1, 0) * .25)
        up = max(size - 1, 0) / 1.4
        for side, sign in (("Left", 1), ("Right", -1)):
            frame.turn(side + "Arm", "z", sign * 55 * up)
        frame.bend(CHEST, "x", 18 * min(size - 1, 0) / -.28)

    run = clips["Run"]
    length = run["times"][-1]
    seconds = 2 * length

    def stride(frame, time):
        """Fast but barely in control: the tall body sways once per two cycles and the head arrives late."""
        pulse = .5 - .5 * np.cos(4 * np.pi * time / length)
        sway = lambda late: amount * np.sin(2 * np.pi * time / seconds - late)
        grow(frame, 2.3 + .4 * pulse, 2. + .5 * pulse, 1.6)
        frame.bend(CHEST, "x", 10 + 8 * sway(.4))
        frame.turn("Hips", "z", 8 * sway(0))
        frame.bend(CHEST, "z", 20 * sway(.7))
        frame.turn("Head", "z", 24 * sway(1.8))
        frame.turn("LeftArm", "z", 34 + 30 * sway(.7))
        frame.turn("RightArm", "z", -34 + 30 * sway(.7))
        frame.x = .16 * tall * sway(0)
        frame.lift = 1.5 * frame.sole
    return skinned, {"Stretch": bake(skinned, clips["Idle"], 2.5, rise, 0), "StretchRun": bake(skinned, run, seconds, stride, 1)}


def reach(skinned, side, target, pole, fingers):
    """Local rotations of an arm that bring the wrist to a point, all in the rest space of the chest.

    pole is where the elbow points, fingers where the hand points."""
    spot = skinned.world()[:, :3, 3]
    shoulder, elbow, wrist = (spot[skinned.at[side + n]] for n in ("Arm", "ForeArm", "Hand"))
    upper, lower = np.linalg.norm(elbow - shoulder), np.linalg.norm(wrist - elbow)
    line = target - shoulder
    far = np.clip(np.linalg.norm(line), abs(upper - lower) * 1.05, (upper + lower) * .98)
    line /= np.linalg.norm(line)
    out = pole - line * (pole @ line)
    out /= np.linalg.norm(out)
    along = (upper ** 2 - lower ** 2 + far ** 2) / (2 * far)
    bent = shoulder + line * along + out * np.sqrt(max(upper ** 2 - along ** 2, 0))
    first = motion.arc(elbow - shoulder, bent - shoulder)
    second = motion.arc(wrist - elbow, shoulder + line * far - bent)
    hand = motion.arc(second @ (wrist - elbow), np.array(fingers, float)) @ second
    return {side + "Arm": first, side + "ForeArm": first.T @ second, side + "Hand": second.T @ hand}


def shiver(skinned, clips, amount, **_):
    spot, tall = skinned.world()[:, :3, 3], np.ptp(skinned.positions[:, 1])
    front = skinned.positions[(np.abs(skinned.positions[:, 0]) < .05 * tall) &
                              (np.abs(skinned.positions[:, 1] - spot[skinned.at["Spine2"], 1]) < .04 * tall), 2].max()
    hug = {}
    for side, other, sign, lower in (("Left", "Right", 1, 0.), ("Right", "Left", -1, .05)):
        target = spot[skinned.at[other + "Arm"]] + [sign * .035 * tall, -(.03 + lower) * tall, 0]
        target[2] = front + (.03 + lower * .6) * tall
        hug.update(reach(skinned, side, target, np.array([sign * .7, -1, .55]), [-sign * .35, .45, -.8]))

    still = motion.pose_at(skinned, clips["Idle"], 0)[0]

    def cold(base, seconds, speed, knees, small=0):
        beats = round(9 * seconds)     # whole shakes per loop

        def frame_of(frame, time):
            shake = lambda step, many=1: np.sin(2 * np.pi * (many * beats * time / seconds) + step)
            # Bursts: teeth-chattering fits with short pauses are read as cold, an even buzz as an engine.
            fit = amount * (.65 + .35 * np.sin(2 * np.pi * round(seconds / .8) * time / seconds))
            frame.calm(still, LEGS, small)
            for bone, turn in hug.items():
                frame.pose[bone] = turn
            for side, sign in (("Left", 1), ("Right", -1)):
                shrug = rig.rotation("z", sign * (16 + 7 * fit * shake(sign)))
                frame.pose[side + "Shoulder"] = shrug
                # The hug is meant for the chest, so take the shrug back out of the arm.
                frame.pose[side + "Arm"] = shrug.T @ frame.pose[side + "Arm"]
                frame.turn(side + "Arm", "x", 8 * fit * shake(1 + sign))
                # Thigh and foot give back what the knee takes, so the soles stay where they are.
                knee = 22 + knees * fit * shake(2 * sign)
                frame.turn(side + "UpLeg", "x", -knee / 2)
                frame.turn(side + "Leg", "x", knee)
                frame.turn(side + "Foot", "x", -knee / 2)
            frame.bend(CHEST, "x", 30)
            frame.bend(CHEST, "z", 13 * fit * shake(0))
            frame.bend(CHEST, "y", 15 * fit * shake(1.3))
            frame.turn("Neck", "x", 6)
            frame.turn("Head", "x", -16 + 5 * fit * shake(.4, 2))
            frame.turn("Head", "y", 20 * fit * shake(2.2))
            frame.turn("Head", "z", 10 * fit * shake(.7))
        return bake(skinned, base, seconds, frame_of, speed)
    walk, run = clips["Walk"]["times"][-1], clips["Run"]["times"][-1]
    quick = run / 1.25

    def warm(frame, time):
        """In winter the cold does nothing: upright, chest out, big arm swings and springy steps."""
        step = 2 * np.pi * time / quick
        frame.bend(CHEST, "x", -14)
        frame.turn("Head", "x", -8)
        frame.bend(CHEST, "y", 16 * np.sin(step) * amount)
        for side, sign in (("Left", 1), ("Right", -1)):
            frame.turn(side + "Arm", "x", sign * 28 * np.sin(step) * amount)
            frame.turn(side + "Arm", "z", sign * 16)
        frame.lift = 1.2 * frame.sole * amount
    # Pattering: half the stride at one and a half times the pace.
    return skinned, {"Shiver": cold(clips["Idle"], 1.6, 0, 16), "ShiverWalk": cold(clips["Walk"], walk / 1.6, 1.6, 4, .45),
                     "WinterRun": bake(skinned, clips["Run"], quick, warm, 1.25)}


def dodge(skinned, clips, amount, parts, face, **_):
    tall = np.ptp(skinned.positions[:, 1])
    share, roots = exaggerate.ears(skinned.model, parts, face)
    bones, columns = {}, [skinned.at["Head"]]
    for side, name in ((1, "LeftEar"), (-1, "RightEar")):
        bones[name] = ("Head", roots[side], np.eye(3), (columns, share * (skinned.positions[:, 0] * side > 0)))
    skinned = rig.add_bones(skinned, bones)
    run = clips["Run"]
    seconds = loop(run, 2.)
    half = seconds / 2

    def weave(frame, time):
        side = 1 if time % seconds < half else -1
        t = time % half
        # Ears prick up first, the body dips away, then leaps across and lands low.
        go = curve(t, [(0, 0), (half * .3, 0), (half * .62, 1), (half, 1)])
        lean = curve(t, [(0, 0), (half * .18, -.35), (half * .42, 1), (half * .68, .75), (half * .85, -.2), (half, 0)])
        frame.x = side * tall * .5 * amount * (1 - 2 * go)
        frame.lift = tall * .24 * amount * curve(t, [(0, 0), (half * .3, 0), (half * .46, 1), (half * .62, 0), (half, 0)])
        frame.turn("Hips", "z", side * 24 * lean * amount)
        frame.bend(CHEST, "z", side * 26 * lean * amount)
        frame.bend(CHEST, "x", 14)
        frame.turn("Head", "z", -side * 26 * lean)
        frame.turn("Head", "y", -side * 30 * curve(t, [(0, 0), (half * .15, 1), (half * .6, 1), (half * .9, 0), (half, 0)]))
        fling = max(lean, 0) * amount
        frame.turn("LeftArm", "z", 62 * fling)
        frame.turn("RightArm", "z", -62 * fling)
        prick = curve(t, [(0, 1), (half * .12, 1.75), (half * .24, 1.4), (half * .34, 1.6), (half * .7, 1), (half, 1)])
        frame.scales["LeftEar"] = frame.scales["RightEar"] = 1 + (np.array([prick] * 3) - 1) * amount

    def listen(frame, time):
        prick = curve(time, [(0, 1), (.2, .8), (.4, 2.1), (.52, 1.7), (.64, 1.95), (.8, 1.85), (1.7, 1.85), (1.9, .9), (2.05, 1)])
        turn = curve(time, [(0, 0), (.4, 1), (.95, 1), (1.2, -1), (1.7, -1), (2.05, 0)])
        frame.scales["LeftEar"] = frame.scales["RightEar"] = np.array([prick] * 3)
        frame.turn("Head", "y", 38 * turn)
        frame.turn("Head", "z", -14 * turn)
        frame.bend(CHEST, "y", 22 * turn)
        frame.bend(CHEST, "x", 10 * abs(turn))
    return skinned, {"Listen": bake(skinned, clips["Idle"], 2.05, listen, 0), "DodgeRun": bake(skinned, run, seconds, weave, 1)}


def inflate(skinned, clips, amount, **_):
    tall = np.ptp(skinned.positions[:, 1])
    share, _, pivot, columns = exaggerate.belly(skinned)
    skinned = rig.add_bones(skinned, {"Belly": ("Spine", pivot, np.eye(3), (columns, share))})

    def swell(frame, belly):
        """Bigger belly: the body leans back against the weight and the arms make room."""
        extra = (belly - 1) * amount
        frame.scales["Belly"] = 1 + extra * np.array([.55, .45, 1.])
        big = max(extra, 0)
        frame.bend(CHEST, "x", -12 * big)
        frame.turn("Head", "x", 8 * big)
        for side, sign in (("Left", 1), ("Right", -1)):
            frame.turn(side + "Arm", "z", sign * 52 * big)
            frame.turn(side + "UpLeg", "z", sign * 9 * big)

    def breathe(frame, time):
        belly = curve(time, [(0, 1), (.3, .82), (.75, 1.95), (.9, 1.68), (1.05, 1.86), (1.2, 1.75), (1.9, 1.8), (2.05, 1.92), (2.2, .78), (2.4, 1.08), (2.6, 1)])
        swell(frame, belly)
        blow = curve(time, [(0, 0), (1.95, 0), (2.2, 1), (2.6, 0)])
        frame.bend(CHEST, "x", 34 * blow)
        frame.lift = tall * .03 * curve(time, [(0, 0), (.55, 0), (.72, 1), (.88, 0), (2.6, 0)])
    walk = clips["Walk"]
    length = walk["times"][-1]

    def waddle(frame, time):
        step = 2 * np.pi * time / length
        swell(frame, 1.75)
        # Two landings per cycle: the belly drops and spreads just after each.
        bounce = np.sin(2 * step - .9)
        frame.scales["Belly"] = frame.scales["Belly"] * [1 + .07 * bounce, 1 - .1 * bounce, 1 + .07 * bounce]
        frame.turn("Hips", "z", 9 * np.sin(step))
        frame.bend(CHEST, "z", -14 * np.sin(step))
    run = clips["Run"]
    dash = run["times"][-1] / 1.35

    def jet(frame, time):
        """Blowing the water out behind: leaning into it, the belly shrinking in pulses, legs hardly keeping up."""
        pulse = .5 + .5 * np.sin(4 * np.pi * time / dash)
        swell(frame, 1.12 + .22 * pulse)
        frame.bend(CHEST, "x", 26)
        frame.turn("Head", "x", -22)
        for side, sign in (("Left", 1), ("Right", -1)):
            frame.turn(side + "Arm", "z", sign * 24)
        frame.lift = .8 * frame.sole
    return skinned, {"Inflate": bake(skinned, clips["Idle"], 2.6, breathe, 0), "FullWalk": bake(skinned, walk, length, waddle, 1),
                     "JetRun": bake(skinned, run, dash, jet, 1.35)}


MOVES = {"stretch": stretch, "shiver": shiver, "dodge": dodge, "inflate": inflate}


def add(model, definition, files, facts):
    """Returns the model with ordinary and signature clips; facts["clips"] gets the measurements."""
    skinned = rig.Skinned(model)
    clips = {name: motion.steady(skinned, motion.retarget(skinned, path, definition.get("arms_out", 0)))
             for name, path in files.items()}
    wanted = definition["signature"]
    skinned, made = MOVES[wanted["move"]](skinned, clips, float(wanted.get("amount", 1)), parts=definition["parts"],
                                          face=facts["paint"]["face"])
    clips.update({name: motion.steady(skinned, clip) for name, clip in made.items()})
    # Every clip states every changed size, or the last ability would linger in the next clip.
    rest = {"moves": lambda n: skinned.local[skinned.at[n]][:3, 3], "scales": lambda n: np.ones(3)}
    for kind, still in rest.items():
        for name in sorted({n for clip in made.values() for n in clip[kind]}):
            for clip in clips.values():
                clip.setdefault(kind, {}).setdefault(name, np.repeat(still(name)[None], len(clip["times"]), 0))
    facts["clips"] = {name: motion.measure(skinned, clip) for name, clip in clips.items()}
    motion.attach(skinned, clips)
    return skinned.model


def main(argv=None):
    parser = argparse.ArgumentParser(description="캐릭터의 특징 동작 넣기")
    parser.add_argument("definition")
    parser.add_argument("--run", required=True, help="04-toon.glb와 facts.json이 있는 폴더. 결과도 여기에 만듦")
    parser.add_argument("--profile", required=True)
    parser.add_argument("--clip", action="append", default=[], required=True)
    args = parser.parse_args(argv)
    try:
        definition = character.load(args.definition)
        errors = character.check(definition)
        if errors or "signature" not in definition:
            raise ValueError("\n".join(errors) or "정의에 signature(특징 동작)가 없습니다.")
        facts = character.load(os.path.join(args.run, "facts.json"))
        made = add(glb.Glb(os.path.join(args.run, "04-toon.glb")), definition, dict(c.split("=", 1) for c in args.clip), facts)
        out = os.path.join(args.run, "signature")
        os.makedirs(out, exist_ok=True)
        made.save(os.path.join(out, "04-toon.glb"))
        with open(os.path.join(out, "facts.json"), "w", encoding="utf-8") as handle:
            json.dump(facts, handle, ensure_ascii=False, indent=1)
        final, metres, problems = steps.build(definition, game_profile.load(args.profile), None, None, {}, out, "finish")
    except (OSError, ValueError, RuntimeError) as error:
        print("오류: %s" % error, file=sys.stderr)
        return 1
    print("완성: %s (%.2fMB)" % (final, os.path.getsize(final) / 1e6))
    for name, m in metres.items():
        print("  %s: 이동 속도 %.2fm/s, 미끄러짐 %.2fm/s" % (name, m["speed"], m["slide"]))
    for problem in problems:
        print("점검: " + problem)
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())
