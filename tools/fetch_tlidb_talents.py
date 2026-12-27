#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》天赋板（Profession）数据，产出：
  1) src/TorchlightBuild.Core/Data/talents.json   —— 30 块天赋板（6 块「……之神」基础板 + 24 块进阶板）
  2) src/TorchlightBuild.App/Assets/Talents/*.png —— 天赋板头像（110×110 量化 PNG，WPF 可直接加载）

用法：
  python tools/fetch_tlidb_talents.py            # 抓取全部
  python tools/fetch_tlidb_talents.py --offline  # 不联网，仅用 tools/.cache 里已下载的 html 重新解析

规则摘要（与 AGENTS.md 7.7 一致）：
  - 玩家共有 4 个天赋板槽位；1 号槽位只能选择 6 块「……之神」基础天赋板；
    其余槽位从 24 块进阶天赋板中选择（排除「新神」「冥王」）。
  - 每块「……之神」基础天赋板对应 4 块进阶板（传承 / 侍者），选择界面在这块板下展示这 4 块进阶板的徽记。
"""
import argparse
import html as html_mod
import io
import json
import os
import re
import subprocess
import time

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE_DIR = os.path.join(ROOT, "tools", ".cache")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "talents.json")
ASSET_DIR = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "Talents")

BASE = "https://tlidb.com/cn/"
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"
SOURCE_URL = "https://tlidb.com/cn/Talent"

AVATAR_SIZE = 110
EXCLUDED = ("新神", "冥王")

# 头像文件名前缀 → 主题色键（与 App 端 TalentTheme 调色板对应）
THEME_BY_AVATAR = (
    ("TalentStr", "might"),
    ("TalentAgi", "hunting"),
    ("TalentInt", "knowledge"),
    ("TalentSA", "war"),
    ("TalentAI", "deception"),
    ("TalentSI", "machines"),
)


def fetch(url, cache_name, offline=False):
    """带磁盘缓存与退避重试的下载；使用 curl（--compressed），失败抛异常。"""
    path = os.path.join(CACHE_DIR, cache_name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return open(path, "rb").read()
    if offline:
        raise RuntimeError("离线模式缺少缓存：" + cache_name)
    last = None
    for attempt in range(5):
        r = subprocess.run(
            ["curl", "-sSL", "--compressed", "--max-time", "40", "-A", UA, "-e", BASE,
             "-o", path, "-w", "%{http_code}", url],
            capture_output=True, text=True,
        )
        code = r.stdout.strip()
        if r.returncode == 0 and code == "200" and os.path.exists(path) and os.path.getsize(path) > 0:
            return open(path, "rb").read()
        last = RuntimeError("下载失败 %s -> HTTP %s %s" % (url, code, r.stderr.strip()))
        if os.path.exists(path):
            os.remove(path)
        if code in ("403", "404"):
            break
        time.sleep(2.0 * (attempt + 1))
    raise last


def parse_professions(html):
    """解析 「Profession /32」 卡片列表，返回页面上除新神 / 冥王外的 30 条职业记录。"""
    body = re.sub(r"<script[\s\S]*?</script>", "", html)
    start = body.find('id="Profession"')
    end = body.find('id="核心天赋点"')
    segment = body[start:end] if start >= 0 and end > start else body
    items = []
    for m in re.finditer(
        r'<img src="([^"]+)"[^>]*/>\s*</div><div class="flex-grow-1 mx-2 my-1">'
        r'<a href="([^"]+)">([^<]+)</a><br/?>(?:<RichText>)?([\s\S]*?)</div></div></div>',
        segment,
    ):
        img, slug, name, desc = m.groups()
        text = re.sub(r"</?RichText[^>]*>", "", desc)
        text = re.sub(r"<br\s*/?>", "|", text)
        text = html_mod.unescape(re.sub(r"<[^>]+>", "", text)).strip()
        lines = [ln.strip() for ln in text.split("|") if ln.strip()]
        primary = ""
        tags = []
        flavor = ""
        for ln in lines:
            if ln.startswith("主要属性："):
                primary = ln[len("主要属性："):].strip()
            elif ln.startswith("标签："):
                tags = [t.strip() for t in ln[len("标签："):].split("、") if t.strip()]
            else:
                flavor = ln
        items.append(
            {
                "id": slug,
                "name": html_mod.unescape(name).strip(),
                "avatar": img.rsplit("/", 1)[-1],
                "lines": lines,
                "primaryAttribute": primary,
                "tags": tags,
                "flavor": flavor,
            }
        )
    return items


def theme_for(avatar):
    for prefix, theme in THEME_BY_AVATAR:
        if avatar.startswith(prefix):
            return theme
    raise ValueError("无法识别天赋板主题：" + avatar)


def asset_name(slug):
    return "talent_" + re.sub(r"[^a-z0-9]+", "_", slug.lower()).strip("_") + ".png"


def save_png(webp_bytes, out_path, size):
    im = Image.open(io.BytesIO(webp_bytes)).convert("RGBA")
    if im.size != (size, size):
        # 等比缩放适配最大边长，避免非正方形原图被拉伸
        scale = min(size / im.width, size / im.height)
        im = im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)
    q = im.quantize(colors=256, method=Image.FASTOCTREE, dither=Image.NONE)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    q.save(out_path, "PNG", optimize=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true")
    args = parser.parse_args()

    html = fetch(SOURCE_URL, "talent_list.html", offline=args.offline).decode("utf-8", errors="replace")
    items = parse_professions(html)

    for it in items:
        it["isGod"] = it["name"].endswith("之神")
        it["theme"] = theme_for(it["avatar"])
        if it["isGod"]:
            it["godName"] = it["name"]
            it["relation"] = ""
            it["summary"] = ""
            it["children"] = []
        else:
            first = it["lines"][0] if it["lines"] else ""
            god = next((g for g in items if g["isGod"] and first.startswith(g["name"])), None)
            if god is None:
                raise ValueError("无法确定进阶天赋板归属的「之神」：" + it["name"])
            it["godName"] = god["name"]
            it["godId"] = god["id"]
            it["relation"] = "传承" if "传承" in first else "侍者"
            it["summary"] = first
            god["children"].append(it["id"])

    gods = [it for it in items if it["isGod"]]
    advanced = [it for it in items if not it["isGod"]]
    by_god = {g["id"]: g["name"] for g in gods}

    errors = []
    if len(items) != 30:
        errors.append("天赋板总数应为 30，实际 %d" % len(items))
    if len(gods) != 6:
        errors.append("「……之神」基础天赋板应为 6，实际 %d" % len(gods))
    if len(advanced) != 24:
        errors.append("进阶天赋板应为 24，实际 %d" % len(advanced))
    for name in EXCLUDED:
        if any(it["name"] == name for it in items):
            errors.append("不应包含：" + name)
    for g in gods:
        if len(g["children"]) != 4:
            errors.append("%s 的进阶天赋板应为 4，实际 %d" % (g["name"], len(g["children"])))
    if errors:
        raise SystemExit("；".join(errors))

    boards = []
    for it in items:
        god_id = it["id"] if it["isGod"] else it["godId"]
        board = {
            "id": it["id"],
            "name": it["name"],
            "isGod": it["isGod"],
            "godId": god_id,
            "godName": by_god[god_id],
            "theme": it["theme"],
            "relation": it["relation"],
            "summary": it["summary"],
            "primaryAttribute": it["primaryAttribute"],
            "tags": it["tags"],
            "flavor": it["flavor"],
            "avatar": asset_name(it["id"]),
        }
        if it["isGod"]:
            board["children"] = it["children"]
        boards.append(board)

    payload = {
        "source": SOURCE_URL,
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "note": "数据来自 tlidb 编年史天赋页（测试期数据，可能随版本变动）；已排除「新神」「冥王」。",
        "boards": boards,
    }
    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    with open(DATA_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
        f.write("\n")

    for it in items:
        data = fetch("https://cdn.tlidb.com/UIV2/TalentV2/UI/Textures/Atlas/" + it["avatar"],
                     "talent_avatars/" + it["avatar"], offline=args.offline)
        save_png(data, os.path.join(ASSET_DIR, asset_name(it["id"])), AVATAR_SIZE)

    print("天赋板 %d（之神 %d / 进阶 %d），头像 %d 张 → %s" % (
        len(boards), len(gods), len(advanced), len(items), ASSET_DIR))


if __name__ == "__main__":
    main()
