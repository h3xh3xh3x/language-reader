"""Generate a reproducible Ukrainian stress fixture with the readpack compiler."""

import argparse
import json
from pathlib import Path
import sys
from tempfile import TemporaryDirectory

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "compiler"))
from build_packs import build_pack


WORDS = ("Оле́на", "чита́є", "кни́жку", "вго́лос")
SENSES = ("reader", "read", "book", "aloud")
RELATIONS = ("nsubj", "root", "obj", "advmod")


def sentence(identifier, repeats, verb=WORDS[1]):
    text = ""
    tokens = []
    for repeat in range(repeats):
        if repeat:
            text += " — "
        text += "📚 «"
        head = f"t{len(tokens) + 2}"
        for word, sense, relation, separator in zip(
            (WORDS[0], verb, *WORDS[2:]), SENSES, RELATIONS, (" ", " ", " ", "»")
        ):
            start = len(text)
            text += word
            tokens.append({
                "id": f"t{len(tokens) + 1}",
                "range": [start, len(text)],
                "sense": sense,
                "features": {},
                "head": None if relation == "root" else head,
                "rel": relation,
                "why": f"Synthetic annotation for {sense}.",
            })
            text += separator
    return {"id": identifier, "scene": "reading-aloud", "text": text + ".", "tokens": tokens}


def generate(destination):
    story = {
        "workId": "acceptance-stress-uk-5000",
        "editionId": "synthetic-acceptance",
        "revision": 1,
        "language": "uk",
        "title": "Synthetic Ukrainian stress fixture (5,000 words)",
        "rights": {
            "provenance": "Original synthetic acceptance fixture",
            "terms": "Repository development and testing",
            "attribution": "Language Reader project",
            "approval": "development-only",
            "resources": [
                "variants/base/01.json", "variants/past/01.json", "alignments.json",
                "lexicon.json", "practice/01.json",
            ],
        },
        "base": [sentence(f"stress.base.{index}", 250) for index in range(1, 6)],
        "past": [sentence("stress.past.1", 1, "чита́ла")],
        "alignments": [
            {"scene": "reading-aloud", "base": "stress.base.1", "past": "stress.past.1"},
        ],
        "lexicon": {
            "reader": {"lemma": "Олена", "gloss": "Olena"},
            "read": {"lemma": "читати", "gloss": "to read"},
            "book": {"lemma": "книжка", "gloss": "book"},
            "aloud": {"lemma": "вголос", "gloss": "aloud"},
        },
        "practice": [{
            "id": "stress.practice.1",
            "scene": "reading-a-letter",
            "prompt": "Enter the Ukrainian word for aloud after the phrase «Марко читає лист».",
            "accepted": ["вголос", "вго́лос"],
            "explanation": "Вголос means aloud.",
        }],
    }
    with TemporaryDirectory() as temporary:
        source = Path(temporary) / "stress.json"
        source.write_text(json.dumps(story, ensure_ascii=False), encoding="utf-8")
        build_pack(source, destination)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    generate(parser.parse_args().destination)
