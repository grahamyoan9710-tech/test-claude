#!/bin/sh
# Skeletons of Shiden's bases (free or nearly), then his idles: 3 seeds for each of his 3 guards. Never submits twice.
cd "$(dirname "$0")/.." || exit 1
python3 - <<'P'
import json, os, sys, time
sys.path.insert(0, "../tools")
import pxcli
for b in ("guard", "w0two", "w1"):
    out = f"h03/skel/h03_{b}256.json"
    if os.path.exists(out):
        continue
    text, sc, raw = pxcli.call("estimate_skeleton", {"image": pxcli.upload(f"base/h03_{b}256.png")})
    job = pxcli.job_id_of(text, sc)
    for _ in range(40):
        if sc.get("keypoints") or not job:
            break
        time.sleep(8)
        text, sc, raw = pxcli.call("estimate_skeleton", {"job_id": job})
    if sc.get("keypoints"):
        json.dump(sc["keypoints"], open(out, "w"), indent=1)
    print(b, "skeleton", "ok" if sc.get("keypoints") else text[:300])
P
POSE="boxing stance turned three-quarter to the right, knees bent,"
idle() {  # clip, base, arms (pose), arms (motion)
    for s in 1 2 3; do
        python3 ../tools/pxcli.py anim "h03/$1_a$s" --src "base/h03_${2}256.png" --last "base/h03_${2}256.png" --frames 12 --seed $s \
            --pose "$POSE $3" --desc "a cocky boxer waiting for his foe: he bounces softly on his bent knees, his hips and shoulders go down and up twice, his shoulders roll a little, $4, he keeps his grin and his eyes on the foe, his hair and the cloth tail of his jacket sway a little after his body, his boots stay in place" --no-wait
    done
}
idle idle guard "the front fist raised ahead, the back fist beside his chest" "both fists stay up in his boxing guard"
idle w0_idle w0two "a big armoured fist raised ahead, the other armoured fist held against his chest" "both heavy armoured fists stay up in his boxing guard and dip a little with their weight"
idle w1_idle w1 "a big cannon on his arm aimed to the right, held from below by his other hand" "the heavy cannon stays aimed to the right and dips a little with its weight, his other hand holds it from below"
for j in idle w0_idle w1_idle; do for s in 1 2 3; do python3 ../tools/pxcli.py wait "h03/${j}_a$s"; done; done
