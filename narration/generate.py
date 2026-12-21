"""Regenerate the development narration from the compiler's sample stories."""

from ctypes import CDLL, CFUNCTYPE, POINTER, c_int, c_short, c_size_t, c_void_p, string_at
import hashlib
import json
import os
from pathlib import Path
import wave

from espeakng_loader import get_data_path, get_library_path


NARRATION = Path(__file__).resolve().parent
VOICES = {"uk": "Ukrainian", "la": "Latin"}
PCM_WIDTH = 2
SYNCHRONOUS_OUTPUT = 2
UTF8_INPUT = 1


def generate_story(engine, sample_rate, language, voice):
    source = NARRATION.parent / "compiler" / "samples" / f"{language}.json"
    story = json.loads(source.read_text(encoding="utf-8"))
    if engine.espeak_SetVoiceByName(language.encode("ascii")) != 0:
        raise RuntimeError(f"eSpeak NG voice unavailable: {language}")

    # eSpeak's synchronous callback returns native-endian 16-bit mono PCM.
    chunks = []

    @CFUNCTYPE(c_int, POINTER(c_short), c_int, c_void_p)
    def receive_pcm(samples, count, _events):
        if samples and count > 0:
            chunks.append(string_at(samples, count * PCM_WIDTH))
        return 0

    engine.espeak_SetSynthCallback(receive_pcm)
    frames = 0
    cues = []
    audio = bytearray()
    for sentence in story["base"]:
        written = sentence["text"]
        spoken = written.replace("📚", "").strip().encode("utf-8")
        chunks.clear()
        if engine.espeak_Synth(spoken, c_size_t(len(spoken) + 1), 0, 1, 0, UTF8_INPUT, None, None) != 0:
            raise RuntimeError(f"Synthesis failed for {sentence['id']}")
        pcm = b"".join(chunks)
        if not any(pcm):
            raise RuntimeError(f"Silent synthesis for {sentence['id']}")

        start = frames * 1000 // sample_rate
        frames += len(pcm) // PCM_WIDTH
        cues.append({
            "sentence": sentence["id"],
            "startMs": start,
            "endMs": frames * 1000 // sample_rate,
            "textSha256": hashlib.sha256(written.encode("utf-8")).hexdigest(),
        })
        audio.extend(pcm)

    folder = NARRATION / language
    folder.mkdir(exist_ok=True)
    with wave.open(str(folder / "base.wav"), "wb") as track:
        track.setparams((1, PCM_WIDTH, sample_rate, frames, "NONE", "not compressed"))
        track.writeframes(audio)
    metadata = {
        "track": "media/base.wav",
        "variant": "base",
        "voice": f"Synthetic {voice} (eSpeak NG)",
        "durationMs": frames * 1000 // sample_rate,
        "cues": cues,
    }
    (folder / "base.json").write_text(json.dumps(metadata, indent=2) + "\n", encoding="utf-8", newline="\n")


def main():
    engine = CDLL(get_library_path())
    data_parent = os.fsencode(Path(get_data_path()).parent)
    sample_rate = engine.espeak_Initialize(SYNCHRONOUS_OUTPUT, 0, data_parent, 0)
    if sample_rate <= 0:
        raise RuntimeError("eSpeak NG initialization failed")
    try:
        for language, voice in VOICES.items():
            generate_story(engine, sample_rate, language, voice)
    finally:
        engine.espeak_Terminate()


if __name__ == "__main__":
    main()
