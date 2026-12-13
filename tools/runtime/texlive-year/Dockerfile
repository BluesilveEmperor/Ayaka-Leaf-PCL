#
# 主镜像 TeX Live 年度变体（2025 / 2024 …）
# -------------------------------------------------
# 目的：与主镜像 server-pro（scheme-full + pandoc，当前 TL2026）等价的
#       「完整版」运行时，但 TeX Live 固定为历史年份，供依赖旧版宏包
#       行为的文档使用。只新建、不覆盖：产物 tag 与导出文件名独立
#       （server-pro-2025 / server-pro-2024），现有 server-pro tag、
#       sharelatex-server-pro-tex2026.tar.gz 及既有 manifest 条目一律不动。
#
# 为什么不能直接给 tlmgr 换源：
#   tlmgr 有硬性年份校验，TL2026 的 tlmgr 拒绝操作 2025/2024 仓库
#   （"repository ... not compatible with this installation"），
#   必须用对应年份的 install-tl 重装 TeX Live 层。
#
# 冻结仓库（TEXLIVE_MIRROR）：
#   CTAN 只保留当前年份（tlnet）；年度冻结版只存在于 TUG historic
#   （ftp.tug.org/historic，本机 DNS 不可达）。TUNA 镜像了该归档：
#     https://mirrors.tuna.tsinghua.edu.cn/tex-historic-archive/systems/texlive/<年>/tlnet-final
#   备选（南京大学）：
#     https://mirror.nju.edu.cn/tex-historic/systems/texlive/<年>/tlnet-final
#   tlnet-final = 该年份发布周期结束时的最终冻结快照，内容永不变更，
#   构建可复现。sha512 校验安装器；GPG 验签因需要 tug.org 取钥，
#   本环境不可达而省略（镜像来源为 TUNA 的 TUG historic 官方镜像）。
#
# 两阶段构造（与 texlive-hs 相同）：
#   阶段一 tlswap：FROM pandoc 阶段镜像 → 删除旧年份 TeX Live 整树 +
#       清理 /usr/local/bin 里指向 texlive 的悬空符号链接（pandoc 是
#       真实文件不受影响）→ 冻结仓库 install-tl 装 scheme-basic
#       （无 doc/src，与 Dockerfile-base 同款 profile）→ tlmgr 装
#       scheme-full → kpsewhich 验收门 + 年份断言 + 中文文档编译门。
#       注意：若不 squash，save 会带上已删除的 2026 历史层（体积翻倍）；
#   阶段二 squash：FROM scratch + COPY --from=tlswap / / 单层化，
#       ENV/ENTRYPOINT/WORKDIR/EXPOSE 与上游 server-pro 逐项一致。
#
# 构建（推荐走编排脚本，自动串 pandoc 层 + save + gzip + manifest）：
#   python tools/runtime/build-images.py --variant 2025 --skip-fetch
#   python tools/runtime/build-images.py --variant 2024 --skip-fetch
# 手动等价：
#   wslc build -f tools/runtime/texlive-year/Dockerfile \
#     -t sharelatex/sharelatex:server-pro-2025 \
#     --build-arg OVERLEAF_BASE_TAG=sharelatex/sharelatex:server-pro-pandoc \
#     --build-arg TEXLIVE_YEAR=2025 \
#     tools/runtime/texlive-year
#
ARG OVERLEAF_BASE_TAG=sharelatex/sharelatex:server-pro-pandoc
ARG TEXLIVE_YEAR=2025

# ---------- 阶段一：换装对应年份 TeX Live ----------
FROM ${OVERLEAF_BASE_TAG} AS tlswap

ARG TEXLIVE_YEAR
# 默认 TUNA 的 TUG historic 镜像；构建失败可 --build-arg 换 NJU 源重试
ARG TEXLIVE_MIRROR=https://mirrors.tuna.tsinghua.edu.cn/tex-historic-archive/systems/texlive/${TEXLIVE_YEAR}/tlnet-final

# 卸载基础镜像里的旧年份 TeX Live：
#   整树删除 /usr/local/texlive/<旧年份>（动态识别，不写死 2026），
#   清理 tlmgr path add 留下的悬空符号链接（只删指向 texlive 的），
#   /usr/local/texlive/texmf-local 为跨年份共享目录，保留不动。
RUN set -eux; \
    old="$(find /usr/local/texlive -maxdepth 1 -mindepth 1 -type d -name '20[0-9][0-9]' ! -name "${TEXLIVE_YEAR}")"; \
    echo "removing old texlive tree: ${old:-<none>}"; \
    rm -rf ${old}; \
    find /usr/local/bin -maxdepth 1 -type l -lname '*texlive*' -delete

# 从冻结仓库安装对应年份 TeX Live（先 scheme-basic 引导，与
# server-ce/Dockerfile-base 同款 profile：无文档、无源码、不自动备份）。
# 工作目录放 /tmp：继承的 WORKDIR 是 /overleaf（应用目录），别把安装器
# 临时文件写进去。
RUN set -eux; \
    cd /tmp; \
    wget --quiet "${TEXLIVE_MIRROR}/install-tl-unx.tar.gz"; \
    wget --quiet "${TEXLIVE_MIRROR}/install-tl-unx.tar.gz.sha512"; \
    sha512sum -c install-tl-unx.tar.gz.sha512; \
    mkdir -p /install-tl-unx; \
    tar -xz -C /install-tl-unx --strip-components=1 -f install-tl-unx.tar.gz; \
    rm install-tl-unx.tar.gz*; \
    echo "tlpdbopt_autobackup 0" >> /install-tl-unx/texlive.profile; \
    echo "tlpdbopt_install_docfiles 0" >> /install-tl-unx/texlive.profile; \
    echo "tlpdbopt_install_srcfiles 0" >> /install-tl-unx/texlive.profile; \
    echo "selected_scheme scheme-basic" >> /install-tl-unx/texlive.profile; \
    /install-tl-unx/install-tl \
      -profile /install-tl-unx/texlive.profile \
      -repository "${TEXLIVE_MIRROR}"; \
    rm -rf /install-tl-unx; \
    $(find /usr/local/texlive -name tlmgr) path add

# tlmgr 自身先对齐冻结仓库，再装 scheme-full（约 4-5GB 下载）。
# scheme-full 一次性拉 5300+ 包，镜像偶发 5xx/超时会整体失败；
# 已装包会被跳过，重试只补失败的包。最多重试 5 次，退避 15 秒。
RUN set -eux; \
    tlmgr update --self --repository "${TEXLIVE_MIRROR}"; \
    ( for attempt in 1 2 3 4 5; do \
        tlmgr install --repository "${TEXLIVE_MIRROR}" scheme-full \
        && exit 0; \
        echo 'tlmgr install attempt failed, retrying...' >&2; \
        sleep 15; \
      done; exit 1; ); \
    tlmgr path add; \
    mktexlsr

# 验收门一：主镜像同款学科宏包文件级校验（缺一个即构建失败），
# 清单与 tools/runtime/texlive-packages/Dockerfile 保持一致。
# 逐个 kpsewhich 而不用 for 循环，避开多层 shell 的 $ 转义坑。
RUN kpsewhich physics.sty         > /dev/null \
 && kpsewhich braket.sty          > /dev/null \
 && kpsewhich feynmf.sty          > /dev/null \
 && kpsewhich tikz-feynman.sty    > /dev/null \
 && kpsewhich chemfig.sty         > /dev/null \
 && kpsewhich xymtex.sty          > /dev/null \
 && kpsewhich chemplants.sty      > /dev/null \
 && kpsewhich achemso.cls         > /dev/null \
 && kpsewhich texshade.sty        > /dev/null \
 && kpsewhich pgfmolbio.sty       > /dev/null \
 && kpsewhich biocon.sty          > /dev/null \
 && kpsewhich pst-geo.sty         > /dev/null \
 && kpsewhich worldflags.sty      > /dev/null \
 && kpsewhich datatool.sty        > /dev/null \
 && kpsewhich minted.sty          > /dev/null \
 && kpsewhich algorithm.sty       > /dev/null \
 && kpsewhich algpseudocode.sty   > /dev/null \
 && kpsewhich syntax.sty          > /dev/null \
 && kpsewhich ctex.sty            > /dev/null \
 && kpsewhich xeCJK.sty           > /dev/null \
 && kpsewhich gbt7714.sty         > /dev/null \
 && command -v latexmk            > /dev/null \
 && command -v biber              > /dev/null \
 && command -v pandoc             > /dev/null \
 && pdflatex --version | grep -q 'TeX Live '"${TEXLIVE_YEAR}" \
 && echo "texlive-${TEXLIVE_YEAR} keep-set check OK"

# 验收门二：典型中文文档编译（正文 + 公式 + 表格 + tikz + biblatex 装载），
# 与 texlive-hs 的编译门同款，xelatex 全链路。
RUN mkdir -p /tmp/year-gate && cd /tmp/year-gate \
 && printf '%s\n' \
    '\documentclass[UTF8]{ctexart}' \
    '\usepackage{amsmath,booktabs,pgfplots,biblatex}' \
    '\pgfplotsset{compat=1.18}' \
    '\begin{document}' \
    '中文排版验证：Ayakaleaf TeX Live '"${TEXLIVE_YEAR}"' 变体。' \
    '\begin{equation}E = mc^{2}\end{equation}' \
    '\begin{tabular}{lr}\toprule 科目 & 分数 \\ \midrule 语文 & 95 \\ 数学 & 98 \\ \bottomrule\end{tabular}' \
    '\begin{tikzpicture}\begin{axis}\addplot {x^2};\end{axis}\end{tikzpicture}' \
    '\end{document}' > t.tex \
 && latexmk -xelatex -interaction=nonstopmode t.tex > /tmp/year-gate/latexmk.log 2>&1 \
 && test -s t.pdf \
 && cd / && rm -rf /tmp/year-gate \
 && echo "texlive-${TEXLIVE_YEAR} compile gate OK"

# ---------- 阶段二：单层压缩（squash） ----------
# 配置来源：wslc inspect sharelatex/sharelatex:server-pro 的 Config 输出，
# 逐项保持一致；后续上游镜像配置变化时需同步更新这里。
FROM scratch

ARG TEXLIVE_YEAR

COPY --from=tlswap / /

ENV PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin \
    DEBIAN_FRONTEND=teletype \
    LANG=en_US.UTF-8 \
    LANGUAGE=en_US:en \
    LC_ALL=en_US.UTF-8 \
    TEXMFVAR=/var/lib/overleaf/tmp/texmf-var \
    REBUILT_AFTER=2026-12-13 \
    COREPACK_HOME=/opt/corepack \
    COREPACK_ENABLE_NETWORK=0 \
    SITE_MAINTENANCE_FILE=/etc/overleaf/site_status \
    OVERLEAF_CONFIG=/etc/overleaf/settings.js \
    WEB_API_USER=overleaf \
    ADMIN_PRIVILEGE_AVAILABLE=true \
    OPTIMISE_PDF=true \
    REQ_VALIDATION_MODE=enforce-log \
    KILL_PROCESS_TIMEOUT=55 \
    KILL_ALL_PROCESSES_TIMEOUT=55 \
    GRACEFUL_SHUTDOWN_DELAY_SECONDS=1 \
    NODE_ENV=production \
    LOG_LEVEL=info
# 含空格的值必须单条声明且只给值加引号（引号包住整个 key=value 会被当作非法 token）
ENV NODE_OPTIONS="--require /overleaf/.pnp.cjs --import /overleaf/.pnp.register.mjs"
ENV OVERLEAF_APP_NAME="Overleaf Community Edition"

WORKDIR /overleaf

EXPOSE 80

ENTRYPOINT ["/sbin/my_init"]

LABEL com.overleaf.ce.revision="21856f9a99cebb841ded77a56a79a94359628b67" \
      org.opencontainers.image.version="24.04" \
      org.opencontainers.image.title="Ayakaleaf Overleaf server-pro (full, TeX Live ${TEXLIVE_YEAR})"
