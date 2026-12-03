"""Build the cumulative animation overlay from the producer's FA staging tree."""

import argparse
import json
import shutil
import tempfile
import zipfile
from pathlib import Path

from build_publisher import FA, KIT, MODELS, digest, export, read, write
from fam import split_fam

EXTRA_DRIVER = Path("Mods/FA099bAnimationFix.dll")


def wheel_overlay(game, stage):
    model_dir = stage / MODELS
    source_dir = game / MODELS
    catalogue = read(model_dir / "models.json")
    selected = set()
    for entry in catalogue.values():
        for variant in [entry, *entry.get("variants", [])]:
            model = entry | variant
            selected.update([model["file"], model["battle"], *model.get("lods", [])])

    with zipfile.ZipFile(KIT / "wheel-and-barrel-bindings.zip") as rules:
        records = json.loads(rules.read("index.json"))
        for name, record in records.items():
            if name not in selected or Path(name).name != name:
                raise ValueError(f"Wheel mesh is no longer selected: {name}")
            target = model_dir / name
            source = target if target.is_file() else source_dir / name
            data = source.read_bytes()
            recipe = json.loads(rules.read(record["recipe"]))
            if digest(data) != recipe["sha256"]:
                raise ValueError(f"Wheel input differs from the producer mesh: {name}")
            result = split_fam(data, recipe)
            if "barrel" in record:
                positions = json.loads(rules.read(record["barrel"] + ".json"))
                inserts = rules.read(record["barrel"] + ".bin")
                if digest(result) != positions["input"]:
                    raise ValueError(f"Barrel input differs from the producer mesh: {name}")
                sources = (result, inserts)
                result = b"".join(
                    sources[origin][start:end] for origin, start, end in positions["parts"]
                )
            if digest(result) != record["output"]:
                raise ValueError(f"Unexpected combined geometry: {name}")
            target.write_bytes(result)
    return len(records)


def refresh_manifests(stage, game):
    relative_files = sorted(path.relative_to(stage) for path in stage.rglob("*") if path.is_file())
    hashes = {path.as_posix(): digest((stage / path).read_bytes()) for path in relative_files}
    for name in ("payload-manifest.json", "pla-package-manifest.json"):
        path = FA / name
        manifest = stage / path if (stage / path).is_file() else game / path
        if not manifest.is_file():
            continue
        value = read(manifest)
        for key, checksum in hashes.items():
            if key in value["sha256"] or (
                name == "pla-package-manifest.json"
                and (key == EXTRA_DRIVER.as_posix() or key.startswith(MODELS.as_posix() + "/"))
            ):
                value["sha256"][key] = checksum
        write(stage / path, value)


def build(game, output):
    game, output = game.resolve(), output.resolve()
    if output.exists() or game in output.parents or output in game.parents:
        raise ValueError("Choose a new output directory separate from the FA source")
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output.parent, prefix="fa-combined-") as temp:
        stage = Path(temp) / "overlay"
        export(game, stage)
        count = wheel_overlay(game, stage)
        shutil.copyfile(KIT / EXTRA_DRIVER.name, stage / EXTRA_DRIVER)
        refresh_manifests(stage, game)
        stage.rename(output)
    print(f"Exported {count} combined wheel meshes, barrel repairs and both drivers to {output}")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--game", required=True, type=Path)
    cli.add_argument("--out", required=True, type=Path)
    args = cli.parse_args()
    build(args.game, args.out)
