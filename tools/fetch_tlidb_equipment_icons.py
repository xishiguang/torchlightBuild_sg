#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从编年史图像 CDN 下载装备图标（保留源图尺寸与比例，不拉伸）：

  - 具体装备基底 627 条 / 去重 253 个 → Assets/Equipment/Bases/*.png
  - 传奇装备 338 条 / 去重 314 个 → Assets/Equipment/Legendary/*.png
  - 渴瘾肢体 10 条 / 去重 7 个 → Assets/Equipment/Vorax/*.png

图标 URL 来自 Core/Data 下已抓取的 equipment_bases.json、legendary_equipment.json、
vorax_stitch_legendaries.json 的 iconUrl 字段。源图通常为 112×160 WebP，只做 WebP → PNG
转换，不裁剪 / 不变形；界面使用 Stretch=Uniform 等比缩放（7:10 → 24×34 等）。

用法：
  python tools/fetch_tlidb_equipment_icons.py
  python tools/fetch_tlidb_equipment_icons.py --offline  # 只用 tools/.cache/equipment_icons/ 已有文件

本脚本不自动设置代理；如网络环境需要代理，请先在 shell 中导出 http_proxy / https_proxy。
"""
import argparse
import concurrent.futures
import json
import os
import subprocess
import time
from urllib.parse import urlparse

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_DIR = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data")
APP_ASSETS = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "Equipment")
CACHE_DIR = os.path.join(ROOT, "tools", ".cache", "equipment_icons")
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"
WORKERS = 8

SOURCES = (
    ("equipment_bases.json", "bases", "Bases"),
    ("legendary_equipment.json", "items", "Legendary"),
    ("vorax_stitch_legendaries.json", "limbs", "Vorax"),
)


def icon_file_name(url: str) -> str:
    path = urlparse(url).path
    name = os.path.basename(path)
    if not name:
        return ""
    return os.path.splitext(name)[0] + ".png"


def fetch_icon(folder: str, filename: str, url: str, offline: bool):
    out_dir = os.path.join(APP_ASSETS, folder)
    os.makedirs(out_dir, exist_ok=True)
    out_path = os.path.join(out_dir, filename)
    if os.path.exists(out_path) and os.path.getsize(out_path) > 0:
        return True
    cache_dir = os.path.join(CACHE_DIR, folder)
    os.makedirs(cache_dir, exist_ok=True)
    ext = os.path.splitext(urlparse(url).path)[1] or ".webp"
    cache_path = os.path.join(cache_dir, os.path.splitext(filename)[0] + ext)
    if not (os.path.exists(cache_path) and os.path.getsize(cache_path) > 0):
        if offline:
            return False
        last = None
        for attempt in range(5):
            r = subprocess.run(
                ["curl", "-sSL", "--compressed", "--max-time", "40", "-A", UA, "-o", cache_path, "-w", "%{http_code}", url],
                capture_output=True, text=True,
            )
            code = r.stdout.strip()
            if r.returncode == 0 and code == "200" and os.path.exists(cache_path) and os.path.getsize(cache_path) > 0:
                break
            last = "HTTP %s %s" % (code, r.stderr.strip())
            if os.path.exists(cache_path):
                os.remove(cache_path)
            time.sleep(1.2 * (attempt + 1))
        else:
            raise RuntimeError("下载失败 %s: %s" % (url, last))
    img = Image.open(cache_path)
    img = img.convert("RGBA") if img.mode not in ("RGB", "RGBA") else img
    img.save(out_path, format="PNG", optimize=True)
    return True


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true")
    args = parser.parse_args()
    jobs = {}
    missing_url = 0
    for data_file, key, folder in SOURCES:
        data = json.load(open(os.path.join(DATA_DIR, data_file), encoding="utf-8"))
        for row in data.get(key, []):
            url = row.get("iconUrl", "")
            name = icon_file_name(url)
            if not url or not name:
                missing_url += 1
                continue
            # 同一文件夹下相同文件名对应同一图像（同名同图，已检查数据）
            jobs[(folder, name)] = url

    failed = []
    with concurrent.futures.ThreadPoolExecutor(max_workers=WORKERS) as pool:
        futures = {pool.submit(fetch_icon, folder, name, url, args.offline): (folder, name)
                   for (folder, name), url in jobs.items()}
        for fut in concurrent.futures.as_completed(futures):
            folder, name = futures[fut]
            try:
                if not fut.result():
                    failed.append("%s/%s" % (folder, name))
            except Exception as exc:
                failed.append("%s/%s (%s)" % (folder, name, exc))

    print("equipment icons: %d unique, failed: %d, rows without iconUrl: %d" % (len(jobs), len(failed), missing_url))
    for item in failed[:20]:
        print("  -", item)
    if failed:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
