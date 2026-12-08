"""무료 공개 모델(SDXL base 1.0 + LCM-LoRA, 둘 다 OpenRAIL++-M: 상업 이용 허용)로
캐릭터 그림을 CPU에서 생성한다. 사용: python gen_sd.py <이름> "<프롬프트>" [시드...]"""
import sys, torch, time
from diffusers import StableDiffusionXLPipeline, LCMScheduler
CACHE = "/tmp/hf"
STYLE = ("cute chibi game character illustration, full body, plain white background, "
         "big head small body, 2d hand-painted anime style, clean line art, soft cel shading, "
         "vibrant colors, mobile game unit art, standing pose")
NEG = "realistic, 3d render, photo, text, watermark, logo, cropped, out of frame, multiple people, background scenery, blurry, deformed hands"
def main():
    global NEG
    name, prompt = sys.argv[1], sys.argv[2]
    if "|" in prompt: prompt, extra = prompt.split("|", 1); NEG = extra + ", " + NEG
    seeds = [int(s) for s in sys.argv[3:]] or [1]
    torch.set_num_threads(4)
    pipe = StableDiffusionXLPipeline.from_pretrained("/tmp/hf/models--stabilityai--stable-diffusion-xl-base-1.0/snapshots/462165984030d82259a11f4367a4eed129e94a7b",
        variant="fp16", torch_dtype=torch.bfloat16, low_cpu_mem_usage=True, cache_dir=CACHE, use_safetensors=True)
    pipe.scheduler = LCMScheduler.from_config(pipe.scheduler.config)
    pipe.load_lora_weights("/tmp/hf/models--latent-consistency--lcm-lora-sdxl/snapshots/a18548dd4956b174ec5b0d78d340c8dae0a129cd")
    pipe.fuse_lora()
    for s in seeds:
        t = time.time()
        img = pipe(prompt + ", " + STYLE, negative_prompt=NEG, num_inference_steps=8,
                   guidance_scale=2.0, width=768, height=1024,
                   generator=torch.Generator().manual_seed(s)).images[0]
        img.save(f"/tmp/ai/{name}_{s}.png"); print(name, s, f"{time.time()-t:.0f}s", flush=True)
if __name__ == "__main__": main()
