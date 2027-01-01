#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取《火炬之光：无限》英雄特性数据，产出：
  1) src/TorchlightBuild.Core/Data/heroes.json      —— 英雄 / 特性 / 5 档数值 / 树结构
  2) src/TorchlightBuild.App/Assets/Heroes/*.png     —— 英雄头像（量化 PNG，WPF 可直接加载）
  3) src/TorchlightBuild.App/Assets/Heroes/Traits/*.png —— 特性图标

用法：
  python tools/fetch_tlidb_heroes.py            # 抓取全部
  python tools/fetch_tlidb_heroes.py Anger      # 只抓指定 slug（调试用）
  python tools/fetch_tlidb_heroes.py --offline  # 不联网，仅用 tools/.cache 里已下载的 html 重新解析

规则摘要（与 AGENTS.md 第 9 节一致）：
  - 普通英雄：基础特性（需求等级 1）常驻，45 / 60 / 75 各消耗一个特性点，共 3 点；
    同一需求等级的特性互斥（只能选一个）。
  - 特殊英雄（赛琳娜·与深海共舞、最终之人、众神之伟智）：特性为树状，节点需先点亮前置才能点后续。
"""
import argparse
import html as html_mod
import io
import json
import os
import re
import sys
import time
import subprocess

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE_DIR = os.path.join(ROOT, "tools", ".cache")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "heroes.json")

# 人工维护的特性分类（tlidb 页面本身没有大 / 小特性字段）：
# 创想鬼才（宾 2）同等级拆为大特性组与小特性组，各选 1 个；大 / 小标签写入 traits[].category。
TRAIT_CATEGORY_OVERRIDES = {
    "Creative_Genius": {
        "820011": "major", "820021": "major", "820022": "major", "820031": "major",
        "820041": "minor", "820042": "minor", "820051": "minor", "820052": "minor",
        "820053": "minor", "820061": "minor", "820062": "minor", "820063": "minor",
    },
}

# 人工移除的特性 id（不在当前大 / 小特性清单内，抓取时跳过）：创想鬼才原 75 级「灵光跃迁」820032。
EXCLUDED_TRAITS = {
    "Creative_Genius": {"820032"},
}
ASSET_DIR = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "Heroes")
TRAIT_DIR = os.path.join(ASSET_DIR, "Traits")

BASE = "https://tlidb.com/cn/"
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"

PORTRAIT_SIZE = 192
TRAIT_ICON_SIZE = 112


def fetch(url, cache_name):
    """带磁盘缓存与退避重试的下载；使用 curl（--compressed），失败抛异常。"""
    path = os.path.join(CACHE_DIR, cache_name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return open(path, "rb").read()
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
            break  # 资源不存在 / 被拒绝，重试没有意义
        time.sleep(2.0 * (attempt + 1))
    raise last


def strip_tags(s):
    s = re.sub(r"<br\s*/?>", "\n", s)
    s = re.sub(r"</div>", "\n", s)
    s = re.sub(r"<[^>]+>", "", s)
    s = html_mod.unescape(s)
    lines = [re.sub(r"[ \t\u00a0]+", " ", ln).strip() for ln in s.split("\n")]
    return [ln for ln in lines if ln]


def first_tab(body):
    """只保留页面第一个 tab-pane（英雄特性），避免把技能商店等内容解析进来。"""
    i = body.find('class="tab-content"')
    if i < 0:
        return body
    start = body.find('class="tab-pane', i + 20)
    if start < 0:
        return body[i:]
    end = body.find('class="tab-pane', start + 20)
    return body[i:end] if end > 0 else body[i:]


def save_png(webp_bytes, out_path, size):
    im = Image.open(io.BytesIO(webp_bytes)).convert("RGBA")
    if im.size != (size, size):
        # 保留原图比例，缩放到不超过 size×size 的最大尺寸；禁止强行正方形拉伸
        scale = min(size / im.width, size / im.height)
        im = im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)
    q = im.quantize(colors=256, method=Image.FASTOCTREE, dither=Image.NONE)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    q.save(out_path, "PNG", optimize=True)


def parse_hero_list():
    h = fetch(BASE + "Hero", "list.html").decode("utf-8")
    body = re.sub(r"<script[\s\S]*?</script>", "", h)
    items = []
    for m in re.finditer(
        r'<a href="([^"]+)"><img src="([^"]+)"[^>]*/></a></div><div class="flex-grow-1 mx-2 my-1">'
        r'<a href="[^"]+">([^<]+)</a><hr[^>]*/>([\s\S]*?)</div>',
        body,
    ):
        slug, img, name, desc = m.groups()
        items.append(
            {
                "slug": slug,
                "img": img,
                "name": html_mod.unescape(name).strip(),
                "desc": "".join(strip_tags(desc)),
            }
        )
    return items


TRAIT_RE = re.compile(
    r'<img src="([^"]+)"[^>]*class="ui_skill"[^>]*/></div><div class="flex-grow-1 mx-2 my-1">'
    r'<div class="fw-bold" data-id="(\d+)">([^<]+)</div>需求等级 (\d+)',
)


def parse_detail(slug):
    h = fetch(BASE + slug, slug + ".html").decode("utf-8")
    body = re.sub(r"<script[\s\S]*?</script>", "", h)
    body = re.sub(r"<style[\s\S]*?</style>", "", body)
    tab = first_tab(body)

    # 角色名 / 描述 / 推荐技能
    m = re.search(r'<div class="flex-grow-1 mx-2 my-1"><a href="[^"]+">([^<]+)</a><br>([\s\S]*?)<br>', tab)
    char_link = m.group(1) if m else ""
    desc = "".join(strip_tags(m.group(2))) if m else ""
    skill = ""
    if m:
        tail = tab[m.end() : m.end() + 260]
        sm = re.search(r"</div>\s*</div>|/>([^<]+)</a>", tail)
        # 推荐技能在描述后紧跟的 <a ...><img .../>技能名</a>
    sm = re.search(r'<img[^>]+class="size64[^"]*"[^>]*/>([^<]+)</a>', tab[:6000])
    if sm:
        skill = html_mod.unescape(sm.group(1)).strip()

    tab_title = re.search(r'href="#([^"]+)-英雄特性"', body)
    trait_title = html_mod.unescape(tab_title.group(1)).strip() if tab_title else ""

    # 树结构（仅特殊英雄）
    tree_nodes = {}
    tree_edges = []
    view = None
    vm = re.search(r'<svg class="character-tree"[^>]*viewBox=\'([^\']+)\'', tab)
    if vm:
        view = [float(x) for x in vm.group(1).split()]
        for lm in re.finditer(r'<line x1="([\d.]+)" y1="([\d.]+)" x2="([\d.]+)" y2="([\d.]+)" data-id="c(\d+)-(\d+)"/>', tab):
            tree_edges.append([lm.group(5), lm.group(6)])
        # 圆与图标依次出现：circle(cx,cy,r) 紧跟 image(data-node-id)
        for cm in re.finditer(
            r'<circle cx="([\d.]+)" cy="([\d.]+)" r="([\d.]+)"[^>]*/><image data-node-id="(\d+)"', tab
        ):
            cx, cy, r, nid = cm.groups()
            tree_nodes[nid] = {"x": float(cx), "y": float(cy), "r": float(r)}

    is_tree = view is not None

    traits = []
    blocks = list(TRAIT_RE.finditer(tab))
    for idx, bm in enumerate(blocks):
        icon_url, tid, tname, req = bm.groups()
        end = blocks[idx + 1].start() if idx + 1 < len(blocks) else len(tab)
        chunk = tab[bm.end() : end]
        tiers = []
        for tm in re.finditer(
            r'<div data-tier-content="(\d+)"><div class="tierLevel[^"]*">等级 \d+</div>([\s\S]*?)(?=<div data-tier-content="\d+">|$)',
            chunk,
        ):
            level = int(tm.group(1))
            inner = tm.group(2)
            lines = []
            for dm in re.finditer(r'<div data-src="(affix|server_affix)">([\s\S]*?)</div>(?=<div data-src=|</div>\s*</div>|$)', inner):
                src, frag = dm.groups()
                frag_lines = strip_tags(frag)
                if src == "server_affix":
                    frag_lines = ["〔仅服务端〕" + ln for ln in frag_lines]
                lines.extend(frag_lines)
            tiers.append({"level": level, "lines": lines})
        tiers.sort(key=lambda t: t["level"])
        icon_name = tid + ".png"
        node = tree_nodes.get(tid)
        traits.append(
            {
                "id": tid,
                "name": html_mod.unescape(tname).strip(),
                "requiredLevel": int(req),
                "icon": icon_name,
                "iconUrl": icon_url,
                "x": node["x"] if node else None,
                "y": node["y"] if node else None,
                "r": node["r"] if node else None,
                "tiers": tiers,
            }
        )

    return {
        "id": slug,
        "traitTitle": trait_title,
        "charLink": char_link,
        "description": desc,
        "recommendedSkill": skill,
        "isTree": is_tree,
        "treeViewBox": view,
        "treeEdges": tree_edges,
        "traits": traits,
    }



def try_fetch(url, cache_name):
    try:
        return fetch(url, cache_name)
    except Exception:
        return None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("slugs", nargs="*")
    ap.add_argument("--offline", action="store_true", help="只用缓存，不发起新请求")
    ap.add_argument("--no-images", action="store_true")
    args = ap.parse_args()

    global fetch
    real_fetch = fetch
    if args.offline:
        def fetch(url, cache_name):
            path = os.path.join(CACHE_DIR, cache_name)
            if not os.path.exists(path):
                raise RuntimeError("离线模式缺少缓存: " + cache_name)
            return open(path, "rb").read()
    else:
        fetch = real_fetch

    listed = parse_hero_list()
    print("英雄列表:", len(listed))
    if args.slugs:
        listed = [x for x in listed if x["slug"] in args.slugs]

    heroes = []
    for i, item in enumerate(listed):
        slug = item["slug"]
        d = parse_detail(slug)
        name = item["name"].replace("|", " ").strip()
        # displayName 形如 "狂人 雷恩|怒火" → 拆成 角色名 + 特性名
        if "|" in item["name"]:
            char_name, trait_name = item["name"].split("|", 1)
        else:
            char_name, trait_name = name, d["traitTitle"]
        # 图标下载：头像可能被站方 CDN 拒绝（403/404），此时退回用基础特性图标作大头像
        base_trait = next((t for t in d["traits"] if t["requiredLevel"] == 1), d["traits"][0] if d["traits"] else None)
        portrait_file = None
        portrait_url = item["img"]
        if not args.no_images:
            data = try_fetch(item["img"], "img/" + item["img"].rsplit("/", 1)[-1])
            if data is not None:
                save_png(data, os.path.join(ASSET_DIR, slug.lower() + ".png"), PORTRAIT_SIZE)
                portrait_file = slug.lower() + ".png"
            elif base_trait is not None:
                print("    ! 头像不可用，改用基础特性图标:", item["img"])
                data = try_fetch(base_trait["iconUrl"], "img/" + base_trait["iconUrl"].rsplit("/", 1)[-1])
                if data is not None:
                    save_png(data, os.path.join(ASSET_DIR, slug.lower() + ".png"), PORTRAIT_SIZE * 2)
                    portrait_file = slug.lower() + ".png"
                    portrait_url = base_trait["iconUrl"]
        else:
            portrait_file = slug.lower() + ".png"

        hero = {
            "id": slug,
            "name": char_name.strip(),
            "traitName": trait_name.strip(),
            "description": item["desc"] or d["description"],
            "recommendedSkill": d["recommendedSkill"],
            "portrait": portrait_file,
            "portraitUrl": portrait_url,
            "isTree": d["isTree"],
            "treeViewBox": d["treeViewBox"],
            "treeEdges": d["treeEdges"],
            "traits": [],
        }
        excluded_traits = EXCLUDED_TRAITS.get(slug, set())
        category_overrides = TRAIT_CATEGORY_OVERRIDES.get(slug, {})
        for t in d["traits"]:
            if t["id"] in excluded_traits:
                print("    - 跳过已移除特性:", t["id"], t["name"])
                continue
            if not args.no_images:
                icon_file = t["id"] + ".png"
                data = try_fetch(t["iconUrl"], "img/" + t["iconUrl"].rsplit("/", 1)[-1])
                if data is None:
                    print("    ! 特性图标不可用:", t["iconUrl"])
                    icon_file = None
                else:
                    save_png(data, os.path.join(TRAIT_DIR, icon_file), TRAIT_ICON_SIZE)
            else:
                icon_file = t["id"] + ".png"
            trait_entry = {
                "id": t["id"], "name": t["name"], "requiredLevel": t["requiredLevel"],
                "icon": icon_file, "x": t["x"], "y": t["y"], "r": t["r"], "tiers": t["tiers"],
            }
            if t["id"] in category_overrides:
                trait_entry["category"] = category_overrides[t["id"]]
            hero["traits"].append(trait_entry)
            if not args.no_images:
                time.sleep(0.12)
        heroes.append(hero)

        print(f"  [{i+1}/{len(listed)}] {slug}: {char_name.strip()} | {trait_name.strip()} traits={len(d['traits'])} tree={d['isTree']}")
        if not args.slugs:
            time.sleep(0.25)

    if args.slugs:
        print("调试模式不写 heroes.json")
        return

    os.makedirs(os.path.dirname(DATA_JSON), exist_ok=True)
    payload = {
        "source": "https://tlidb.com/cn/Hero",
        "note": "数据由 tools/fetch_tlidb_heroes.py 抓取自 tlidb.com；站方注明为测试期数据，可能随版本变动。",
        "fetchedAt": time.strftime("%Y-%m-%d"),
        "heroes": heroes,
    }
    with open(DATA_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
    print("written:", DATA_JSON, os.path.getsize(DATA_JSON) // 1024, "KB")


if __name__ == "__main__":
    main()
