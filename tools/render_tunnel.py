"""Render profiles/dashboard/src/tunnel.html into the two loops the dashboard plays.

tunnel_slow: aligning. tunnel_fast: travelling, three times the pace. Both loop without a seam.
Needs: pip install playwright imageio-ffmpeg, and Google Chrome.
Run:   python tools/render_tunnel.py
"""
import pathlib
import subprocess

import imageio_ffmpeg
from playwright.sync_api import sync_playwright

ROOT = pathlib.Path(__file__).resolve().parent.parent
SRC = ROOT / "profiles" / "dashboard" / "src" / "tunnel.html"
OUT = ROOT / "profiles" / "dashboard" / "Videos"
FPS, CYCLE_MS = 30, 30000
LOOPS = {"tunnel_slow": 1, "tunnel_fast": 3}  # tunnel milliseconds shown per video millisecond

# Draw on demand instead of on the screen's clock, so every frame lands on an exact time.
INIT = """(() => { const q = [];
  window.requestAnimationFrame = cb => { q.push(cb); return q.length; };
  window.__tick = t => q.splice(0).forEach(cb => cb(t));
  window.addEventListener('DOMContentLoaded', () => { document.body.style.background = '#05080C'; }); })();"""


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    with sync_playwright() as p:
        browser = p.chromium.launch(channel="chrome", headless=True)
        for name, pace in LOOPS.items():
            page = browser.new_page(viewport={"width": 1280, "height": 720})
            page.add_init_script(INIT)
            page.goto(SRC.as_uri())
            base = [ffmpeg, "-y", "-loglevel", "error", "-f", "image2pipe", "-framerate", str(FPS),
                    "-c:v", "mjpeg", "-i", "-", "-vf", "scale=960:540:flags=lanczos", "-pix_fmt", "yuv420p"]
            webm = subprocess.Popen(base + ["-c:v", "libvpx-vp9", "-b:v", "0", "-crf", "42", "-row-mt", "1",
                                            str(OUT / f"{name}.webm")], stdin=subprocess.PIPE)
            mp4 = subprocess.Popen(base + ["-c:v", "libx264", "-crf", "30", "-preset", "slow", "-movflags",
                                           "+faststart", str(OUT / f"{name}.mp4")], stdin=subprocess.PIPE)
            for i in range(CYCLE_MS * FPS // 1000 // pace):
                page.evaluate("t => window.__tick(t)", i * 1000.0 * pace / FPS)
                shot = page.screenshot(type="jpeg", quality=95)
                webm.stdin.write(shot)
                mp4.stdin.write(shot)
            for proc in (webm, mp4):
                proc.stdin.close()
                if proc.wait():
                    raise SystemExit("ffmpeg failed")
            page.close()
            print(name, *[f"{f.suffix} {f.stat().st_size // 1024} KB" for f in OUT.glob(name + ".*")])
        browser.close()


if __name__ == "__main__":
    main()
