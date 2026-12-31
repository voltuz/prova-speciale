"""Records the co-driver: every pace note the game can ask for, spoken in Italian by an invented voice.
     python tools/speak_notes.py design <work folder>    a few voices to choose from, as voice0.wav, voice1.wav ...
     python tools/speak_notes.py takes <work folder> [takes]   says every line several times with the voice in voice.wav
     python tools/speak_notes.py listen <work folder>    optional: starts on the finished takes while others are still being made
     python tools/speak_notes.py choose <work folder> [engine.wav]    a speech recogniser picks the two clearest takes of each; writes game/voice.
         The engine is microphone.wav of the loudest car (tests: --car delta_gra --wav <folder>): what is clear in silence may not be at full throttle.
Needs: pip install torch qwen-tts soundfile scipy   (about 11 GB with the models). Much faster with a graphics card; for AMD on
Windows take torch from https://repo.amd.com/rocm/whl/gfx110X-all/ or the page for your card.
The voice comes from Qwen3-TTS (Apache 2.0). It is described in words and belongs to nobody. Whoever wants other words
changes WORDS. After changing a stage or sim/PaceNotes.cs: build the tests, then takes and choose; only new calls are recorded.
"""
import json, os, re, sys
import numpy as np
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RATE = 24000

# He must speak up over an engine without shouting. "Calm" and "close microphone" gave a newsreader, "loud" or "adrenaline" a shrill voice.
VOICE = ("Italian man, about forty, native speaker, low rough voice. He sits strapped in a rally car at full speed and calls the pace notes over the roar of the engine: "
         "raised voice, tense, short of breath, fast and clipped. Raw amateur recording, not an actor.")
SAMPLE = "Destra quattro lunga, cento! Sinistra due chiude, in destra uno stringe! Attenzione, tornante sinistro! Duecento, destra cinque apre, in sinistra tre!"

NUMBER = ["", "uno", "due", "tre", "quattro", "cinque", "sei"]        # 1 is the tightest, as on the screen
METRES = {30: "trenta", 40: "quaranta", 50: "cinquanta", 60: "sessanta", 70: "settanta", 80: "ottanta", 100: "cento", 120: "centoventi", 150: "centocinquanta", 200: "duecento", 250: "duecentocinquanta", 300: "trecento", 400: "quattrocento"}
# What sim/PaceNotes.cs can say about a bend, or about a straight. The comma is the breath before an instruction.
WORDS = {"double": "doppia", "long": "lunga", "sharp": "secca", "tightens": "chiude", "opens": "apre", "flat": "in pieno", "overcrest": "su dosso", "onbridge": "sul ponte", "narrows": "stringe",
         "keepin": ", tieni", "late": ", ritarda", "cut": ", taglia", "dontcut": ", non tagliare", "crest": "dosso", "jump": "salto", "bridge": "ponte", "bumpy": "sconnesso",
         "rocksout": ", sassi fuori", "dropout": ", vuoto fuori", "throughford": "nel guado", "ongutter": "su cunetta", "ongravel": "su sterrato", "onasphalt": "su asfalto", "onrock": "su roccia", "onsmooth": ", fondo buono",
         "ford": "guado", "gutter": "cunetta", "gravel": "sterrato", "asphalt": "asfalto", "rock": "fondo roccioso", "smooth": "fondo buono"}
WORDS |= {f"tightens{n}": f"chiude {NUMBER[n]}" for n in range(1, 7)}
OTHER = {"caution": "attenzione", "brake": "frena", "watch": "occhio", "n5": "cinque", "n4": "quattro", "n3": "tre", "n2": "due", "n1": "uno", "go": "via", "finish": "fine prova", "finish_best": "fine prova, miglior tempo, grande"}

def say(name):
    """From the name of a recording to its words: in_r4_tightens2_dontcut is "in destra quattro chiude due, non tagliare"."""
    if name in OTHER: return OTHER[name]
    if re.fullmatch(r"d\d+", name): return METRES[int(name[1:])]
    out = ""
    for part in name.split("_"):
        if part in ("in", "per"): out += " " + part
        elif m := re.fullmatch(r"([rl])([0-6])", part):
            right, n = m[1] == "r", int(m[2]); out += (" tornante " + ("destro" if right else "sinistro")) if n == 0 else (" destra " if right else " sinistra ") + NUMBER[n]
        else: word = WORDS[part]; out += word if word[0] == "," else " " + word
    return out.strip().replace("tornante destro lunga", "tornante destro lungo").replace("tornante sinistro lunga", "tornante sinistro lungo")

def lines():
    """Every recording the stages ask for. Build the tests first; they know the notes."""
    import subprocess
    return {n: say(n) for n in subprocess.run([f"{ROOT}/tests/bin/Release/net10.0/RallyTests.exe", "--calls"], capture_output=True, text=True, check=True).stdout.split()}

LOUD = {"caution", "brake", "watch", "go", "finish_best"}   # an exclamation mark on every call drives the voice up
def written(name, text): return text[0].upper() + text[1:] + ("!" if name in LOUD else ".")

def model(kind):
    import torch; from qwen_tts import Qwen3TTSModel
    gpu = torch.cuda.is_available()
    m = Qwen3TTSModel.from_pretrained(f"Qwen/Qwen3-TTS-12Hz-1.7B-{kind}", device_map="cuda:0" if gpu else "cpu", dtype=torch.bfloat16 if gpu else torch.float32)
    # The last step, from codes to sound, stays on the processor: AMD cards compile it anew for every length.
    ear = m.model.speech_tokenizer; ear.model = ear.model.to("cpu", torch.float32); ear.device = torch.device("cpu")
    return m

def design(folder, count=5):
    import torch, soundfile as sf
    m = model("VoiceDesign"); torch.manual_seed(300)
    wavs, sr = m.generate_voice_design(text=[SAMPLE] * count, language=["Italian"] * count, instruct=[VOICE] * count)
    for k, w in enumerate(wavs): sf.write(f"{folder}/voice{k}.wav", w, sr); print("VOICE", k, f"{len(w) / sr:.1f} s", flush=True)

def takes(folder, count=3, part=0, parts=1):
    import torch, soundfile as sf
    m = model("Base"); prompt = m.create_voice_clone_prompt(ref_audio=f"{folder}/voice.wav", ref_text=SAMPLE); os.makedirs(f"{folder}/takes", exist_ok=True)
    # Every line is turned into sound together with the sample before it. Its last two seconds are enough for that.
    ear = m.model.speech_tokenizer; whole = ear.decode; skip = max(0, prompt[0].ref_code.shape[0] - 25)
    def short(codes): wavs, sr = whole([{"audio_codes": c["audio_codes"][skip:]} for c in codes]); return [np.concatenate([np.zeros(round(len(w) * skip / (len(c["audio_codes"]) - skip)), np.float32), w]) for w, c in zip(wavs, codes)], sr
    ear.decode = short
    todo = [(n, t, k) for k in range(count) for n, t in lines().items() if not os.path.exists(f"{folder}/takes/{n}.{k}.wav")][part::parts]
    for i in range(0, len(todo), 24):
        some = todo[i:i + 24]; torch.manual_seed(7000 + i + part + len(todo))
        wavs, sr = m.generate_voice_clone(text=[written(n, t) for n, t, _ in some], language=["Italian"] * len(some), voice_clone_prompt=prompt, max_new_tokens=60)
        for (n, _, k), w in zip(some, wavs):
            if len(trim(w, sr)) > sr * .15: sf.write(f"{folder}/takes/{n}.{k}.wav", w, sr)      # a single word sometimes comes out silent; run again to fill the gaps
        print(f"TAKES {i + len(some)} of {len(todo)}", flush=True)

def trim(w, sr):
    """Cuts the silence before and after, leaving a breath's edge."""
    hop = sr // 200; e = np.array([np.sqrt(np.mean(w[i:i + hop * 2] ** 2)) for i in range(0, len(w) - hop, hop)]); loud = np.nonzero(e > max(e.max() * .045, .004))[0]
    if len(loud) == 0: return w[:0]
    a, b = max(0, loud[0] * hop - sr // 100), min(len(w), (loud[-1] + 2) * hop + sr // 40); w = w[a:b].copy(); f = min(sr // 200, len(w) // 4); w[:f] *= np.linspace(0, 1, f); w[-f * 3:] *= np.linspace(1, 0, f * 3)
    return w

def faster(w, sr, by):
    """Shortens speech without changing its pitch, by overlapping pieces where they fit best."""
    if by <= 1.01: return w
    n = int(sr * .030); half = n // 2; look = int(sr * .008); win = np.hanning(n); out = np.zeros(int(len(w) / by) + 2 * n); s = np.pad(w, (look, 2 * n + look)); at = 0; k = 0; norm = np.zeros_like(out)
    while k * half + n < len(out) and int(k * half * by) + look + n + half < len(s):
        ideal = int(k * half * by) + look
        if k: follow = s[at + half:at + half + n]; best = max(range(-look, look + 1, 2), key=lambda d: float(np.dot(s[ideal + d:ideal + d + n], follow))); at = ideal + best
        else: at = ideal
        out[k * half:k * half + n] += s[at:at + n] * win; norm[k * half:k * half + n] += win; k += 1
    return (out / np.maximum(norm, .3))[:int(len(w) / by)]

def pitch(w, sr):
    """How high the voice is, in Hz: the typical value over the voiced parts."""
    n = sr // 25; found = []; w = w / (np.abs(w).max() + 1e-6)
    for i in range(0, len(w) - 2 * n, n // 2):
        x = w[i:i + 2 * n]
        if np.sqrt(np.mean(x[:n] ** 2)) < .05: continue
        a, b = sr // 450, sr // 65; r = np.array([np.dot(x[:n], x[k:k + n]) / np.sqrt(np.dot(x[:n], x[:n]) * np.dot(x[k:k + n], x[k:k + n]) + 1e-9) for k in range(a, b)])
        if r.max() > .75: found.append(sr / (a + int(np.nonzero(r > r.max() * .93)[0][0])))
    return float(np.median(found)) if found else 0

DEEPER = .94       # speaking up lifts the voice; this takes a little of it back
def deeper(w, sr):
    """Lowers the voice and leaves its length to faster()."""
    from scipy.signal import resample_poly
    return resample_poly(w, 50, round(50 * DEEPER)).astype(np.float32)

def intercom(w, sr):
    """A man beside you in a bare metal cabin, over helmet headphones: a small overdriven microphone, squeezed to one loudness,
    and the short clatter of the walls. Engine, wind and breath are added in the game (sim/Intercom.cs). Returns left and right."""
    from scipy.signal import butter, sosfilt
    band = lambda x, lo, hi, order=2: sosfilt(butter(order, [lo, hi], "band", fs=sr, output="sos"), x)
    w = band(w, 260, 4300); w = w + .9 * band(w, 1100, 3000, 1)
    level = np.sqrt(np.convolve(w ** 2, np.ones(sr // 60) / (sr // 60), "same")) + 1e-4; ref = np.percentile(level, 85); w = w * (ref / np.maximum(level, ref * .1)) ** .6
    w = w / (np.sqrt(np.mean(w ** 2)) + 1e-6) * .20
    w = np.tanh(w * 2.4 + .3) - np.tanh(.3); w = band(w, 240, 4600)             # overdriven a little; at 4 the numbers get lost over the engine
    w = np.concatenate([w, np.zeros(int(sr * .07))]); out = []
    # Steel, glass and roll cage are a few feet away: many echoes within a few hundredths of a second, dull soon after.
    for ear, near in ((0, .86), (1, 1.0)):
        rng = np.random.default_rng(5 + ear); room = np.zeros(int(sr * .065))
        for t in rng.uniform(.0025, .06, 46): room[int(t * sr)] += rng.choice([-1, 1]) * np.exp(-t / .017)
        wall = np.convolve(w, room)[:len(w)]; wall = band(wall, 300, 3200, 1); direct = np.concatenate([np.zeros((1 - ear) * 6), w])[:len(w)]
        out.append(near * direct + wall * .22 * np.sqrt(np.mean(w ** 2) / (np.mean(wall ** 2) + 1e-9)))
    out = np.stack(out, 1); return np.tanh(out / np.sqrt(np.mean(out ** 2)) * .33) / 1.55      # as loud as the engine at full throttle; the ogg file's peaks end up a third higher than these

def plain(s):
    for d, word in (("250", "duecentocinquanta"), ("150", "centocinquanta"), ("120", "centoventi"), ("400", "quattrocento"), ("300", "trecento"), ("200", "duecento"), ("100", "cento"), ("80", "ottanta"), ("70", "settanta"), ("60", "sessanta"), ("50", "cinquanta"), ("40", "quaranta"), ("30", "trenta"), ("6", "sei"), ("5", "cinque"), ("4", "quattro"), ("3", "tre"), ("2", "due"), ("1", "uno")): s = s.replace(d, word)
    return re.sub(r"[^a-zàèéìòù ]", " ", s.lower()).split()

def finish(w, sr, text):
    """From a trimmed take to what the game plays."""
    goal = .16 + len(text.replace(" ", "")) / 17.5; w = deeper(w, sr)
    return intercom(faster(w, sr, min(1.22 / DEEPER, max(1 / DEEPER, len(w) / sr / goal))), sr)

def listen(folder, engine=None):
    """Writes down what every take says. Can run while takes are still being made, and again later for the new ones.
    With the sound of an engine (microphone.wav from the test program's --wav) it hears them as the player does at full throttle."""
    import glob, time, torch, soundfile as sf; from scipy.signal import resample_poly; from transformers import WhisperForConditionalGeneration, WhisperProcessor
    gpu = torch.cuda.is_available(); at, kind = ("cuda:0", torch.float16) if gpu else ("cpu", torch.float32); name = "openai/whisper-large-v3-turbo"
    ear = WhisperForConditionalGeneration.from_pretrained(name, dtype=kind).to(at).eval(); hands = WhisperProcessor.from_pretrained(name); note = f"{folder}/{'heard_loud' if engine else 'heard'}.json"
    if engine: e, rate = sf.read(engine); car = resample_poly(e.mean(1), 80, 147)[RATE // 2:]
    heard = json.load(open(note, encoding="utf-8")) if os.path.exists(note) else {}
    hint = hands.get_prompt_ids("Note del navigatore di rally: destra tre chiude, in sinistra due stringe, tornante destro apre, sinistra sei lunga, per destra quattro, non tagliare, sinistra tre, taglia, tieni, ritarda, su dosso, ponte, sconnesso, sassi fuori, vuoto fuori, nel guado, su cunetta, su sterrato, su asfalto, su roccia, fondo roccioso, fondo buono, cento, attenzione, frena, occhio, via!", return_tensors="pt").to(at)
    todo = [f for f in sorted(glob.glob(f"{folder}/takes/*.wav"), key=os.path.getmtime) if os.path.basename(f) not in heard and time.time() - os.path.getmtime(f) > 2]
    for i in range(0, len(todo), 16):
        some = todo[i:i + 16]; sound = []
        for f in some:
            w, sr = sf.read(f); w = trim(w.astype(np.float32), sr); quiet = np.zeros(sr // 3, np.float32)
            if engine and len(w) > sr * .1: w = finish(w, sr, say(os.path.basename(f).split(".")[0])).mean(1) * 1.5
            w = np.concatenate([quiet, w, quiet]); w = np.clip((w + np.resize(car, len(w))) * .8, -1, 1) if engine else w; sound.append(resample_poly(w, 2, 3).astype(np.float32))
        x = hands(sound, sampling_rate=16000, return_tensors="pt").input_features.to(at, kind); x = torch.cat([x, x[-1:].repeat(16 - len(some), 1, 1)]) if len(some) < 16 else x   # one size only, or the card prepares anew
        with torch.no_grad(): said = ear.generate(x, language="it", task="transcribe", prompt_ids=hint, max_new_tokens=40, return_dict_in_generate=True, output_scores=True)
        for k, f in enumerate(some):
            ids = said.sequences[k]; logp = [torch.log_softmax(s[k].float(), -1)[ids[len(ids) - len(said.scores) + j]].item() for j, s in enumerate(said.scores)]; keep = [p for p in logp if np.isfinite(p)]
            text = hands.decode(ids, skip_special_tokens=True); heard[os.path.basename(f)] = (" ".join(plain(text)), float(np.exp(np.mean(keep))) if keep else 0)
        json.dump(heard, open(note, "w", encoding="utf-8")); print("HEARD", len(heard), flush=True)

def choose(folder, engine=None):
    import soundfile as sf, glob; from difflib import SequenceMatcher
    listen(folder); heard = json.load(open(f"{folder}/heard.json", encoding="utf-8")); loud = {}
    if engine: listen(folder, engine); loud = json.load(open(f"{folder}/heard_loud.json", encoding="utf-8"))
    out = f"{ROOT}/game/voice"; os.makedirs(out, exist_ok=True); table, doubt, high = {}, [], []
    for f in glob.glob(f"{out}/*.ogg*"):
        if re.sub(r"(_b)?\.ogg(\.import)?$", "", os.path.basename(f)) not in lines(): os.remove(f)      # no stage asks for it any more
    for name, text in lines().items():
        found = []; want = plain(text)
        for f in sorted(glob.glob(f"{folder}/takes/{name}.*.wav")):
            w, sr = sf.read(f); w = trim(w.astype(np.float32), sr); s = len(w) / sr
            if s < .15 or s > .75 + .13 * len(text): continue
            got, sure = heard.get(os.path.basename(f), ("", 0)); match = SequenceMatcher(None, "".join(want), got.replace(" ", "")).ratio()   # "in tornante" is often heard as one word
            over, firm = loud.get(os.path.basename(f), (got, 0)); over = SequenceMatcher(None, "".join(want), over.replace(" ", "")).ratio()
            pace = len(text.replace(" ", "")) / s; hz = pitch(w, sr); found.append((match * 3 + sure + over * 8 + firm - .06 * abs(pace - 16) - .008 * max(0, abs(hz - 255) - 15), min(match, over), w, sr, got, hz))
        found.sort(key=lambda t: -t[0])
        if not found: doubt.append((name, text, "no usable take")); continue
        if found[0][1] < .999: doubt.append((name, text, f"best take only {found[0][1]:.0%} understood"))
        # Two different takes of each call, so that a repeated note is not the same sound again. One badly said is not worth it.
        pair = [found[0], found[1] if len(found) > 1 and found[1][1] >= found[0][1] else found[0]]; length = 0
        for (_, _, w, sr, _, hz), end in zip(pair, ("", "_b")):
            w = finish(w, sr, text); length = max(length, len(w) / sr); high.append(hz * DEEPER)
            sf.write(f"{out}/{name}{end}.ogg", w.astype(np.float32), sr, format="OGG", subtype="VORBIS", compression_level=.2)
        table[name] = {"text": text, "length": round(length, 3)}
    json.dump(table, open(f"{ROOT}/game/data/voice.json", "w", encoding="utf-8", newline="\n"), indent=1, ensure_ascii=False)
    print(f"CHOSEN {len(table)} of {len(lines())}, {sum(t['length'] for t in table.values()):.0f} s, pitch {np.median(high):.0f} Hz ({np.percentile(high, 5):.0f} to {np.percentile(high, 95):.0f}), {len(doubt)} in doubt"); [print("  ", *d, sep=" | ") for d in doubt]

if __name__ == "__main__":
    what, folder, *more = sys.argv[1:]
    {"design": design, "takes": takes, "listen": listen, "choose": choose}[what](folder, *(int(m) if m.isdigit() else m for m in more))
