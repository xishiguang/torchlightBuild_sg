#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 tlidb.com 抓取每块天赋板的节点树（「Profession Tree」SVG），产出：
  1) src/TorchlightBuild.Core/Data/talents.json 的每块板 `tree` 字段（节点 / 连线 / 核心天赋）
  2) src/TorchlightBuild.App/Assets/Talents/Nodes/*.png —— 节点图标（64px 黑色字形 PNG）
  3) src/TorchlightBuild.App/Assets/Talents/Core/*.png  —— 核心天赋图标（96px 圆形图标 PNG）

用法：
  python tools/fetch_tlidb_talent_trees.py            # 抓取全部（有缓存则复用缓存）
  python tools/fetch_tlidb_talent_trees.py --offline  # 只用 tools/.cache 里已下载的 html / 图标重新解析

数据结构（与 AGENTS.md 7.7 一致）：
  - 每块天赋板详情页内嵌一个 viewBox='32 -100 896 628' 的 SVG：
      * 7 列（刻度 0 / 3 / 6 / 9 / 12 / 15 / 18）× 5 行节点；
      * 节点圆盘 class=talent_type1 / talent_type3 / talent_type4 →
        小型天赋（白，最多 3 点）/ 中型天赋（蓝紫，最多 3 点）/ 传奇中型天赋（金，最多 1 点）；
      * 节点旁 level_up_time 数字 = 该节点可投入的最大点数；
      * 节点所在列决定「本板门槛」requiredPoints = 列刻度（0 / 3 / ... / 18）——
        在本板已投入的天赋点达到该值后该列节点才可加点；
      * 连线只连接「前置小点 / 中点 → 升级后的中点 / 传奇中点」（左列 → 右列），
        每个中型 / 传奇中型天赋有且只有 1 个前置节点（前置节点至少投入 1 点后才能加点）；
      * y < 0 的 3 / 4 个圆形图标为核心天赋：基础板（……之神）分 12 点（3 个）与 24 点（3 个）两组，
        进阶板只有 24 点（4 个）一组；本板已投入天赋点达到门槛后可任选 1 个（可随时切换、不额外消耗天赋点）。
"""
import argparse
import html as html_mod
import io
import json
import math
import os
import re
import subprocess
import time

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CACHE_DIR = os.path.join(ROOT, "tools", ".cache", "talent_trees")
ICON_CACHE_DIR = os.path.join(CACHE_DIR, "icons")
DATA_JSON = os.path.join(ROOT, "src", "TorchlightBuild.Core", "Data", "talents.json")
NODE_ASSET_DIR = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "Talents", "Nodes")
CORE_ASSET_DIR = os.path.join(ROOT, "src", "TorchlightBuild.App", "Assets", "Talents", "Core")

BASE = "https://tlidb.com/cn/"
UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"

EXPECTED_VIEWBOX = "32 -100 896 628"
COLUMN_X = [96, 224, 352, 480, 608, 736, 864]   # 7 列圆心（SVG 坐标），对应刻度 0 / 3 / ... / 18
ROW_Y = [80, 176, 272, 368, 464]                # 5 行圆心（SVG 坐标）
TRACK_LABELS = [0, 3, 6, 9, 12, 15, 18]
NODE_RADIUS = 32
KIND_BY_CLASS = {
    "talent_type1": ("small", "小型天赋", 3),
    "talent_type3": ("medium", "中型天赋", 3),
    "talent_type4": ("legendary", "传奇中型天赋", 1),
}


def fetch(url, cache_name, offline=False, cache_dir=ICON_CACHE_DIR):
    """带磁盘缓存与退避重试的下载；使用 curl（--compressed），失败抛异常。"""
    path = os.path.join(cache_dir, cache_name)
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


def fetch_page(slug, offline=False):
    cache_name = slug + ".html"
    path = os.path.join(CACHE_DIR, cache_name)
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return open(path, "rb").read().decode("utf-8", errors="replace")
    if offline:
        raise RuntimeError("离线模式缺少缓存：" + cache_name)
    data = fetch(BASE + slug, cache_name, offline=offline, cache_dir=CACHE_DIR)
    return data.decode("utf-8", errors="replace")


def clean_text(fragment):
    """把 tlidb 的富文本片段转成纯文本：<br> 换行、去标签、反转义、压缩空行。"""
    text = re.sub(r"</?RichText[^>]*>", "", fragment)
    text = re.sub(r"</div>\s*（神格生效上限", "\n（神格生效上限", text)
    # 核心天赋「博闻强识」（Steel_Vanguard c-24-2）：魔力封印补偿与「允许在主动技能槽位装备贯注技能」分属两段，补换行
    text = text.replace("魔力封印补偿允许在主动技能槽位装备贯注技能", "魔力封印补偿\n允许在主动技能槽位装备贯注技能")
    text = re.sub(r"<br\s*/?>", "\n", text)
    text = re.sub(r"<[^>]+>", "", text)
    text = html_mod.unescape(text)
    lines = [ln.strip() for ln in text.replace("\r", "").split("\n")]
    return "\n".join(ln for ln in lines if ln)


def parse_tooltip(raw_title):
    """
    解析 data-bs-title（HTML 属性值，一次反转义后即富文本）：
    第一段 = 节点本体（名称 + 效果），忽略 div.mt-2 里的「英雄特性-启示预言」附加段。
    返回 (name, description)。
    """
    title = html_mod.unescape(raw_title)
    first = title.split('<div class="mt-2">')[0]
    m = re.match(r'<div class="sp-node-name[^"]*">([^<]+)</div><div class="p-2">(.*)</div>$', first, re.S)
    if not m:
        raise ValueError("无法解析节点提示：" + title[:100])
    name = html_mod.unescape(m.group(1)).strip()
    return name, clean_text(m.group(2))


def node_icon_name(url):
    """节点图标：JL_Atk_64.webp → jl_atk.png"""
    base = url.rsplit("/", 1)[-1].rsplit(".", 1)[0]
    base = re.sub(r"_64$", "", base)
    return re.sub(r"[^a-z0-9]+", "_", base.lower()).strip("_") + ".png"


def core_icon_name(url):
    """核心天赋图标：UI_CoreTalentIcon_taotai_Icon_128.webp → taotai.png"""
    base = url.rsplit("/", 1)[-1].rsplit(".", 1)[0]
    base = re.sub(r"^UI_CoreTalentIcon_", "", base)
    base = re.sub(r"_Icon_128$", "", base)
    return re.sub(r"[^a-z0-9]+", "_", base.lower()).strip("_") + ".png"


def parse_edges(svg, nodes):
    edges = []
    for x1, y1, x2, y2 in re.findall(
        r'<line x1="([^"]+)" y1="([^"]+)" x2="([^"]+)" y2="([^"]+)"\s*/>', svg
    ):
        x1, y1, x2, y2 = map(float, (x1, y1, x2, y2))
        if abs(y1 - 24) < 0.01 and abs(y2 - 24) < 0.01:
            continue  # 顶部刻度横线
        ends = []
        for px, py in ((x1, y1), (x2, y2)):
            dist, idx = min((math.hypot(px - n["cx"], py - n["cy"]), i) for i, n in enumerate(nodes))
            if dist > NODE_RADIUS + 4:
                raise ValueError("连线端点未命中任何节点：(%s, %s) 最近距离 %.1f" % (px, py, dist))
            ends.append(idx)
        a, b = ends
        if a == b:
            raise ValueError("连线两端命中同一节点：(%s, %s)-(%s, %s)" % (x1, y1, x2, y2))
        key = tuple(sorted((a, b)))
        if key not in edges:
            edges.append(key)
    return edges


def parse_tree(slug, page, is_god):
    m = re.search(r"<svg viewBox='([^']+)'[\s\S]*?</svg>", page)
    if not m:
        raise ValueError("%s：页面里找不到天赋树 SVG" % slug)
    if m.group(1) != EXPECTED_VIEWBOX:
        raise ValueError("%s：viewBox 不是 %s，而是 %s" % (slug, EXPECTED_VIEWBOX, m.group(1)))
    svg = m.group(0)

    # ---------- 刻度标签（points 文本）：列圆心 → 刻度值 ----------
    texts = re.findall(r'<text x="([^"]+)" y="([^"]+)"[^>]*class="([^"]+)">([^<]*)</text>', svg)
    labels_by_x = {}
    for x, y, cls, text in texts:
        if cls != "points":
            continue
        if abs(float(x) - round(float(x))) > 0.01 or not text.isdigit():
            raise ValueError("%s：刻度标签异常 %r" % (slug, (x, text)))
        labels_by_x[int(round(float(x)))] = int(text)

    circles = re.findall(r'<circle cx="([^"]+)" cy="([^"]+)" r="([^"]+)" class="([^"]+)"\s*/>', svg)
    lv = [int(round(float(cx))) for cx, cy, r, cls in circles if "level_circle" in cls]
    if lv != COLUMN_X:
        raise ValueError("%s：刻度列圆心异常 %r" % (slug, lv))
    if [labels_by_x.get(x) for x in COLUMN_X] != TRACK_LABELS:
        raise ValueError("%s：刻度数值异常 %r" % (slug, labels_by_x))

    # ---------- 节点圆盘 + 图标 + 最大点数 ----------
    discs = [c for c in circles if "talent_bg" in c[3]]
    images = []
    core_images = []
    for x, y, w, h, href, title, cls in re.findall(
        r'<image x="([^"]+)" y="([^"]+)" width="([^"]+)" height="([^"]+)" xlink:href="([^"]+)"'
        r'[^>]*data-bs-title="([^"]*)"[^>]*class="([^"]*)"', svg):
        item = {
            "cx": float(x) + float(w) / 2.0,
            "cy": float(y) + float(h) / 2.0,
            "href": href,
            "title": title,
            "class": cls,
        }
        if item["cy"] < 0:
            core_images.append(item)
        else:
            images.append(item)

    cost_texts = [(float(x), float(y), text) for x, y, cls, text in texts
                  if cls == "level_up_time" and float(y) > 0]

    nodes = []
    for cx_s, cy_s, r_s, cls in discs:
        cx, cy, radius = float(cx_s), float(cy_s), float(r_s)
        kind_cls = [c for c in cls.split() if c.startswith("talent_type")]
        if len(kind_cls) != 1 or kind_cls[0] not in KIND_BY_CLASS:
            raise ValueError("%s：未知节点类型 %r" % (slug, cls))
        kind, kind_name, fixed_cost = KIND_BY_CLASS[kind_cls[0]]
        if abs(radius - NODE_RADIUS) > 0.01:
            raise ValueError("%s：节点半径异常 %s" % (slug, r_s))
        col = min(range(len(COLUMN_X)), key=lambda i: abs(COLUMN_X[i] - cx))
        row = min(range(len(ROW_Y)), key=lambda i: abs(ROW_Y[i] - cy))
        if abs(COLUMN_X[col] - cx) > 0.01 or abs(ROW_Y[row] - cy) > 0.01:
            raise ValueError("%s：节点不在网格上 (%s, %s)" % (slug, cx, cy))
        img = [i for i in images if abs(i["cx"] - cx) < 0.01 and abs(i["cy"] - cy) < 0.01]
        if len(img) != 1:
            raise ValueError("%s：节点(%s,%s) 找不到唯一图标" % (slug, cx, cy))
        img = img[0]
        cost = [t for t in cost_texts if abs(t[0] - (cx + 22)) < 1.5 and abs(t[1] - (cy + 26)) < 1.5]
        if len(cost) != 1 or not cost[0][2].isdigit():
            raise ValueError("%s：节点(%s,%s) 找不到唯一最大点数" % (slug, cx, cy))
        max_points = int(cost[0][2])
        if max_points != fixed_cost:
            raise ValueError("%s：节点(%s,%s) 最大点数 %d 与类型 %s 不符" % (slug, cx, cy, max_points, kind))
        name, desc = parse_tooltip(img["title"])
        if name != kind_name:
            raise ValueError("%s：节点(%s,%s) 名称 %r 与类型 %s 不符" % (slug, cx, cy, name, kind))
        nodes.append({
            "id": "n-%d-%d" % (col, row),
            "name": name,
            "kind": kind,
            "maxPoints": max_points,
            "column": col,
            "row": row,
            "icon": node_icon_name(img["href"]),
            "iconUrl": img["href"],
            "description": desc,
            "cx": cx,
            "cy": cy,
        })

    # 节点顺序：列优先（先左列后右列，同列按行），与 tlidb 列表一致
    nodes.sort(key=lambda n: (n["column"], n["row"]))
    if len({n["id"] for n in nodes}) != len(nodes):
        raise ValueError("%s：节点坐标重复" % slug)

    edges_idx = parse_edges(svg, nodes)
    node_ids = [n["id"] for n in nodes]
    edges = sorted([sorted((node_ids[a], node_ids[b])) for a, b in edges_idx])

    # 节点门槛 = 所在列刻度（need_points）；每个非小型节点必须且只能有 1 个左列前置
    for n in nodes:
        n["requiredPoints"] = labels_by_x[COLUMN_X[n["column"]]]
    by_id = {n["id"]: n for n in nodes}
    prereq = {}
    for a, b in edges:
        na, nb = by_id[a], by_id[b]
        if na["column"] == nb["column"]:
            raise ValueError("%s：连线连接了同一列 %s-%s" % (slug, a, b))
        left, right = (na, nb) if na["column"] < nb["column"] else (nb, na)
        if right["id"] in prereq:
            raise ValueError("%s：节点 %s 有多个前置" % (slug, right["id"]))
        prereq[right["id"]] = left["id"]
    for n in nodes:
        if n["kind"] == "small" and n["id"] in prereq:
            raise ValueError("%s：小型天赋 %s 不应有前置" % (slug, n["id"]))
        if n["kind"] != "small" and n["id"] not in prereq:
            raise ValueError("%s：%s 节点 %s 没有前置" % (slug, n["name"], n["id"]))
        n["prerequisiteId"] = prereq.get(n["id"])

    # ---------- 核心天赋（y < 0 的 64px 圆形图标）：按门槛文本分组 ----------
    top_labels = sorted(
        (float(x), int(text)) for x, y, cls, text in texts
        if cls == "level_up_time" and float(y) < 0 and text.isdigit())
    if not top_labels:
        raise ValueError("%s：找不到核心天赋门槛标签" % slug)
    core_images.sort(key=lambda i: i["cx"])
    core_nodes = []
    for gi, (label_x, threshold) in enumerate(top_labels):
        group = [i for i in core_images if i["cx"] >= label_x - 0.01 and (
            gi + 1 >= len(top_labels) or i["cx"] < top_labels[gi + 1][0] - 0.01)]
        if not 3 <= len(group) <= 4:
            raise ValueError("%s：%d 点核心天赋应为 3 或 4 个，实际 %d" % (slug, threshold, len(group)))
        for idx, img in enumerate(group):
            name, desc = parse_tooltip(img["title"])
            core_nodes.append({
                "id": "c-%d-%d" % (threshold, idx),
                "name": name,
                "requiredPoints": threshold,
                "order": idx,
                "icon": core_icon_name(img["href"]),
                "iconUrl": img["href"],
                "description": desc,
            })
    if is_god:
        if sorted(c["requiredPoints"] for c in core_nodes) != [12, 12, 12, 24, 24, 24]:
            raise ValueError("%s：基础板核心天赋应为 12×3 + 24×3" % slug)
    elif sorted(c["requiredPoints"] for c in core_nodes) != [24, 24, 24, 24]:
        raise ValueError("%s：进阶板核心天赋应为 24×4" % slug)
    if len({c["id"] for c in core_nodes}) != len(core_nodes):
        raise ValueError("%s：核心天赋 id 重复" % slug)

    # ---------- 与页面下方节点列表交叉校验（名称 / 门槛 / 最大点数） ----------
    list_seg = page[page.find("</svg>"):]
    listed = []
    for m in re.finditer(
        r'<span class="talent-node-name" data-talent-id="\d+">([^<]+)</span>'
        r'(?:<span class="need_points">([^<]*)</span>)?<span class="level_up_time">0/(\d+)</span>', list_seg):
        name = html_mod.unescape(m.group(1)).strip()
        need = int(m.group(2).replace("pts", "")) if m.group(2) else 0
        listed.append((name, need, int(m.group(3))))
    # 列表中部分节点带「01」后缀的额外条目（英雄特性-启示预言的替换版本），因此按去重集合比较
    expected = sorted(set([(c["name"], c["requiredPoints"], 1) for c in core_nodes]
                          + [(n["name"], n["requiredPoints"], n["maxPoints"]) for n in nodes]))
    if sorted(set(listed)) != expected:
        raise ValueError("%s：SVG 与节点列表不一致（列表 %d 条 / 解析 %d 条）" % (slug, len(listed), len(expected)))

    for n in nodes:
        n.pop("cx")
        n.pop("cy")
    if not 20 <= len(nodes) <= 35:
        raise ValueError("%s：节点数异常 %d" % (slug, len(nodes)))

    return {
        "coreTalents": core_nodes,
        "nodes": nodes,
        "edges": edges,
    }


def save_node_icon(raw, out_path, size=64):
    """节点图标：白色字形 → 黑色字形（保留透明度），等比缩放到最长边 size，禁止正方形拉伸。"""
    im = Image.open(io.BytesIO(raw)).convert("RGBA")
    if im.size != (size, size):
        scale = min(size / im.width, size / im.height)
        im = im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)
    _, _, _, a = im.split()
    black = Image.new("L", im.size, 0)
    out = Image.merge("RGBA", (black, black, black, a))
    q = out.quantize(colors=64, method=Image.FASTOCTREE, dither=Image.NONE)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    q.save(out_path, "PNG", optimize=True)


def save_core_icon(raw, out_path, size=96):
    """核心天赋图标：圆形彩色原图，等比缩放到最长边 size，禁止正方形拉伸。"""
    im = Image.open(io.BytesIO(raw)).convert("RGBA")
    if im.size != (size, size):
        scale = min(size / im.width, size / im.height)
        im = im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)
    q = im.quantize(colors=256, method=Image.FASTOCTREE, dither=Image.NONE)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    q.save(out_path, "PNG", optimize=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--offline", action="store_true")
    args = parser.parse_args()

    with open(DATA_JSON, "r", encoding="utf-8") as f:
        payload = json.load(f)

    node_icons = {}
    core_icons = {}
    for board in payload["boards"]:
        page = fetch_page(board["id"], offline=args.offline)
        try:
            tree = parse_tree(board["id"], page, board["isGod"])
        except ValueError as exc:
            raise SystemExit("解析失败：%s" % exc)
        for n in tree["nodes"]:
            url = n.pop("iconUrl")
            node_icons.setdefault(n["icon"], url)
        for c in tree["coreTalents"]:
            url = c.pop("iconUrl")
            core_icons.setdefault(c["icon"], url)
        board["tree"] = tree
        print("%-22s %-6s 节点 %2d / 连线 %2d / 核心天赋 %d" % (
            board["id"], board["name"], len(tree["nodes"]), len(tree["edges"]), len(tree["coreTalents"])))

    payload["treeFetchedAt"] = time.strftime("%Y-%m-%d")
    payload["note"] = ("数据来自 tlidb 编年史天赋页（测试期数据，可能随版本变动）；已排除「新神」「冥王」。"
                       "tree 字段为每块天赋板详情页的天赋树（节点 / 连线 / 核心天赋）。")

    with open(DATA_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(payload, f, ensure_ascii=False, indent=1)
        f.write("\n")

    for name, url in sorted(node_icons.items()):
        raw = fetch(url, "node_" + name.replace(".png", ".webp"), offline=args.offline)
        save_node_icon(raw, os.path.join(NODE_ASSET_DIR, name))
    for name, url in sorted(core_icons.items()):
        raw = fetch(url, "core_" + name.replace(".png", ".webp"), offline=args.offline)
        save_core_icon(raw, os.path.join(CORE_ASSET_DIR, name))

    print("天赋树 30 块 → %s；节点图标 %d 张 → %s；核心天赋图标 %d 张 → %s" % (
        DATA_JSON, len(node_icons), NODE_ASSET_DIR, len(core_icons), CORE_ASSET_DIR))


if __name__ == "__main__":
    main()
