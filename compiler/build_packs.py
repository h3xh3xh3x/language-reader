"""Compile reviewed local story JSON to a version 1.0 readpack."""

import argparse
import hashlib
import json
import pathlib
import struct
import unicodedata
import zipfile


MAX_MEDIA_BYTES = 48 * 1024 * 1024
MAX_JSON_BYTES = 4 * 1024 * 1024
MAX_CONTENT_BYTES = 64 * 1024 * 1024
PCM_WAVE_HEADER = struct.Struct("<4sI4s4sIHHIIHH4sI")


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
        hints = item.get("hints", [])
        if not isinstance(hints, list) or not all(map(nonempty_text, hints)):
            raise ValueError("transfer item hints must be an array of nonblank strings")
        distractors = item.get("distractors", [])
        if not isinstance(distractors, list) or not all(
            isinstance(choice, dict) and all(nonempty_text(choice.get(field)) for field in ("answer", "explanation"))
            for choice in distractors
        ):
            raise ValueError("transfer item distractors must have an answer and explanation")
    for sense in story["lexicon"].values():
        if not all(nonempty_text(sense.get(field)) for field in ("lemma", "gloss")):
            raise ValueError("missing or invalid lexicon lemma or gloss")
        if "paradigm" in sense and not nonempty_text(sense["paradigm"]):
            raise ValueError("invalid lexicon paradigm")
    for field in ("workId", "editionId", "language", "title"):
        if not nonempty_text(story.get(field)):
            raise ValueError(f"missing or invalid manifest {field}")
    if len(story["language"]) < 2:
        raise ValueError("manifest language must contain at least two characters")
    if type(story.get("revision")) is not int or story["revision"] < 1:
        raise ValueError("manifest revision must be a positive integer")


def narration_duration(audio):
    if not PCM_WAVE_HEADER.size < len(audio) <= MAX_MEDIA_BYTES:
        raise ValueError("narration WAV must contain PCM and fit within 48 MiB")
    (riff, riff_size, wave, fmt, fmt_size, encoding, channels, rate, byte_rate,
     frame_size, bits, data, data_size) = PCM_WAVE_HEADER.unpack_from(audio)
    if ((riff, wave, fmt, data) != (b"RIFF", b"WAVE", b"fmt ", b"data")
            or riff_size != len(audio) - 8 or fmt_size != 16
            or data_size != len(audio) - PCM_WAVE_HEADER.size or data_size % 2
            or (encoding, channels, frame_size, bits) != (1, 1, 2, 16)
            or not 8000 <= rate <= 192000 or byte_rate != 2 * rate):
        raise ValueError("narration WAV must have a canonical 16-bit mono PCM header at 8–192 kHz")
    if not any(memoryview(audio)[PCM_WAVE_HEADER.size:]):
        raise ValueError("narration WAV must contain non-silent PCM")
    return data_size * 1000 // byte_rate


def read_narration(folder, sentences):
    with (folder / "base.wav").open("rb") as stream:
        audio = stream.read(MAX_MEDIA_BYTES + 1)
    duration = narration_duration(audio)
    metadata = json.loads((folder / "base.json").read_text(encoding="utf-8-sig"))
    if (not isinstance(metadata, dict) or metadata.get("track") != "media/base.wav"
            or metadata.get("variant") != "base" or not nonempty_text(metadata.get("voice"))
            or not metadata["voice"].startswith("Synthetic ")):
        raise ValueError("invalid synthetic base narration metadata")
    if type(metadata.get("durationMs")) is not int or metadata["durationMs"] != duration:
        raise ValueError("narration duration does not match WAV")
    cues = metadata.get("cues")
    if not isinstance(cues, list) or len(cues) != len(sentences):
        raise ValueError("expected one narration cue per base sentence")
    previous_end = 0
    for cue, sentence in zip(cues, sentences):
        if not isinstance(cue, dict) or cue.get("sentence") != sentence["id"]:
            raise ValueError("narration cue sentence does not match base sentence order")
        text_hash = hashlib.sha256(sentence["text"].encode("utf-8")).hexdigest()
        if cue.get("textSha256") != text_hash:
            raise ValueError(f"stale narration text for {sentence['id']}")
        start, end = cue.get("startMs"), cue.get("endMs")
        if type(start) is not int or type(end) is not int or not previous_end <= start < end <= duration:
            raise ValueError(f"invalid narration cue range for {sentence['id']}")
        previous_end = end
    return audio, metadata


def build_pack(source, destination, narration=None):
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
    if narration is not None:
        audio, metadata = read_narration(narration, story["base"])
        files["media/base.wav"] = audio
        files["cues/base.json"] = encode(metadata)
        files["rights.json"] = encode({
            **rights,
            "provenance": f"{rights['provenance']}. Narration uses {metadata['voice']}.",
            "terms": f"{rights['terms']}. Synthetic narration pronunciation review pending.",
            "approval": "development-only",
            "resources": resources + ["media/base.wav", "cues/base.json"],
        })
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
    for name, content in files.items():
        if name.endswith(".json") and len(content) > MAX_JSON_BYTES:
            raise ValueError(f"JSON entry exceeds 4 MiB: {name}")
    if sum(map(len, files.values())) > MAX_CONTENT_BYTES:
        raise ValueError("package contents exceed 64 MiB")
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
    parser.add_argument("--narration", type=pathlib.Path, help="folder containing frozen base.wav and base.json")
    args = parser.parse_args()
    try:
        build_pack(args.source, args.destination, args.narration)
    except (OSError, ValueError, KeyError, TypeError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
