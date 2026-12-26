"""Private, offline inference worker. Only the authenticated MirbadLLM router publishes its API."""
import io
import gc
from speech_pool import SpeechPool, Unavailable
import wave
from typing import Literal

import numpy as np
import soundfile as sf
import torch
from fastapi import FastAPI, Form, HTTPException, Response, UploadFile
from omnivoice.models.omnivoice import OmniVoice
from pydantic import BaseModel, Field
from scipy.signal import resample_poly
from transformers import Qwen3ASRForConditionalGeneration, Qwen3ASRProcessor
from transformers.models.higgs_audio_v2_tokenizer.modeling_higgs_audio_v2_tokenizer import (
    HiggsAudioV2TokenizerPreTrainedModel,
)

torch.set_num_threads(4)
app = FastAPI(docs_url=None, redoc_url=None, openapi_url=None)


def load_recognizer():
    recognizer, info = Qwen3ASRForConditionalGeneration.from_pretrained(
        "/models/qwen3-asr-hf", dtype=torch.bfloat16, device_map="cuda", output_loading_info=True)
    if info["missing_keys"] or info["unexpected_keys"] or info["mismatched_keys"]:
        raise RuntimeError("Incompatible ASR checkpoint")
    return recognizer.eval(), Qwen3ASRProcessor.from_pretrained("/models/qwen3-asr-hf")


def load_voice(tag, language, speed, seed):
    model = OmniVoice.from_pretrained("/models/harf-" + tag, device_map="cuda", dtype=torch.float16)
    samples, rate = sf.read("/models/voices/replica-" + tag + ".wav", dtype="float32")
    prompt = model.create_voice_clone_prompt(
        ref_audio=(torch.from_numpy(samples).unsqueeze(0), rate),
        ref_text="إذا ضاعفت القوة والكتلة ثابتة، التسارع رح يتضاعف كمان.")
    return model, language, speed, seed, prompt


def release():
    # The pinned Transformers LRU keys include self and retain each entire CUDA tokenizer.
    HiggsAudioV2TokenizerPreTrainedModel._get_conv1d_layers.cache_clear()
    gc.collect()
    torch.cuda.empty_cache()


pool = SpeechPool({
    "qwen3-asr-0.6b": load_recognizer,
    "harf-sy": lambda: load_voice("sy", "levantine arabic", 0.82, 42),
    "harf-sa": lambda: load_voice("sa", "najdi arabic", 1.0, 29),
}, torch.cuda.memory_allocated, release)


@app.exception_handler(Unavailable)
async def unavailable(request, exc):
    missing = exc.args[0]
    return Response(str(missing), status_code=409 if missing > 0 else 503)


@app.get("/scheduler/next")
def next_start():
    return pool.next_start() or Response(status_code=204)


@app.post("/scheduler/decision/{ticket}")
def decide(ticket: str, allow: bool, missing: float = 0):
    return Response(status_code=204 if pool.decide(ticket, allow, missing) else 409)


@app.get("/scheduler/state")
def state():
    return pool.state()


@app.post("/scheduler/load/{key}")
def load(key: str):
    if key not in pool.loaders:
        raise HTTPException(404, "Unknown speech checkpoint")
    # Use the same reservation, GPU lock and last-use clock as a real audio request.
    with pool.use(key):
        return Response(status_code=204)


@app.post("/scheduler/unload/{key}/{epoch}")
def unload(key: str, epoch: str):
    return Response(status_code=204 if pool.unload(key, epoch) else 409)


@app.get("/health")
def health():
    return {"ready": True}


class Speech(BaseModel):
    model: Literal["harf-arabic"]
    voice: Literal["sy", "sa"]
    input: str = Field(min_length=1, max_length=1500)
    response_format: Literal["wav"] = "wav"


@app.post("/v1/audio/speech")
def speech(request: Speech):
    if not request.input.strip():
        raise HTTPException(400, "Empty text")
    with pool.use("harf-" + request.voice) as voice, torch.inference_mode(), torch.random.fork_rng(devices=[0]):
        model, language, speed, seed, prompt = voice
        torch.manual_seed(seed)
        audio = model.generate(text=request.input, language=language, voice_clone_prompt=prompt,
                               speed=speed, num_step=16, guidance_scale=2.0, t_shift=0.1, denoise=True)[0]
        output = io.BytesIO()
        sf.write(output, np.asarray(audio).squeeze(), 24000, format="WAV", subtype="PCM_16")
        return Response(output.getvalue(), media_type="audio/wav")


@app.post("/v1/audio/transcriptions")
def transcribe(file: UploadFile, model: str = Form(), language: str = Form("ar")):
    if model != "qwen3-asr-0.6b" or language not in ("ar", "en"):
        raise HTTPException(400, "Unsupported transcription model or language")
    try:
        with wave.open(file.file, "rb") as wav:
            rate, frames = wav.getframerate(), wav.getnframes()
            if (wav.getnchannels() != 1 or wav.getsampwidth() != 2 or
                    rate not in (8000, 16000, 22050, 24000, 44100, 48000) or not 0 < frames <= 60 * rate):
                raise ValueError()
            samples = np.frombuffer(wav.readframes(frames), dtype="<i2").astype(np.float32) / 32768
            if len(samples) != frames:
                raise ValueError()
    except (ValueError, wave.Error, EOFError, OSError) as exc:
        raise HTTPException(400, "Expected at most 60 seconds of mono PCM16 WAV") from exc
    if rate != 16000:
        samples = resample_poly(samples, 16000, rate)
    with pool.use(model) as (recognizer, processor), torch.inference_mode():
        inputs = processor.apply_transcription_request(samples, language=language, return_tensors="pt")
        inputs = inputs.to("cuda", dtype=torch.bfloat16)
        ids = recognizer.generate(**inputs, max_new_tokens=384, do_sample=False)
        text = processor.decode(ids[0, inputs.input_ids.shape[-1]:], skip_special_tokens=True)
        return {"text": text.strip()}
