#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 下载技能图标（skills.json 里的 iconUrl），产出：
  src/TorchlightBuild.App/Assets/Skills/*.png —— 64×64 量化 PNG（WPF 可直接加载）

图标文件名 = iconUrl 最后一段的文件名（扩展名改为 .png），与 App 端
`Skill.IconFileName` 一一对应。当前 695 个去重后的图标，缓存位于 tools/.cache/skill_icons/。

用法：
  python tools/fetch_tlidb_skill_icons.py
"""
import concurrent.futures
import io
import json
import os
import subprocess
import time

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE_DIR = os.path.join(ROOT, "tools", ".cache", "skill_icons")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "skills.json")
ASSET_DIR = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "Skills")

BASE = "https://tlidb.com/cn/"
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"
SIZE = 64
WORKERS = 8


def download(url, cache_path):
    """带磁盘缓存与退避重试的下载；返回字节。"""
    if os.path.exists(cache_path) and os.path.getsize(cache_path) > 0:
        return open(cache_path, "rb").read()
    os.makedirs(os.path.dirname(cache_path), exist_ok=True)
    last = None
    for attempt in range(5):
        r = subprocess.run(
            ["curl", "-sSL", "--compressed", "--max-time", "40", "-A", UA, "-e", BASE,
             "-o", cache_path, "-w", "%{http_code}", url],
            capture_output=True, text=True,
        )
        code = r.stdout.strip()
        if r.returncode == 0 and code == "200" and os.path.exists(cache_path) and os.path.getsize(cache_path) > 0:
            return open(cache_path, "rb").read()
        last = RuntimeError("下载失败 %s -> HTTP %s %s" % (url, code, r.stderr.strip()))
        if os.path.exists(cache_path):
            os.remove(cache_path)
        if code in ("403", "404"):
            break
        time.sleep(2.0 * (attempt + 1))
    raise last


def save_png(data, out_path):
    im = Image.open(io.BytesIO(data)).convert("RGBA")
    if im.size != (SIZE, SIZE):
        # 等比缩放适配最大边长，禁止把非正方形原图强制挤成正方形
        scale = min(SIZE / im.width, SIZE / im.height)
        im = im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)
    q = im.quantize(colors=256, method=Image.FASTOCTREE, dither=Image.NONE)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    q.save(out_path, "PNG", optimize=True)


def main():
    data = json.load(open(DATA_JSON, encoding="utf-8"))
    icons = {}
    for key in ("active", "support", "passive"):
        for skill in data[key]:
            url = skill.get("iconUrl") or ""
            if not url:
                continue
            webp_name = url.rsplit("/", 1)[-1]
            icons[webp_name] = url

    def work(item):
        webp_name, url = item
        png_name = os.path.splitext(webp_name)[0] + ".png"
        out_path = os.path.join(ASSET_DIR, png_name)
        if os.path.exists(out_path) and os.path.getsize(out_path) > 0:
            return png_name, "cached"
        try:
            raw = download(url, os.path.join(CACHE_DIR, webp_name))
        except Exception as exc:  # 个别图标在 CDN 上 403（缺失），跳过，界面降级为文字占位
            return png_name, "missing: %s" % exc
        save_png(raw, out_path)
        return png_name, "ok"

    os.makedirs(ASSET_DIR, exist_ok=True)
    started = time.time()
    with concurrent.futures.ThreadPoolExecutor(max_workers=WORKERS) as pool:
        results = list(pool.map(work, sorted(icons.items())))
    failed = [r for r in results if r[1] not in ("ok", "cached")]
    print("icons:", len(results), "in %.1fs" % (time.time() - started), "failed:", len(failed))
    for name, reason in failed:
        print("  -", name, reason)
    total = sum(os.path.getsize(os.path.join(ASSET_DIR, name)) for name, _ in results
                if os.path.exists(os.path.join(ASSET_DIR, name)))
    print("total png bytes:", total, "files:", len(os.listdir(ASSET_DIR)))


if __name__ == "__main__":
    main()
