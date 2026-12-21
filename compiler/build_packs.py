"""Compile reviewed local story JSON to a version 1.0 readpack."""

import argparse
import hashlib
import json
import pathlib
import unicodedata
import zipfile


def encode(value):
    return (json.dumps(value, ensure_ascii=False, sort_keys=True, indent=2) + "\n").encode("utf-8")


def nonempty_text(value):
    return isinstance(value, str) and bool(value.strip())


def validate_token(token, previous_end, text):
    for field in ("id", "sense", "rel", "why"):
        if not nonempty_text(token.get(field)):
            raise ValueError(f"missing or invalid token {field}")
    features = token.get("features")
    if not isinstance(features, dict) or not all(isinstance(value, str) for value in features.values()):
        raise ValueError("invalid token features")
    if "head" not in token or (token["head"] is not None and not nonempty_text(token["head"])):
        raise ValueError("missing or invalid token head")
    offsets = token.get("range")
    if not isinstance(offsets, list) or len(offsets) != 2 or any(type(offset) is not int for offset in offsets):
        raise ValueError("token range must contain two integer offsets")
    start, end = offsets
    if not previous_end <= start < end <= len(text):
        raise ValueError("invalid token range")
    return end


def validate(story):
    base, past = story["base"], story["past"]
    if not 3 <= len(base) <= 5 or not past:
        raise ValueError("expected three to five base sentences and a contrast")
    sentences = base + past
    for sentence in sentences:
        if not all(nonempty_text(sentence.get(field)) for field in ("id", "scene", "text")):
            raise ValueError("missing or invalid sentence ID, scene or text")
        if not isinstance(sentence.get("tokens"), list):
            raise ValueError("sentence tokens must be an array")
    if len({sentence["id"] for sentence in sentences}) != len(sentences):
        raise ValueError("duplicate sentence ID")
    for sentence in sentences:
        text = sentence["text"]
        if text != unicodedata.normalize("NFC", text):
            raise ValueError("sentence text must be NFC")
        previous_end = 0
        for token in sentence["tokens"]:
            previous_end = validate_token(token, previous_end, text)
        identifiers = {token["id"] for token in sentence["tokens"]}
        if len(identifiers) != len(sentence["tokens"]):
            raise ValueError("duplicate token ID")
        for token in sentence["tokens"]:
            if token["head"] is not None and token["head"] not in identifiers:
                raise ValueError(f"dangling head in {sentence['id']}")
            if token["sense"] not in story["lexicon"]:
                raise ValueError(f"unknown sense in {sentence['id']}")
    base_scenes = {sentence["id"]: sentence["scene"] for sentence in base}
    past_scenes = {sentence["id"]: sentence["scene"] for sentence in past}
    if not story["alignments"]:
        raise ValueError("missing contrast alignment")
    for link in story["alignments"]:
        scene = link.get("scene")
        if not nonempty_text(scene) or base_scenes.get(link.get("base")) != scene or past_scenes.get(link.get("past")) != scene:
            raise ValueError("invalid contrast alignment")
    if not story["practice"]:
        raise ValueError("missing transfer item")
    seen_scenes = set(base_scenes.values()) | set(past_scenes.values())
    for item in story["practice"]:
        if not all(nonempty_text(item.get(field)) for field in ("id", "scene", "prompt", "explanation")):
            raise ValueError("missing or invalid transfer item text")
        if item["scene"] in seen_scenes:
            raise ValueError("transfer item must use an unseen scene")
        answers = item.get("accepted")
        if not isinstance(answers, list) or not answers or not all(map(nonempty_text, answers)):
            raise ValueError("transfer item must contain accepted answers")
    for sense in story["lexicon"].values():
        if not all(nonempty_text(sense.get(field)) for field in ("lemma", "gloss")):
            raise ValueError("missing or invalid lexicon lemma or gloss")
    for field in ("workId", "editionId", "language", "title"):
        if not nonempty_text(story.get(field)):
            raise ValueError(f"missing or invalid manifest {field}")
    if len(story["language"]) < 2:
        raise ValueError("manifest language must contain at least two characters")
    if type(story.get("revision")) is not int or story["revision"] < 1:
        raise ValueError("manifest revision must be a positive integer")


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
    rights = story.get("rights")
    if not isinstance(rights, dict):
        raise ValueError("rights must be an object")
    for field in ("provenance", "terms", "attribution", "approval"):
        if not nonempty_text(rights.get(field)):
            raise ValueError(f"missing or invalid rights {field}")
    resources = rights.get("resources")
    if (not isinstance(resources, list) or not all(map(nonempty_text, resources))
            or sorted(resources) != sorted(set(files) - {"rights.json"})):
        raise ValueError("rights must list each content resource exactly once")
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
