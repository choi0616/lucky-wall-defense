"""여러 유닛을 한 번에 생성(모델을 한 번만 불러옴). 사용: python gen_batch.py 목록.tsv 출력폴더 시드1 시드2 ...
목록.tsv: 이름<TAB>프롬프트[|네거티브] 한 줄에 하나"""
import sys, os, glob, time, torch
from diffusers import StableDiffusionXLPipeline, LCMScheduler
sys.path.insert(0, os.path.dirname(__file__))
import gen_sd
S = glob.glob("/tmp/hf/models--stabilityai--stable-diffusion-xl-base-1.0/snapshots/*")[0]
L = glob.glob("/tmp/hf/models--latent-consistency--lcm-lora-sdxl/snapshots/*")[0]
lst, out = sys.argv[1], sys.argv[2]; seeds = [int(s) for s in sys.argv[3:]] or [1]
os.makedirs(out, exist_ok=True)
torch.set_num_threads(4)
pipe = StableDiffusionXLPipeline.from_pretrained(S, variant="fp16", torch_dtype=torch.bfloat16, low_cpu_mem_usage=True, use_safetensors=True)
pipe.scheduler = LCMScheduler.from_config(pipe.scheduler.config)
pipe.load_lora_weights(L); pipe.fuse_lora()
for line in open(lst, encoding="utf-8"):
    if not line.strip() or line.startswith("#"): continue
    name, prompt = line.rstrip("\n").split("\t", 1)
    neg = gen_sd.NEG
    if "|" in prompt: prompt, e = prompt.split("|", 1); neg = e + ", " + neg
    for s in seeds:
        p = f"{out}/{name}_{s}.png"
        if os.path.exists(p): continue
        t = time.time()
        img = pipe(prompt + ", " + gen_sd.STYLE, negative_prompt=neg, num_inference_steps=8, guidance_scale=2.0,
                   width=768, height=1024, generator=torch.Generator().manual_seed(s)).images[0]
        img.save(p); print(name, s, f"{time.time()-t:.0f}s", flush=True)
print("DONE", flush=True)
