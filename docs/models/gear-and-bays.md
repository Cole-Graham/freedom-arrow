# Aircraft battle models: gear up, bays shut

Osama, 31 December 2026: "this is a standing rule that all battle models have their gears and bays up". No wheel, leg, hanging door, open well or open weapon bay on the battle model of a plane or drone, at any level. Arsenal models may stand on their wheels. Helicopters are not in the check.

The build stops on it: `tools/native-models/gear_gate.py`, run by `tools/pla-specs/package.py` in every build with models.

- `tools/native-models/gear-clean.json`, "clean": the files (sha256) that were measured closed and looked at from below. A new or changed plane model stops the build until its file is entered.
- "open": models that are not done or not looked at, with the reason. A dev build takes them. A release or an RC takes one only when no card that can be picked uses it.

## A new or changed plane

1. Look at the near level straight from below, and measure it: `work/gear-1231/pits.py` on the deck finds hollows that are closed all round and deeper than 8 cm. An air intake is not a well.
2. Close it: `work/gear-1231/cure.py`. It takes off what hangs and lays a cover over the hole with the paint of the skin beside it. Look at every paint scheme of the model.
3. Enter the sha256 of the final packed file, the one that goes into the package, in "clean". Check by hand with `python3 tools/native-models/gear_gate.py MODELS.bamod GAMEPLAY.bamod [--release]`.

`gear-lists/dev.json` and `gear-lists/public.json`: what was exchanged on 31 December against Models & music 0.2.207 and 0.2.199 (old file, new file, cards).
