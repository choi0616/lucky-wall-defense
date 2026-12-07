"""생성된 그림의 일부(사각형 목록)만 다시 그린다. 사용:
python inpaint_sd.py 입력.png 출력접두어 "프롬프트|네거티브" x0,y0,x1,y1 [...] -- 시드..."""
import sys, glob, torch, time
import numpy as np
from PIL import Image, ImageFilter
from diffusers import StableDiffusionXLInpaintPipeline, LCMScheduler
S = glob.glob("/tmp/hf/models--stabilityai--stable-diffusion-xl-base-1.0/snapshots/*")[0]
L = glob.glob("/tmp/hf/models--latent-consistency--lcm-lora-sdxl/snapshots/*")[0]
STYLE = "cute chibi game character illustration, 2d anime style, clean line art, soft cel shading"
NEG = "realistic, 3d render, photo, text, watermark, blurry"
a = sys.argv[1:]; i = a.index("--")
src, pre, prompt = a[0], a[1], a[2]; boxes = a[3:i]; seeds = [int(s) for s in a[i+1:]] or [1]
neg = NEG
if "|" in prompt: prompt, e = prompt.split("|", 1); neg = e + ", " + NEG
im = Image.open(src).convert("RGB")
m = np.zeros((im.height, im.width), np.uint8)
for b in boxes:
    x0, y0, x1, y1 = map(int, b.split(",")); m[y0:y1, x0:x1] = 255
mask = Image.fromarray(m).filter(ImageFilter.GaussianBlur(6))
torch.set_num_threads(4)
pipe = StableDiffusionXLInpaintPipeline.from_pretrained(S, variant="fp16", torch_dtype=torch.bfloat16,
                                                        low_cpu_mem_usage=True, use_safetensors=True)
pipe.scheduler = LCMScheduler.from_config(pipe.scheduler.config)
pipe.load_lora_weights(L); pipe.fuse_lora()
for s in seeds:
    t = time.time()
    out = pipe(prompt + ", " + STYLE, negative_prompt=neg, image=im, mask_image=mask, strength=float(__import__('os').environ.get('STRENGTH', '0.95')),
               num_inference_steps=10, guidance_scale=2.0, width=im.width, height=im.height,
               generator=torch.Generator().manual_seed(s)).images[0]
    # 마스크 밖은 원본 그대로
    out = Image.composite(out, im, mask)
    out.save(f"{pre}_{s}.png"); print(pre, s, f"{time.time()-t:.0f}s", flush=True)
