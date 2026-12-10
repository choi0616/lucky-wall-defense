"""아이템 그림 생성: python gen_items.py items.tsv 출력폴더 [시드]  (모델은 한 번만 불러옴, 768x768)"""
import sys, os, glob, time, torch
from diffusers import StableDiffusionXLPipeline, LCMScheduler
S = glob.glob("/tmp/hf/models--stabilityai--stable-diffusion-xl-base-1.0/snapshots/*")[0]
L = glob.glob("/tmp/hf/models--latent-consistency--lcm-lora-sdxl/snapshots/*")[0]
STYLE = ("isolated single game item sticker icon, one object centered, cute hand painted fantasy rpg item art, east asian style, "
         "bold clean outline, vibrant colors, soft shading, isolated on pure plain white background, empty background")
NEG = "pattern, repeated, tiled, wallpaper, seamless, multiple copies, decorative frame, ornate border, card, stars background, clouds background, text, watermark, logo, letters, person, character, hands, multiple objects, background scenery, frame, border, blurry, photo, realistic"
lst, out = sys.argv[1], sys.argv[2]; seed = int(sys.argv[3]) if len(sys.argv) > 3 else 7
os.makedirs(out, exist_ok=True)
torch.set_num_threads(4)
pipe = StableDiffusionXLPipeline.from_pretrained(S, variant="fp16", torch_dtype=torch.bfloat16, low_cpu_mem_usage=True, use_safetensors=True)
pipe.scheduler = LCMScheduler.from_config(pipe.scheduler.config)
pipe.load_lora_weights(L); pipe.fuse_lora()
for line in open(lst, encoding="utf-8"):
    if not line.strip() or line.startswith("#"): continue
    name, prompt = line.rstrip("\n").split("\t", 1)
    p = f"{out}/{name}.png"
    if os.path.exists(p): continue
    t = time.time()
    img = pipe(prompt + ", " + STYLE, negative_prompt=NEG, num_inference_steps=8, guidance_scale=2.0,
               width=768, height=768, generator=torch.Generator().manual_seed(seed)).images[0]
    img.save(p); print(name, f"{time.time()-t:.0f}s", flush=True)
print("DONE", flush=True)
