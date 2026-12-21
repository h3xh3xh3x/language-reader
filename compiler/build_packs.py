"""Compile reviewed local story JSON to a version 1.0 readpack."""

import argparse
import hashlib
import json
import pathlib
import unicodedata
import zipfile


def encode(value):
    return (json.dumps(value, ensure_ascii=False, sort_keys=True, indent=2) + "\n").encode("utf-8")


def validate(story):
    base, past = story["base"], story["past"]
    if not 3 <= len(base) <= 5 or not past:
        raise ValueError("expected three to five base sentences and a contrast")
    sentences = base + past
    if len({sentence["id"] for sentence in sentences}) != len(sentences):
        raise ValueError("duplicate sentence ID")
    for sentence in sentences:
        text = sentence["text"]
        if text != unicodedata.normalize("NFC", text):
            raise ValueError("sentence text must be NFC")
        identifiers = {token["id"] for token in sentence["tokens"]}
        if len(identifiers) != len(sentence["tokens"]):
            raise ValueError("duplicate token ID")
        previous_end = 0
        for token in sentence["tokens"]:
            start, end = token["range"]
            if not previous_end <= start < end <= len(text):
                raise ValueError("invalid token range")
            previous_end = end
            if token["head"] is not None and token["head"] not in identifiers:
                raise ValueError(f"dangling head in {sentence['id']}")
            if token["sense"] not in story["lexicon"]:
                raise ValueError(f"unknown sense in {sentence['id']}")
    base_scenes = {sentence["id"]: sentence["scene"] for sentence in base}
    past_scenes = {sentence["id"]: sentence["scene"] for sentence in past}
    if not story["alignments"]:
        raise ValueError("missing contrast alignment")
    for link in story["alignments"]:
        if base_scenes.get(link["base"]) != link["scene"] or past_scenes.get(link["past"]) != link["scene"]:
            raise ValueError("invalid contrast alignment")
    if not story["practice"] or any(item["scene"] in base_scenes.values() for item in story["practice"]):
        raise ValueError("transfer item must use an unseen scene")


def build_pack(source, destination):
    story = json.loads(source.read_text(encoding="utf-8-sig"))
    validate(story)
    files = {
        "rights.json": encode(story["rights"]),
        "variants/base/01.json": encode(story["base"]),
        "variants/past/01.json": encode(story["past"]),
        "alignments.json": encode(story["alignments"]),
        "lexicon.json": encode(story["lexicon"]),
        "practice/01.json": encode(story["practice"]),
    }
    files["manifest.json"] = encode({
        "schemaVersion": "1.0",
        "minimumReader": "1.0",
        "workId": story["workId"],
        "editionId": story["editionId"],
        "revision": story["revision"],
        "language": story["language"],
        "title": story["title"],
        "files": {name: hashlib.sha256(content).hexdigest() for name, content in files.items()},
    })
    destination.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(destination, "w") as pack:
        for name, content in sorted(files.items()):
            entry = zipfile.ZipInfo(name)
            entry.create_system = 3
            entry.external_attr = 0o100644 << 16
            pack.writestr(entry, content)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=pathlib.Path)
    parser.add_argument("destination", type=pathlib.Path)
    args = parser.parse_args()
    try:
        build_pack(args.source, args.destination)
    except (OSError, ValueError, KeyError, TypeError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
