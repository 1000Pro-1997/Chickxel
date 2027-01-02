"""기본 동작 라이브러리(src/Chickxel.Core/Scene3D/Motions/motions.glb.gz)를 다시 만든다.

Quaternius의 Universal Animation Library 1·2 무료판(CC0) GLB에서 고른 동작과 마네킹만 남긴다: 동작은 초당 24장으로 고르게 다시 뽑아
16비트로 줄이고, 움직이지 않는 뼈는 키 하나만 둔다. 결과는 보통 glTF라 앱의 읽기 코드(GltfReader)를 그대로 쓴다.

numpy가 필요하다.

    python tools/build-motion-library.py <UAL1_Standard.glb> <UAL2_Standard.glb>
"""
import gzip
import json
import pathlib
import struct
import sys

import numpy as np

OUT = pathlib.Path(__file__).resolve().parent.parent / "src/Chickxel.Core/Scene3D/Motions/motions.glb.gz"
FPS = 24

# (원본 동작 이름, 앱에서 쓰는 이름 — MotionLibrary.Ids와 같아야 함)
CLIPS = [
    ("Idle_Loop", "Idle"), ("Walk_Loop", "Walk"), ("Walk_Formal_Loop", "WalkProud"), ("Jog_Fwd_Loop", "Run"), ("Sprint_Loop", "Sprint"),
    ("Crouch_Fwd_Loop", "Sneak"), ("Walk_Carry_Loop", "Carry"), ("Zombie_Walk_Fwd_Loop", "ZombieWalk"),
    ("Jump_Start", "JumpStart"), ("Jump_Loop", "JumpAir"), ("Jump_Land", "JumpLand"), ("Roll", "Roll"),
    ("Sword_Attack", "Slash"), ("Sword_Regular_Combo", "SlashCombo"), ("Sword_Block", "Block"), ("Punch_Jab", "Punch"),
    ("Spell_Simple_Shoot", "Cast"), ("OverhandThrow", "Throw"), ("Hit_Chest", "Hit"), ("Death01", "Death"),
    ("PickUp_Table", "PickUp"), ("TreeChopping_Loop", "Chop"), ("Push_Loop", "Push"), ("Swim_Fwd_Loop", "Swim"),
    ("Sitting_Idle_Loop", "Sit"), ("Dance_Loop", "Dance"),
]

TYPES = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
COMPS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Glb:
    def __init__(self, path):
        data = pathlib.Path(path).read_bytes()
        size = struct.unpack("<I", data[12:16])[0]
        self.json = json.loads(data[20:20 + size])
        self.bin = data[28 + size:]

    def read(self, index):
        a = self.json["accessors"][index]
        view = self.json["bufferViews"][a["bufferView"]]
        kind, comps = np.dtype(TYPES[a["componentType"]]), COMPS[a["type"]]
        start, stride = view.get("byteOffset", 0) + a.get("byteOffset", 0), view.get("byteStride", kind.itemsize * comps)
        raw = np.frombuffer(self.bin, np.uint8, offset=start, count=stride * (a["count"] - 1) + kind.itemsize * comps)
        rows = np.lib.stride_tricks.as_strided(raw, (a["count"], kind.itemsize * comps), (stride, 1))
        return np.ascontiguousarray(rows).view(kind).reshape(a["count"], comps)


class Writer:
    def __init__(self):
        self.bin, self.views, self.accessors = bytearray(), [], []

    def add(self, array, kind, normalized=False, bounds=False):
        array = np.ascontiguousarray(array)
        code, rows, flat = next(c for c, t in TYPES.items() if t == array.dtype.type), len(array), array.reshape(len(array), -1)
        # 정점 속성은 4바이트 경계에 놓여야 한다(3바이트 법선은 한 바이트를 채움)
        stride = -(-flat.shape[1] * array.itemsize // 4) * 4
        padded = kind == "VEC3" and stride != flat.shape[1] * array.itemsize
        if padded:
            array = np.ascontiguousarray(np.pad(flat, ((0, 0), (0, stride // array.itemsize - flat.shape[1]))))
        while len(self.bin) % 4:
            self.bin.append(0)
        self.views.append({"buffer": 0, "byteOffset": len(self.bin), "byteLength": array.nbytes})
        self.bin += array.tobytes()
        if padded:
            self.views[-1]["byteStride"] = stride
        a = {"bufferView": len(self.views) - 1, "componentType": code, "count": rows, "type": kind}
        if normalized:
            a["normalized"] = True
        if bounds:
            a["min"], a["max"] = [float(v) for v in flat.min(0)], [float(v) for v in flat.max(0)]
        self.accessors.append(a)
        return len(self.accessors) - 1


def resample(times, values, at, rotation):
    """선형(회전은 구면) 보간으로 at 시각의 값."""
    times = times.ravel()
    hi = np.clip(np.searchsorted(times, at, side="right"), 1, max(1, len(times) - 1))
    if len(times) == 1:
        return np.repeat(values, len(at), 0)
    lo = hi - 1
    u = np.clip((at - times[lo]) / np.maximum(times[hi] - times[lo], 1e-9), 0, 1)[:, None]
    a, b = values[lo].astype(float), values[hi].astype(float)
    if not rotation:
        return a + (b - a) * u
    dot = (a * b).sum(1, keepdims=True)
    b = np.where(dot < 0, -b, b)
    angle = np.arccos(np.clip(np.abs(dot), 0, 1))
    small = angle < 1e-4
    safe = np.where(small, 1, np.sin(angle))
    q = np.where(small, a + (b - a) * u, (np.sin((1 - u) * angle) * a + np.sin(u * angle) * b) / safe)
    return q / np.linalg.norm(q, axis=1, keepdims=True)


def main():
    first, second = Glb(sys.argv[1]), Glb(sys.argv[2])
    base, out = first.json, Writer()
    names = [n.get("name", "") for n in base["nodes"]]
    skin = base["skins"][0]
    nodes = [{k: v for k, v in n.items() if k in ("name", "children", "translation", "rotation", "scale", "mesh", "skin")} for n in base["nodes"]]

    primitives = []
    for p in base["meshes"][0]["primitives"]:
        at = p["attributes"]
        weights = first.read(at["WEIGHTS_0"]).astype(float)
        weights = np.round(weights / weights.sum(1, keepdims=True) * 255).astype(np.uint8)
        # 반올림으로 어긋난 합은 가장 큰 무게에서 맞춘다(합 = 255)
        rows, top = np.arange(len(weights)), weights.argmax(1)
        weights[rows, top] = (weights[rows, top].astype(int) + 255 - weights.astype(int).sum(1)).astype(np.uint8)
        primitives.append({
            "attributes": {
                "POSITION": out.add((np.round(first.read(at["POSITION"]) * 4096) / 4096).astype(np.float32), "VEC3", bounds=True),
                "NORMAL": out.add(np.round(first.read(at["NORMAL"]) * 127).astype(np.int8), "VEC3", normalized=True),
                "JOINTS_0": out.add(first.read(at["JOINTS_0"]).astype(np.uint8), "VEC4"),
                "WEIGHTS_0": out.add(weights, "VEC4", normalized=True),
            },
            "indices": out.add(first.read(p["indices"]).astype(np.uint16), "SCALAR"),
            "material": p["material"],
        })

    animations = []
    for source_name, name in CLIPS:
        glb = first if any(a["name"] == source_name for a in base["animations"]) else second
        clip = next(a for a in glb.json["animations"] if a["name"] == source_name)
        end = max(float(glb.read(clip["samplers"][c["sampler"]]["input"]).max()) for c in clip["channels"])
        count = max(2, int(np.ceil(end * FPS - 1e-6)) + 1)
        at = np.linspace(0, end, count)
        input_all, input_one = out.add(at.astype(np.float32)[:, None], "SCALAR", bounds=True), out.add(np.zeros((1, 1), np.float32), "SCALAR", bounds=True)
        channels, samplers = [], []
        for c in clip["channels"]:
            path, bone = c["target"]["path"], glb.json["nodes"][c["target"]["node"]]["name"]
            if path == "scale" or bone not in names:
                continue
            node = names.index(bone)
            s = clip["samplers"][c["sampler"]]
            if s.get("interpolation", "LINEAR") == "CUBICSPLINE":
                raise SystemExit("cubic keys are not supported: " + source_name)
            values = resample(glb.read(s["input"]), glb.read(s["output"]), at, path == "rotation")
            still = np.abs(values - values[:1]).max() < 1e-3
            if path == "translation":
                rest = np.array(nodes[node].get("translation", [0, 0, 0]))
                if np.abs(values - rest).max() < 1e-3:
                    continue
                data, kind, normalized = values.astype(np.float32), "VEC3", False
            else:
                data, kind, normalized = np.round(values * 32767).astype(np.int16), "VEC4", True
            samplers.append({"input": input_one if still else input_all, "output": out.add(data[:1] if still else data, kind, normalized)})
            channels.append({"sampler": len(samplers) - 1, "target": {"node": node, "path": path}})
        if all(s["input"] == input_one for s in samplers):
            raise SystemExit("nothing moves: " + source_name)
        animations.append({"name": name, "channels": channels, "samplers": samplers})

    gltf = {
        "asset": {"version": "2.0", "generator": "Chickxel build-motion-library", "copyright": "Quaternius, CC0 1.0"},
        "extensionsUsed": ["KHR_mesh_quantization"], "extensionsRequired": ["KHR_mesh_quantization"],
        "scene": 0, "scenes": base["scenes"], "nodes": nodes,
        "materials": [{"name": m.get("name", ""), "pbrMetallicRoughness": {"baseColorFactor": m["pbrMetallicRoughness"].get("baseColorFactor", [1, 1, 1, 1])}} for m in base["materials"]],
        "meshes": [{"name": "Mannequin", "primitives": primitives}],
        "skins": [{"joints": skin["joints"], "inverseBindMatrices": out.add(first.read(skin["inverseBindMatrices"]), "MAT4")}],
        "animations": animations, "accessors": out.accessors, "bufferViews": out.views, "buffers": [{"byteLength": len(out.bin)}],
    }
    text = json.dumps(gltf, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    body = bytes(out.bin) + b"\0" * (-len(out.bin) % 4)
    glb = struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(body)) + struct.pack("<I4s", len(text), b"JSON") + text + struct.pack("<I4s", len(body), b"BIN\0") + body
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_bytes(gzip.compress(glb, 9, mtime=0))
    print(f"{OUT.name}: {len(animations)} clips, {len(glb):,} -> {OUT.stat().st_size:,} bytes")


main()
