"""Roguelancer ASSET2 - structural validator for MonoGame Model XNB files (uncompressed).

Parses the header, the Model object and every shared resource (VertexBuffer,
IndexBuffer, BasicEffect) the way MonoGame's readers do, and reports the first
inconsistency. Used to qualify locally built content before the game loads it.

Usage: python -I xnb_model_probe.py [-v] FILE.xnb|DIR [...]   (exit 1 if any model is invalid)
"""
import os
import struct
import sys

FORMAT_SIZE = {0: 4, 1: 8, 2: 12, 3: 16, 4: 4, 5: 4, 6: 4, 7: 8, 8: 4, 9: 8, 10: 4, 11: 8}


class R:
    def __init__(self, b, i=0):
        self.b, self.i = b, i

    def u8(self):
        v = self.b[self.i]; self.i += 1; return v

    def i32(self):
        v = struct.unpack_from("<i", self.b, self.i)[0]; self.i += 4; return v

    def u32(self):
        v = struct.unpack_from("<I", self.b, self.i)[0]; self.i += 4; return v

    def f32(self, n=1):
        v = struct.unpack_from("<%df" % n, self.b, self.i); self.i += 4 * n; return v

    def r7(self):
        v = s = 0
        while True:
            c = self.u8(); v |= (c & 0x7F) << s; s += 7
            if c < 0x80:
                return v

    def string(self):
        n = self.r7(); v = self.b[self.i:self.i + n].decode("utf-8", "replace"); self.i += n; return v


def probe(path, verbose=False):
    log = print if verbose else (lambda *a: None)
    b = open(path, "rb").read()
    assert b[:3] == b"XNB", "not an XNB"
    r = R(b, 10)
    readers = []
    for _ in range(r.r7()):
        readers.append(r.string().split(",")[0].split(".")[-1]); r.i32()
    shared = r.r7()
    ti = r.r7()
    assert readers[ti - 1] == "ModelReader", f"root reader {readers[ti - 1]}"
    bones = r.u32()
    for _ in range(bones):
        t = r.r7()
        if t:
            assert readers[t - 1] == "StringReader"; r.string()
        r.f32(16)
    idx = (lambda: r.u8()) if bones < 255 else (lambda: r.u32())
    for _ in range(bones):
        idx()
        for _ in range(r.u32()):
            idx()
    meshes = r.u32()
    parts_total = 0
    for _ in range(meshes):
        t = r.r7()
        if t:
            r.string()
        idx(); r.f32(4)
        t = r.r7()
        assert t == 0, f"mesh tag reader {t}"
        for _ in range(r.u32()):
            parts_total += 1
            r.u32(); nv = r.u32(); r.u32(); pc = r.u32()
            t = r.r7()
            assert t == 0, f"part tag reader {t}"
            vb, ib, fx = r.r7(), r.r7(), r.r7()
            if nv == 0 or pc == 0:
                log(f"  WARN empty mesh part nv={nv} prims={pc}")
    idx()  # root bone
    t = r.r7()
    assert t == 0, f"model tag reader {t} at {r.i}"
    out = {"readers": readers, "shared": shared, "meshes": meshes, "parts": parts_total}
    for k in range(shared):
        start = r.i
        t = r.r7()
        name = readers[t - 1] if 0 < t <= len(readers) else f"BAD({t})"
        if name == "VertexBufferReader":
            stride = r.u32(); n = r.u32()
            els = [(r.u32(), r.u32(), r.u32(), r.u32()) for _ in range(n)]
            vc = r.u32()
            r.i += vc * stride
            need = max((o + FORMAT_SIZE.get(f, 999) for o, f, _, _ in els), default=0)
            if need > stride:
                out["error"] = f"shared[{k}] VB elements need {need} bytes > stride {stride}"
            if not any(u == 0 for _, _, u, _ in els):
                out["error"] = f"shared[{k}] VB has no Position element"
            elif not any(u == 3 for _, _, u, _ in els):
                # BasicEffect lighting needs NORMAL; the draw call fails without it
                out["error"] = f"shared[{k}] VB has no Normal element ({vc} vertices)"
            log(f"  shared[{k}] VB stride={stride} elements={els} vertices={vc}")
        elif name == "IndexBufferReader":
            sixteen = r.u8(); size = r.u32(); r.i += size
            log(f"  shared[{k}] IB 16bit={bool(sixteen)} bytes={size} indices={size // (2 if sixteen else 4)}")
        elif name == "BasicEffectReader":
            tex = r.string()
            r.f32(3); r.f32(3); r.f32(3); r.f32(1); r.f32(1); vcol = r.u8()
            log(f"  shared[{k}] BasicEffect texture='{tex}' vertexColor={vcol}")
        else:
            log(f"  shared[{k}] UNEXPECTED reader index {t} ({name}) at byte {start}")
            out["error"] = f"shared[{k}] reader {name}"
            return out
    out["trailing_bytes"] = len(b) - r.i
    if out["trailing_bytes"] != 0 and "error" not in out:
        out["error"] = f"{out['trailing_bytes']} trailing bytes (vertex/index data does not match declaration)"
    return out


def is_model_xnb(path):
    with open(path, "rb") as f:
        head = f.read(512)
    return head[:3] == b"XNB" and b"ModelReader" in head


def validate_tree(root, verbose=False):
    """Probe every Model XNB under root. Returns (checked, [(path, problem)])."""
    bad, n = [], 0
    for d, _, files in os.walk(root):
        for fn in files:
            p = os.path.join(d, fn)
            if not fn.lower().endswith(".xnb") or not is_model_xnb(p):
                continue
            n += 1
            try:
                res = probe(p, verbose)
                if "error" in res:
                    bad.append((p, res["error"]))
            except Exception as e:  # noqa: BLE001 - report every malformed file
                bad.append((p, f"{type(e).__name__}: {e}"))
    return n, bad


if __name__ == "__main__":
    args = [x for x in sys.argv[1:] if x != "-v"]
    verbose = "-v" in sys.argv
    failed = 0
    for p in args:
        if os.path.isdir(p):
            n, bad = validate_tree(p, verbose)
            print(f"{p}: {n} model XNBs, {len(bad)} invalid")
            for q, why in bad:
                print("  INVALID", q, "-", why)
            failed += len(bad)
            continue
        print(p)
        try:
            res = probe(p, True)
            print(" ", res)
            failed += "error" in res
        except Exception as e:  # noqa: BLE001
            print("  ERROR", type(e).__name__, e)
            failed += 1
    sys.exit(1 if failed else 0)
