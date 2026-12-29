"""Names of the units that show a model of ours: the native sets' map and the units that borrow another unit's model (tools/native-models/native_hook.py)."""
import json, sys
from pathlib import Path


def names():
    sys.path.append(str(Path(__file__).resolve().parents[1] / 'native-models')); import native_hook
    return set(json.loads((native_hook.newest_set() / 'native-map.json').read_text())['units']) | set(native_hook.MODEL_OF)
