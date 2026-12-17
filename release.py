#!/usr/bin/env python3
r"""AyakaLauncher 发布打包脚本（release.ps1 的 Python 版，功能与参数对齐）。

默认产出：
  release/AyakaLauncher_<配置>_<平台>.exe   —— 可执行文件（命名与 Release 附件对齐）
  release/runtime.zip                       —— 内嵌运行时（含全部 Overleaf 镜像变体
                                              与 git-bridge / mongo-8.0 / redis-7；
                                              可用 --images 精选变体控制体积；主镜像
                                              超过 GitHub 普通仓库 100MB 单文件限制，
                                              故不入库）
Release 不再附带运行时包；对外分发统一使用网盘提供的 runtime.7z，
本机生成的 release/runtime.zip 仅供整合包与离线分发，不上传到 Release。

可选产出（--with-bundle）：
  release/AyakaLauncher_<版本>_<配置>_<平台>.zip —— exe + runtime 的整合包

--images 镜像变体白名单（runtime.zip 与整合包均生效）：
  逗号分隔的 Overleaf 变体：2026 / hs / 2025 / 2024 / 2023 / 2022，或 all（默认，全部打包）。
  其中 2026 即启动器里的「完整版」（sharelatex-server-pro-tex2026.tar.gz，
  TeX Live 2026 主镜像，镜像 tag 仍为 sharelatex/sharelatex:server-pro）。
  变体 tar.gz 与其 .sha256 伴生成对打包或成对跳过；mongo/redis/git-bridge 等
  基础镜像始终打包。选中的变体包缺失时直接报错（避免产出残缺运行时）。

镜像变体校验（0.3 前置检查）：
  runtime/images/images-manifest.json 在时，逐一校验清单声明的镜像包
  （多变体主镜像：完整版 sharelatex-server-pro-tex2026 /
    高中版 sharelatex-server-pro-hs / 年度变体 sharelatex-server-pro-tex2025 /
    sharelatex-server-pro-tex2024 / sharelatex-server-pro-tex2023 /
    sharelatex-server-pro-tex2022）
  与 .sha256 伴生文件一致，防止产出残缺或被篡改的运行时包。
  清单声明但本地缺失的镜像包仅告警（可能已归档或经网盘分发）；
  --images 选中的变体缺失时仍直接报错。

轻量协作客户端安装包（US9，两种实现）：
  PowerShell 版：release/AyakaCollabLite_<版本>_<平台>.zip（≤ 50MB）+ .sha256
  Rust 版：      release/AyakaCollabLite-Rust_<版本>_<平台>.zip + .sha256
  已存在则校验哈希后纳入产物清单；--with-collab-lite / --with-rust-collab-lite
  时先分别经 tools/collab-lite/build-collab-lite.ps1 / tools/collab-lite-rs/package.ps1
  自动构建（首次需联网下载 EasyTier 组件）。两个开关在本地打包与 --upload 发布
  模式下均生效：--upload 时按 --platform 列表逐平台自动打包并随 Release 附带。

本机运行目录：dist\ 存在时（本机日常运行布局），发布后自动同步新 exe 到 dist\AyakaLauncher.exe；
exe 被占用（启动器正在运行）时只告警不失败。

输出行为：dotnet publish 仅在失败时输出 MSBuild 日志，成功时保持安静；
打包 runtime.zip / 整合包时显示字节级进度条。

目标平台默认 auto：自动探测本机处理器架构（x86_64/AMD64 → x64，
ARM64/AArch64 → arm64），显式指定 --platform x64/arm64 可覆盖；
runtime.zip 与 CPU 架构无关，任意目标平台均会产出（通用运行时包）。

用法：python release.py [--configuration Release] [--platform auto] [--with-bundle]
                        [--images 2026,hs,2025,2024,2023,2022|all]
                        [--with-collab-lite] [--with-rust-collab-lite]
      python release.py --bump [--version X.Y.Z] [--code N]     # 版本号同步升级
      python release.py --upload [--platform x64[,arm64]] [--tag vX.Y.Z]
                               [--with-collab-lite] [--with-rust-collab-lite]
                               [--release-title 标题] [--notes-file 文件] [--prerelease]
                                                                 # 构建并上传 GitHub Release
"""

from __future__ import annotations

import argparse
import ctypes
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import time
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
ARTIFACT = ROOT / "artifact"
RELEASE_DIR = ROOT / "release"
RUNTIME_DIR = ROOT / "runtime"
RUNTIME_IMAGES = RUNTIME_DIR / "images"
IMAGES_MANIFEST = RUNTIME_IMAGES / "images-manifest.json"
COLLAB_LITE_BUILD = ROOT / "tools" / "collab-lite" / "build-collab-lite.ps1"
RUST_COLLAB_LITE_BUILD = ROOT / "tools" / "collab-lite-rs" / "package.ps1"
# 2026 主镜像 tar.gz 已更名（sharelatex-server-pro → sharelatex-server-pro-tex2026，
# 与 2025/2024 命名对齐）；git-bridge.tar.gz 为 Git-Bridge / MCP / 三方同步的
# 必选镜像（启用对应功能时容器必需）
REQUIRED_IMAGES = ["sharelatex-server-pro-tex2026.tar.gz", "git-bridge.tar.gz", "mongo-8.0.tar.gz", "redis-7.tar.gz"]
# Overleaf 镜像变体注册表（--images 白名单的合法取值）。
# 与 PCL.Core/Ayakaleaf/AyakaleafService.cs 的 OverleafVariants 保持同步；
# 注意 id 映射：release 侧 "2026" 对应启动器注册表里的 "full"（同一 tarball，
# release 侧按年份命名）；hs/2025/2024/2023/2022 与启动器 id 一致。
# 变体 tar.gz 与其 .sha256 伴生在打包过滤时成对取舍。
OVERLEAF_VARIANT_TARBALLS = {
    "2026": "sharelatex-server-pro-tex2026.tar.gz",
    "hs": "sharelatex-server-pro-hs.tar.gz",
    "2025": "sharelatex-server-pro-tex2025.tar.gz",
    "2024": "sharelatex-server-pro-tex2024.tar.gz",
    "2023": "sharelatex-server-pro-tex2023.tar.gz",
    "2022": "sharelatex-server-pro-tex2022.tar.gz",
}
# tar.gz 等已压缩数据用最低压缩级（对已 gzip 内容再压缩几乎无收益，可大幅提速），
# 其余文件用常规压缩级；与 PS 版 Fastest/Optimal 分级一致
FASTEST_SUFFIX = re.compile(r"\.(gz|tgz|zip|7z|rar|png|jpe?g|webp|mp4|vhdx)$", re.IGNORECASE)

PROGRESS_INTERVAL = 0.25  # 进度刷新间隔（秒），与 PS 版一致
BAR_WIDTH = 26            # 进度条宽度（pip 风格字符条）
ANSI_RE = re.compile(r"\x1b\[[0-9;]*m")


def fail(message: str):
    raise SystemExit(message)


USE_COLOR = False  # 真·控制台（tty）时启用 pip 风格彩色进度条


def setup_stdio() -> None:
    """重定向（Git Bash / CI 管道）时输出按 UTF-8，避免中文乱码；交互式 conhost 无需处理。"""
    global USE_COLOR
    for stream in (sys.stdout, sys.stderr):
        if not stream.isatty():
            try:
                stream.reconfigure(encoding="utf-8", errors="replace")
            except Exception:
                pass
    USE_COLOR = sys.stdout.isatty()
    if USE_COLOR and os.name == "nt":
        # 老 conhost 需要显式开启 VT 转义序列；Windows Terminal 原生支持
        try:
            k32 = ctypes.windll.kernel32
            handle = k32.GetStdHandle(-11)
            mode = ctypes.c_uint32()
            if k32.GetConsoleMode(handle, ctypes.byref(mode)):
                k32.SetConsoleMode(handle, mode.value | 0x0004)
        except Exception:
            pass


def _c(code: str, text: str) -> str:
    return f"\x1b[{code}m{text}\x1b[0m" if USE_COLOR else text


def _fmt_eta(seconds: float) -> str:
    seconds = max(0, int(seconds))
    return f"{seconds // 3600}:{seconds % 3600 // 60:02d}:{seconds % 60:02d}"


def _render_bar(frac: float) -> str:
    """pip 风格字符条：绿色实心 ━ + 右边界 ╸ + 暗色剩余 ━。"""
    filled = frac * BAR_WIDTH
    full = int(filled)
    boundary = "╸" if full < BAR_WIDTH and filled - full > 0.02 else ""
    rest = BAR_WIDTH - full - len(boundary)
    return _c("32", "━" * full + boundary) + _c("90", "━" * rest)


# 进度状态：速率用指数滑动平均，平滑抖动（与 pip 的观感一致）
_progress = {"last_time": 0.0, "last_bytes": 0, "speed": 0.0}


def print_progress(activity: str, entry: str, done: int, total: int) -> None:
    now = time.monotonic()
    if _progress["last_time"] and now > _progress["last_time"]:
        instant = (done - _progress["last_bytes"]) / (now - _progress["last_time"])
        _progress["speed"] = instant if _progress["speed"] == 0 else _progress["speed"] * 0.7 + instant * 0.3
    _progress["last_time"] = now
    _progress["last_bytes"] = done

    speed = _progress["speed"]
    frac = min(1.0, done / total)
    size_text = f"{done / 1048576:.1f}/{total / 1048576:.1f} MB"

    if USE_COLOR:
        parts = [_c("97", activity), _render_bar(frac), _c("1", size_text)]
        if speed > 0:
            parts.append(_c("36", f"{speed / 1048576:.1f} MB/s"))
            parts.append(_c("95", "eta " + _fmt_eta((total - done) / speed)))
        line = "\r" + " ".join(parts)
    else:
        pct = min(100, int(100.0 * frac))
        line = f"\r{activity}　{entry}　{size_text}（{pct}%）"

    visible_len = len(ANSI_RE.sub("", line))
    line += " " * max(0, print_progress.last_len - visible_len)
    sys.stdout.write(line)
    sys.stdout.flush()
    print_progress.last_len = visible_len


print_progress.last_len = 0


def get_file_version(path: Path) -> str:
    """读 exe 的 FileVersion（如 1.2.3.0 → 1.2.3），与 PS 的 VersionInfo.FileVersion 行为一致。"""
    version_dll = ctypes.WinDLL("version")
    version_dll.GetFileVersionInfoSizeW.argtypes = [ctypes.c_wchar_p, ctypes.c_void_p]
    version_dll.GetFileVersionInfoSizeW.restype = ctypes.c_uint32
    version_dll.GetFileVersionInfoW.argtypes = [
        ctypes.c_wchar_p, ctypes.c_uint32, ctypes.c_uint32, ctypes.c_void_p]
    version_dll.GetFileVersionInfoW.restype = ctypes.c_int
    version_dll.VerQueryValueW.argtypes = [
        ctypes.c_void_p, ctypes.c_wchar_p, ctypes.POINTER(ctypes.c_void_p), ctypes.POINTER(ctypes.c_uint32)]
    version_dll.VerQueryValueW.restype = ctypes.c_int

    size = version_dll.GetFileVersionInfoSizeW(str(path), None)
    if not size:
        fail(f"读取版本信息失败：{path}")
    data = ctypes.create_string_buffer(size)
    if not version_dll.GetFileVersionInfoW(str(path), 0, size, data):
        fail(f"读取版本信息失败：{path}")
    value = ctypes.c_void_p()
    value_len = ctypes.c_uint32()
    if not version_dll.VerQueryValueW(data, "\\", ctypes.byref(value), ctypes.byref(value_len)) or not value_len.value:
        fail(f"读取版本信息失败：{path}")
    # VS_FIXEDFILEINFO：dwFileVersionMS 在偏移 8（高 16 位.低 16 位），dwFileVersionLS 在偏移 12
    fixed = ctypes.string_at(value.value, 16)
    ms = int.from_bytes(fixed[8:12], "little")
    ls = int.from_bytes(fixed[12:16], "little")
    full = f"{ms >> 16}.{ms & 0xFFFF}.{ls >> 16}.{ls & 0xFFFF}"
    return re.sub(r"\.0$", "", full)


def detect_platform() -> tuple[str, str]:
    """探测本机处理器架构，返回 (目标平台, 原始架构名)。

    x86_64 / AMD64 → x64；ARM64 / AArch64 → arm64；32 位 x86 直接报错
    （WSL 3.0 要求 64 位 Windows）。PROCESSOR_ARCHITEW6432 优先——
    WOW64 下它才是 OS 真实架构（x64 进程跑在 ARM64 Windows 模拟层下时同样适用）。
    """
    raw = (os.environ.get("PROCESSOR_ARCHITEW6432")
           or os.environ.get("PROCESSOR_ARCHITECTURE") or "").strip()
    arch = raw.upper()
    if arch in ("AMD64", "X86_64", "X64"):
        return "x64", raw
    if arch in ("ARM64", "AARCH64"):
        return "arm64", raw
    if arch == "X86":
        fail("检测到 32 位 x86 系统；AyakaLauncher 需要 64 位 Windows（x64 / ARM64）。")
    fail(f"无法识别本机处理器架构：{raw or '未知'}；请用 --platform 显式指定 x64 或 arm64。")


def publish(configuration: str, platform: str) -> None:
    """dotnet publish（成功时安静，失败时输出 MSBuild 日志）。"""
    print(f"发布 {configuration}/{platform} …")
    ARTIFACT.mkdir(parents=True, exist_ok=True)
    result = subprocess.run(
        [
            "dotnet", "publish",
            str(ROOT / "Plain Craft Launcher 2" / "Plain Craft Launcher 2.csproj"),
            f"-p:Configuration={configuration}",
            f"-p:Platform={platform}",
            "-p:DeleteExistingFiles=true",
            "-o", str(ARTIFACT),
            "--no-self-contained", "--nologo", "-v", "q", "-clp:ErrorsOnly",
        ],
        capture_output=True, text=True, encoding="utf-8", errors="replace",
    )
    if result.returncode != 0:
        print(result.stdout, end="")
        if result.stderr:
            print(result.stderr, end="")
        fail(f"dotnet publish 失败（{result.returncode}）")


def resolve_image_variants(spec: str | None) -> set[str] | None:
    """解析 --images 白名单：None/空/"all" → 全部（返回 None）；否则校验并返回变体 id 集。

    未知变体 id、或选中变体的 tar.gz 缺失时直接报错（避免产出残缺运行时包）。
    """
    if spec is None or spec.strip().lower() in ("", "all"):
        return None
    ids = {s.strip().lower() for s in spec.split(",") if s.strip()}
    unknown = ids - set(OVERLEAF_VARIANT_TARBALLS)
    if unknown:
        fail(f"--images 含未知变体：{', '.join(sorted(unknown))}；"
             f"可选值：{', '.join(OVERLEAF_VARIANT_TARBALLS)} 或 all")
    missing = [OVERLEAF_VARIANT_TARBALLS[i] for i in sorted(ids)
               if not (RUNTIME_IMAGES / OVERLEAF_VARIANT_TARBALLS[i]).exists()]
    if missing:
        fail("--images 选中变体的镜像包缺失：" + "; ".join(missing) +
             "。请先经 tools/runtime/build-images.py 导出，或调整 --images。")
    return ids


def runtime_entries(selected_variants: set[str] | None = None) -> list[tuple[Path, str]]:
    """runtime 目录文件 → (源路径, zip 内条目名)（前缀 runtime/，与 PS 版一致）。

    selected_variants 为 None → 打包全部（现状）。否则 Overleaf 变体镜像按
    白名单过滤：变体 tar.gz 与其 .sha256 伴生成对打包或成对跳过，其余文件
    （mongo/redis/git-bridge、images-manifest.json 等）不受影响。
    """
    variant_tarballs = set(OVERLEAF_VARIANT_TARBALLS.values())
    include_tarballs = None
    if selected_variants is not None:
        include_tarballs = {OVERLEAF_VARIANT_TARBALLS[v] for v in selected_variants}
    entries: list[tuple[Path, str]] = []
    skipped: list[str] = []
    for path in sorted(RUNTIME_DIR.rglob("*")):
        if not path.is_file():
            continue
        name = path.name
        if include_tarballs is not None:
            lowered = name.lower()
            if lowered in variant_tarballs and lowered not in include_tarballs:
                skipped.append(path.relative_to(RUNTIME_DIR).as_posix())
                continue
            if lowered.endswith(".sha256"):
                tarball = lowered[:-len(".sha256")] + ".tar.gz"
                if tarball in variant_tarballs and tarball not in include_tarballs:
                    skipped.append(path.relative_to(RUNTIME_DIR).as_posix())
                    continue
        rel = path.relative_to(RUNTIME_DIR).as_posix()
        entries.append((path, "runtime/" + rel))
    if skipped:
        print("按 --images 白名单过滤，跳过镜像包：")
        for s in skipped:
            print(f"  - {s}")
    return entries


def sha256_of(path: Path) -> str:
    """计算文件 SHA256（分块流式，轻量端安装包等小产物用）。"""
    digest = hashlib.sha256()
    with open(path, "rb") as f:
        while chunk := f.read(4 * 1024 * 1024):
            digest.update(chunk)
    return digest.hexdigest()


def validate_images_manifest() -> None:
    """0.3 镜像变体清单校验（多变体主镜像产物：完整版 server-pro /
    高中版 server-pro-hs / 年度变体 server-pro-2025、server-pro-2024、
    server-pro-2023、server-pro-2022）。

    清单存在 → 逐条核对：tar.gz 存在时校验 .sha256 伴生一致（防残缺/防篡改，
    不一致即失败）；tar.gz 缺失时仅告警跳过（镜像可能已归档或经网盘分发，
    打包子集由 --images 决定，选中变体缺失由 resolve_image_variants 报错兜底）。
    清单缺失 → 旧版 runtime 布局，仅告警不阻断。
    """
    if not IMAGES_MANIFEST.exists():
        print("警告：未找到 runtime\\images\\images-manifest.json（旧版 runtime 布局），跳过镜像清单校验。")
        return
    manifest = json.loads(IMAGES_MANIFEST.read_text(encoding="utf-8"))
    checked = 0
    missing = []
    for name, entry in manifest.items():
        tar_path = RUNTIME_IMAGES / name
        if not tar_path.exists():
            missing.append(name)
            continue
        # 边车命名与 AyakaleafService.VerifyTarballChecksum 一致：".tar.gz" → ".sha256"
        # （刻意不含 ".tar"，避免被部署流程的 *.tar* 通配误加载）
        sidecar_name = name[:-len(".tar.gz")] + ".sha256" if name.lower().endswith(".tar.gz") else name + ".sha256"
        sidecar = RUNTIME_IMAGES / sidecar_name
        if not sidecar.exists():
            fail(f"缺少镜像哈希伴生文件：{sidecar}。请经 tools/runtime/build-images.py 重新导出镜像。")
        sidecar_hash = sidecar.read_text(encoding="utf-8").strip().split(" ")[0]
        if sidecar_hash != entry["sha256"]:
            fail(f"{name} 的 .sha256 伴生文件与 images-manifest.json 不一致（{sidecar_hash} ≠ {entry['sha256']}）。请重新导出镜像。")
        checked += 1
    if missing:
        print("警告：清单声明但本地缺失的镜像包（打包请用 --images 选择存在的变体）：")
        for name in missing:
            print(f"  - {name}")
    print(f"镜像清单校验通过：{checked}/{len(manifest)} 个镜像包哈希一致（缺失 {len(missing)} 个仅告警）")


def find_collab_lite(platform: str | None = None) -> Path | None:
    """定位 release 下最新的轻量端安装包（AyakaCollabLite_<版本>_<平台>.zip）；platform 非空时按平台过滤。"""
    pattern = f"AyakaCollabLite_*_{platform}.zip" if platform else "AyakaCollabLite_*_*.zip"
    candidates = [p for p in RELEASE_DIR.glob(pattern) if p.is_file()]
    return max(candidates, key=lambda p: p.stat().st_mtime) if candidates else None


def build_collab_lite(platform: str) -> None:
    """经 tools/collab-lite/build-collab-lite.ps1 构建轻量端安装包（优先 pwsh，缺失退回 powershell）。"""
    print("构建协作轻量端安装包（tools/collab-lite）…")
    shell = shutil.which("pwsh") or shutil.which("powershell")
    if shell is None:
        fail("未找到 pwsh / powershell，无法构建轻量端安装包；请手动运行 tools/collab-lite/build-collab-lite.ps1。")
    result = subprocess.run(
        [shell, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(COLLAB_LITE_BUILD),
         "-Platform", platform],
        capture_output=True, text=True, encoding="utf-8", errors="replace",
    )
    if result.stdout:
        print(result.stdout, end="")
    if result.returncode != 0:
        if result.stderr:
            print(result.stderr, end="")
        fail(f"构建轻量端安装包失败（{result.returncode}）")


def provision_collab_lite(platform: str, with_build: bool) -> Path | None:
    """3.5 轻量协作客户端安装包（US9）：按需构建，校验伴生 .sha256（缺失则补生成）。

    返回安装包路径（不存在且未构建时返回 None）。
    """
    if with_build:
        build_collab_lite(platform)
    lite = find_collab_lite(platform)
    if lite is None:
        print("警告：未找到轻量端安装包（release\\AyakaCollabLite_*_" + platform + ".zip）。"
              "可运行 tools/collab-lite/build-collab-lite.ps1 生成，或加 --with-collab-lite 随发布一并构建。")
        return None
    digest = sha256_of(lite)
    sidecar = lite.with_name(lite.name + ".sha256")
    if sidecar.exists():
        sidecar_hash = sidecar.read_text(encoding="utf-8").strip().split(" ")[0]
        if sidecar_hash != digest:
            fail(f"轻量端安装包哈希与伴生 .sha256 不一致（{digest} ≠ {sidecar_hash}），产物疑似损坏：{lite}")
    else:
        sidecar.write_text(f"{digest}  {lite.name}\n", encoding="ascii")
        print(f"已补生成轻量端哈希伴生文件：{sidecar}")
    print(f"轻量端安装包就绪：{lite.name}")
    return lite


def find_rust_collab_lite(platform: str | None = None) -> Path | None:
    """定位 release 下最新的 Rust 版轻量端安装包（AyakaCollabLite-Rust_<版本>_<平台>.zip）；platform 非空时按平台过滤。"""
    pattern = f"AyakaCollabLite-Rust_*_{platform}.zip" if platform else "AyakaCollabLite-Rust_*_*.zip"
    candidates = [p for p in RELEASE_DIR.glob(pattern) if p.is_file()]
    return max(candidates, key=lambda p: p.stat().st_mtime) if candidates else None


def build_rust_collab_lite(platform: str) -> None:
    """经 tools/collab-lite-rs/package.ps1 构建 Rust 版轻量端安装包（优先 pwsh，缺失退回 powershell）。"""
    print("构建协作轻量端（Rust）安装包（tools/collab-lite-rs）…")
    shell = shutil.which("pwsh") or shutil.which("powershell")
    if shell is None:
        fail("未找到 pwsh / powershell，无法构建 Rust 轻量端安装包；请手动运行 tools/collab-lite-rs/package.ps1。")
    result = subprocess.run(
        [shell, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(RUST_COLLAB_LITE_BUILD),
         "-Platform", platform],
        capture_output=True, text=True, encoding="utf-8", errors="replace",
    )
    if result.stdout:
        print(result.stdout, end="")
    if result.returncode != 0:
        if result.stderr:
            print(result.stderr, end="")
        fail(f"构建 Rust 轻量端安装包失败（{result.returncode}）")


def provision_rust_collab_lite(platform: str, with_build: bool) -> Path | None:
    """3.6 Rust 版协作轻量端：按需构建，校验伴生 .sha256（缺失则补生成）。

    返回安装包路径（不存在且未构建时返回 None）。
    """
    if with_build:
        build_rust_collab_lite(platform)
    lite = find_rust_collab_lite(platform)
    if lite is None:
        print("警告：未找到 Rust 版轻量端安装包（release\\AyakaCollabLite-Rust_*_" + platform + ".zip）。"
              "可运行 tools/collab-lite-rs/package.ps1 生成，或加 --with-rust-collab-lite 随发布一并构建。")
        return None
    digest = sha256_of(lite)
    sidecar = lite.with_name(lite.name + ".sha256")
    if sidecar.exists():
        sidecar_hash = sidecar.read_text(encoding="utf-8").strip().split(" ")[0]
        if sidecar_hash != digest:
            fail(f"Rust 轻量端安装包哈希与伴生 .sha256 不一致（{digest} ≠ {sidecar_hash}），产物疑似损坏：{lite}")
    else:
        sidecar.write_text(f"{digest}  {lite.name}\n", encoding="ascii")
        print(f"已补生成 Rust 轻量端哈希伴生文件：{sidecar}")
    print(f"Rust 轻量端安装包就绪：{lite.name}")
    return lite


def compress_entries(zip_path: Path, activity: str, entries: list[tuple[Path, str]]) -> None:
    """流式压缩到 zip，带字节级进度条（条目内按 4MB 块推进）。"""
    zip_path = Path(zip_path)
    if zip_path.exists():
        zip_path.unlink()
    if not entries:
        fail(f"没有可打包的条目：{zip_path}")
    total = sum(os.path.getsize(src) for src, _ in entries) or 1
    done = 0
    last_report = 0.0
    _progress.update(last_time=0.0, last_bytes=0, speed=0.0)
    try:
        with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED, allowZip64=True) as zf:
            for src, name in entries:
                level = 1 if FASTEST_SUFFIX.search(name) else 6
                info = zipfile.ZipInfo(name, date_time=time.localtime(os.path.getmtime(src))[:6])
                info.compress_type = zipfile.ZIP_DEFLATED
                info._compresslevel = level  # zipfile 公开 API 不支持 open(w) 按条目设级，此属性为稳定实现细节
                with open(src, "rb") as f, zf.open(info, "w", force_zip64=True) as dst:
                    while chunk := f.read(4 * 1024 * 1024):
                        dst.write(chunk)
                        done += len(chunk)
                        now = time.monotonic()
                        if now - last_report >= PROGRESS_INTERVAL:
                            print_progress(activity, name, done, total)
                            last_report = now
        sys.stdout.write("\r" + " " * print_progress.last_len + "\r")
        sys.stdout.flush()
        print_progress.last_len = 0
    except BaseException:
        # 中断/失败时结束进度行，错误信息另起一行输出
        sys.stdout.write("\n")
        raise


def human_size(path: Path) -> str:
    size = path.stat().st_size
    return f"{size / 1073741824:.2f} GB" if size >= 1073741824 else f"{size / 1048576:.2f} MB"


METADATA_PATH = ROOT / "Plain Craft Launcher 2" / "metadata.json"
CSPROJ_PATH = ROOT / "Plain Craft Launcher 2" / "Plain Craft Launcher 2.csproj"
GITHUB_REPO = "BluesilveEmperor/Ayaka-Leaf-PCL"


def load_metadata() -> dict:
    return json.loads(METADATA_PATH.read_text(encoding="utf-8"))


def bump(version: str | None, code: int | None) -> str:
    """同步更新 metadata.json（base/code）与 csproj（AssemblyVersion/FileVersion）。

    返回新版本号（X.Y.Z）。version 缺省时 minor +1、patch 归零；code 缺省时 +1。
    """
    meta = load_metadata()
    base = meta["version"]["base"]
    if version is None:
        parts = base.split(".")
        parts[1] = str(int(parts[1]) + 1)
        version = ".".join(parts[:2] + ["0"])
    if code is None:
        code = int(meta["version"]["code"]) + 1

    meta["version"]["base"] = version
    meta["version"]["code"] = code
    METADATA_PATH.write_text(json.dumps(meta, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    csproj = CSPROJ_PATH.read_text(encoding="utf-8")
    csproj = re.sub(r"<AssemblyVersion>[\d.]+</AssemblyVersion>",
                    f"<AssemblyVersion>{version}.0</AssemblyVersion>", csproj)
    csproj = re.sub(r"<FileVersion>[\d.]+</FileVersion>",
                    f"<FileVersion>{version}.0</FileVersion>", csproj)
    CSPROJ_PATH.write_text(csproj, encoding="utf-8")
    print(f"版本已更新：base {base} → {version}，code → {code}（metadata.json 与 csproj 已同步）")
    return version


def upload(platform_list: list[str], tag: str | None, title: str | None,
           notes_file: str | None, prerelease: bool,
           with_collab_lite: bool = False, with_rust_collab_lite: bool = False) -> None:
    """构建 → 计算 SHA256 → 生成伴生 .sha256 → gh release create。

    with_collab_lite / with_rust_collab_lite 为真时，按 platform_list 逐平台
    自动构建两种轻量协作客户端安装包并纳入附件；为假时仅附带已有产物。
    gh CLI 不可用时打印完整手动上传清单后退出。
    """
    base = load_metadata()["version"]["base"]
    tag = tag or f"v{base}"
    title = title or f"AyakaLauncher {tag.lstrip('v')}"
    RELEASE_DIR.mkdir(parents=True, exist_ok=True)

    # ---- 1. 构建各平台 + 生成产物与伴生校验文件 ----
    files: list[Path] = []
    for plat in platform_list:
        publish("Release", plat)
        exe = ARTIFACT / "AyakaLauncher.exe"
        if not exe.exists():
            fail(f"未找到 {exe}")
        asset = RELEASE_DIR / f"AyakaLauncher_Release_{plat}.exe"
        shutil.copyfile(exe, asset)
        digest = hashlib.sha256(asset.read_bytes()).hexdigest()
        sha_file = asset.with_name(asset.name + ".sha256")
        sha_file.write_text(digest + "\n", encoding="ascii")
        files.extend([asset, sha_file])
        print(f"产物就绪：{asset.name}（{human_size(asset)}）sha256={digest}")

    # ---- 1.5 / 1.6 轻量协作客户端（US9，PowerShell 版 + Rust 版）：按平台自动打包并纳入附件 ----
    seen_assets: set[Path] = set()

    def attach_asset(asset: Path, label: str) -> None:
        if asset in seen_assets:
            return
        seen_assets.add(asset)
        files.append(asset)
        sidecar = asset.with_name(asset.name + ".sha256")
        if sidecar.exists():
            files.append(sidecar)
        print(f"附件纳入{label}：{asset.name}（{human_size(asset)}）")

    for plat in platform_list:
        lite = provision_collab_lite(plat, with_collab_lite)
        if lite is not None:
            attach_asset(lite, "轻量端安装包")
        rust_lite = provision_rust_collab_lite(plat, with_rust_collab_lite)
        if rust_lite is not None:
            attach_asset(rust_lite, "Rust 轻量端安装包")

    # ---- 2. 上传（gh CLI）----
    if shutil.which("gh") is None:
        print()
        print("==== 手动上传清单（未检测到 gh CLI）====")
        print(f"  仓库：  https://github.com/{GITHUB_REPO}/releases/new")
        print(f"  Tag：   {tag}{'（勾选 Set as a pre-release）' if prerelease else ''}")
        print(f"  标题：  {title}")
        if notes_file:
            print(f"  说明：  {notes_file}")
        for f in files:
            print(f"  附件：  {f}")
        return

    cmd = ["gh", "release", "create", tag, "--repo", GITHUB_REPO, "--title", title]
    if prerelease:
        cmd.append("--prerelease")
    if notes_file:
        cmd += ["--notes-file", notes_file]
    cmd += [str(f) for f in files]
    print(f"创建 Release：{tag} …")
    result = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if result.returncode != 0:
        print(result.stdout, end="")
        if result.stderr:
            print(result.stderr, end="")
        fail(f"gh release create 失败（{result.returncode}）")
    if result.stdout.strip():
        print(result.stdout.strip())


def main() -> None:
    setup_stdio()
    parser = argparse.ArgumentParser(description="AyakaLauncher 发布打包脚本")
    parser.add_argument("--configuration", default="Release", help="构建配置（默认 Release）")
    parser.add_argument("--platform", default="auto", help="目标平台（默认 auto：自动探测本机架构 x86_64→x64 / ARM64→arm64；--upload 模式支持逗号分隔多平台）")
    parser.add_argument("--with-bundle", action="store_true", help="额外打包 exe + runtime 整合包")
    parser.add_argument("--images", default=None,
                        help="Overleaf 镜像变体白名单（逗号分隔：2026/hs/2025/2024/2023/2022，"
                             "或 all=全部，默认 all；2026 即启动器的完整版 server-pro）。"
                             "控制 runtime.zip 与整合包打包哪些 sharelatex-*.tar.gz"
                             "（.sha256 伴生成对取舍）；mongo/redis/git-bridge "
                             "等基础镜像始终打包")
    parser.add_argument("--with-collab-lite", action="store_true",
                        help="先经 tools/collab-lite/build-collab-lite.ps1 构建轻量端安装包（本地打包与 --upload 模式均生效，--upload 时逐平台自动打包）")
    parser.add_argument("--with-rust-collab-lite", action="store_true",
                        help="先经 tools/collab-lite-rs/package.ps1 构建 Rust 版轻量端安装包（本地打包与 --upload 模式均生效，--upload 时逐平台自动打包）")
    parser.add_argument("--bump", action="store_true", help="同步升级版本号（metadata.json + csproj）")
    parser.add_argument("--version", default=None, help="--bump 指定版本号 X.Y.Z（缺省 minor+1、patch 归零）")
    parser.add_argument("--code", type=int, default=None, help="--bump 指定版本 code（缺省 +1）")
    parser.add_argument("--upload", action="store_true", help="构建并上传 GitHub Release（需 gh CLI，缺失时打印手动清单）")
    parser.add_argument("--tag", default=None, help="--upload 指定 Release tag（缺省 v<metadata base>）")
    parser.add_argument("--release-title", default=None, help="--upload 指定 Release 标题")
    parser.add_argument("--notes-file", default=None, help="--upload 指定说明文件路径")
    parser.add_argument("--prerelease", action="store_true", help="--upload 标记为预发布（对应 beta 更新通道）")
    args = parser.parse_args()

    # ---- 版本升级 / Release 上传模式 ----
    if args.bump:
        bump(args.version, args.code)
        if not args.upload:
            return
    if args.upload:
        platform_list = [p.strip() for p in args.platform.split(",") if p.strip()]
        if any(p.lower() == "auto" for p in platform_list):
            detected, raw_arch = detect_platform()
            print(f"自动探测本机架构：{raw_arch} → 目标平台 {detected}")
            platform_list = [detected if p.lower() == "auto" else p for p in platform_list]
        upload(platform_list, args.tag, args.release_title, args.notes_file, args.prerelease,
               args.with_collab_lite, args.with_rust_collab_lite)
        return

    configuration, platform = args.configuration, args.platform
    if platform.lower() == "auto":
        platform, raw_arch = detect_platform()
        print(f"自动探测本机架构：{raw_arch} → 目标平台 {platform}")

    # ---- 0. 前置校验 ----
    # 0.1 项目根必须存在 runtime/ 目录；缺失时提示先获取网盘分发的 runtime.7z。
    if not RUNTIME_DIR.is_dir():
        fail(f"未检测到项目根目录下的 runtime\\ 目录（{RUNTIME_DIR}）。请先从网盘下载 runtime.7z 并解压到项目根目录后，再运行 release.py。")

    # 0.2 runtime/images 四个镜像必须齐备，避免产出残缺的运行时包。
    for image in REQUIRED_IMAGES:
        image_path = RUNTIME_IMAGES / image
        if not image_path.exists():
            fail(f"缺少运行时镜像：{image_path}。请先补齐镜像包（可从网盘 runtime.7z 解压到 runtime\\ 目录）后重试。")

    # 0.3 镜像变体清单校验（多变体主镜像产物，与 PS 版一致）
    validate_images_manifest()

    # 0.4 解析 --images 白名单（None = 全部打包）
    selected_images = resolve_image_variants(args.images)
    if selected_images is not None:
        print(f"--images 白名单：{', '.join(sorted(selected_images))}")

    # ---- 1. Release 发布 ----
    publish(configuration, platform)

    # ---- 2. 复制 exe 到 release（命名与 Release 附件一致）----
    exe = ARTIFACT / "AyakaLauncher.exe"
    if not exe.exists():
        fail(f"未找到 {exe}")
    version = get_file_version(exe)
    RELEASE_DIR.mkdir(parents=True, exist_ok=True)

    published_exe = RELEASE_DIR / f"AyakaLauncher_{configuration}_{platform}.exe"
    exe_target = Path(str(exe) + ".tmp")
    exe_target.write_bytes(exe.read_bytes())
    exe_target.replace(published_exe)

    # ---- 2.5 同步本机运行目录 dist\（本机日常运行布局：exe + runtime 联接 + 数据）----
    # dist 不存在时静默跳过（CI / 其他机器）；exe 被占用（启动器正在运行）时只告警不失败
    dist_dir = ROOT / "dist"
    if dist_dir.is_dir():
        dist_exe = dist_dir / "AyakaLauncher.exe"
        try:
            exe_target.write_bytes(exe.read_bytes())
            exe_target.replace(dist_exe)
            print(f"已同步本机运行目录：{dist_exe}")
        except PermissionError:
            print("警告：dist\\AyakaLauncher.exe 被占用（启动器正在运行？），本次未同步；关闭启动器后重跑或手动复制 artifact\\AyakaLauncher.exe。")

    # ---- 3. 打包 runtime.zip ----
    zip_runtime = RELEASE_DIR / "runtime.zip"
    entries = runtime_entries(selected_images)
    runtime_total_gib = sum(src.stat().st_size for src, _ in entries) / 1073741824
    print(f"打包 runtime.zip（runtime 共 {runtime_total_gib:.1f} GB，稍候）…")
    compress_entries(zip_runtime, "打包 runtime.zip", entries)

    # ---- 3.5 轻量协作客户端安装包（US9）：构建（--with-collab-lite）或校验已有产物 ----
    collab_lite = provision_collab_lite(platform, args.with_collab_lite)

    # ---- 3.6 Rust 版协作轻量端：构建（--with-rust-collab-lite）或校验已有产物 ----
    rust_collab_lite = provision_rust_collab_lite(platform, args.with_rust_collab_lite)

    # ---- 4. 可选：整合包（exe + runtime）----
    bundle = None
    if args.with_bundle:
        bundle = RELEASE_DIR / f"AyakaLauncher_{version}_{configuration}_{platform}.zip"
        bundle_total_gib = (exe.stat().st_size +
                            sum(src.stat().st_size for src, _ in entries)) / 1073741824
        print(f"打包整合包（exe + runtime，共 {bundle_total_gib:.1f} GB，稍候）…")
        compress_entries(bundle, "打包整合包", [(exe, "AyakaLauncher.exe")] + entries)

    # ---- 5. 产物清单 ----
    print()
    print("==== 发布产物 ====")
    print(f"  {published_exe}（{human_size(published_exe)}）")
    print(f"  {zip_runtime}（{human_size(zip_runtime)}）")
    if bundle is not None:
        print(f"  {bundle}（{human_size(bundle)}）")
    if collab_lite is not None:
        print(f"  {collab_lite}（{human_size(collab_lite)}）+ .sha256")
    if rust_collab_lite is not None:
        print(f"  {rust_collab_lite}（{human_size(rust_collab_lite)}）+ .sha256")
    print()
    print("发布完成。release/runtime.zip 仅供本机整合包与离线分发，不再随 Release 发布；运行时包统一由网盘 runtime.7z 分发。")


if __name__ == "__main__":
    main()
