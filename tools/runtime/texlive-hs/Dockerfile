#
# 「高中版」精简 TeX Live 变体（hs）
# -------------------------------------------------
# 目标：面向高中教学场景（九科 + 技术）的精简镜像，试卷 / 答题卡 / 讲义
# 开箱可编译，gzip -9 后下载体积 ≤ 2GB；学科专用之外不内置期刊模板等
# 科研向宏包，缺包时经「服务台 → 宏包管理」在线补装。
#
# 保留集（详见 trim.sh 注释，需求来源 shijuan-paiban 试卷排版 skill 实测）：
#   基础保留集（中文排版 + 常用宏包）+ 卷面通用（tasks / diagbox / newtxmath / eso-pic 等）
#   + 学科包：数学 tkz-euclide / tikz-3dplot / mathtools，语文 xpinyin，
#   英语 tipa，物理 physics / siunitx / circuitikz，化学 mhchem / chemfig /
#   chemformula，生物 forest，政治 tcolorbox，历史 chronosys，地理
#   csvsimple / datatool / pgf-pie，信息技术 listingsutf8 / algorithms /
#   algorithmicx / algorithm2e。
# 兼容启动器内置四模板（minImageVariant: full = 任意变体可编译）。
#
# 双阶段构造（与 texlive-year 相同）：
#   阶段一 trim：tlmgr remove 裁剪 —— 文件系统变小，但 Docker 层仍叠加，
#               直接 save 体积不变；
#   阶段二 squash：FROM scratch + COPY --from=trim / / —— 把裁剪后的根文件
#               系统复制进单层镜像（buildkit 按合并视图复制，删除生效），
#               镜像配置（ENV/ENTRYPOINT/WORKDIR/EXPOSE）逐项重新声明，
#               与上游 server-pro 镜像 wslc inspect 输出保持一致。
#
# 构建（前置：本地已有 pandoc 阶段镜像 sharelatex/sharelatex:server-pro-pandoc，
#       通常由 tools/runtime/build-images.py 第 ① 步产出）：
#   wslc build -f tools/runtime/texlive-hs/Dockerfile \
#     -t sharelatex/sharelatex:server-pro-hs \
#     --build-arg OVERLEAF_BASE_TAG=sharelatex/sharelatex:server-pro-pandoc \
#     tools/runtime/texlive-hs
#   wslc save -o sharelatex-server-pro-hs.tar sharelatex/sharelatex:server-pro-hs
#   gzip -9 -c sharelatex-server-pro-hs.tar > sharelatex-server-pro-hs.tar.gz
#
# 验收门（构建即验证，失败即终止构建）：
#   1) 保留集核心文件 kpsewhich 全通过；
#   2) 六道学科编译门（latexmk -xelatex 出非空 PDF）：
#      门 A 数学卷面 / 门 B 技术卷（信息技术 + 通用技术）/
#      门 C 理化生 / 门 D 英史地政 + 语文注音 / 门 E 答题卡 /
#      门 F 内置模板回归（journal 双栏 + thesis 行距 + exam 页眉页脚）。
ARG OVERLEAF_BASE_TAG=sharelatex/sharelatex:server-pro-pandoc

# ---------- 阶段一：裁剪 ----------

FROM ${OVERLEAF_BASE_TAG} AS trim

COPY trim.sh /tmp/trim.sh

RUN bash /tmp/trim.sh && rm -f /tmp/trim.sh

# 保留集核心文件校验：缺一个即构建失败，避免「构建成功但精简过头」。
# 逐个 kpsewhich 而不用 for 循环，避开多层 shell 对 $ 变量的转义坑。
RUN kpsewhich ctex.sty            > /dev/null \
 && kpsewhich xeCJK.sty           > /dev/null \
 && kpsewhich zhnumber.sty        > /dev/null \
 && kpsewhich tasks.sty           > /dev/null \
 && kpsewhich enumitem.sty        > /dev/null \
 && kpsewhich fancyvrb.sty        > /dev/null \
 && kpsewhich lastpage.sty        > /dev/null \
 && kpsewhich adjustbox.sty       > /dev/null \
 && kpsewhich diagbox.sty         > /dev/null \
 && kpsewhich makecell.sty        > /dev/null \
 && kpsewhich newunicodechar.sty  > /dev/null \
 && kpsewhich setspace.sty        > /dev/null \
 && kpsewhich bm.sty              > /dev/null \
 && kpsewhich amsthm.sty          > /dev/null \
 && kpsewhich newtxmath.sty       > /dev/null \
 && kpsewhich eso-pic.sty         > /dev/null \
 && kpsewhich xpinyin.sty         > /dev/null \
 && kpsewhich tkz-euclide.sty     > /dev/null \
 && kpsewhich tikz-3dplot.sty     > /dev/null \
 && kpsewhich mathtools.sty       > /dev/null \
 && kpsewhich tipa.sty            > /dev/null \
 && kpsewhich physics.sty         > /dev/null \
 && kpsewhich siunitx.sty         > /dev/null \
 && kpsewhich circuitikz.sty      > /dev/null \
 && kpsewhich mhchem.sty          > /dev/null \
 && kpsewhich chemfig.sty         > /dev/null \
 && kpsewhich chemformula.sty     > /dev/null \
 && kpsewhich forest.sty          > /dev/null \
 && kpsewhich tcolorbox.sty       > /dev/null \
 && kpsewhich chronosys.sty       > /dev/null \
 && kpsewhich csvsimple.sty       > /dev/null \
 && kpsewhich datatool.sty        > /dev/null \
 && kpsewhich pgf-pie.sty         > /dev/null \
 && kpsewhich listingsutf8.sty    > /dev/null \
 && kpsewhich algorithm.sty       > /dev/null \
 && kpsewhich algpseudocode.sty   > /dev/null \
 && kpsewhich algorithm2e.sty     > /dev/null \
 && kpsewhich booktabs.sty        > /dev/null \
 && kpsewhich longtable.sty       > /dev/null \
 && kpsewhich hyperref.sty        > /dev/null \
 && kpsewhich geometry.sty        > /dev/null \
 && kpsewhich fancyhdr.sty        > /dev/null \
 && kpsewhich xcolor.sty          > /dev/null \
 && kpsewhich array.sty           > /dev/null \
 && kpsewhich caption.sty         > /dev/null \
 && kpsewhich float.sty           > /dev/null \
 && kpsewhich wrapfig.sty         > /dev/null \
 && kpsewhich amsmath.sty         > /dev/null \
 && kpsewhich tikz.sty            > /dev/null \
 && kpsewhich fontspec.sty        > /dev/null \
 && command -v latexmk           > /dev/null \
 && command -v biber              > /dev/null \
 && command -v texcount           > /dev/null \
 && command -v pandoc             > /dev/null \
 && echo "hs keep-set check OK"

# 门 A 数学卷面：公式 + tasks 横排选项 + tkz-euclide 几何作图 + diagbox
# + longtable + amsthm 题环境 + newtxmath 数学字体（gaokao fixtures 实测组合）。
RUN mkdir -p /tmp/hs-gate-a && cd /tmp/hs-gate-a \
 && printf '%s\n' \
    '\documentclass[zihao=-4,a4paper]{ctexart}' \
    '\usepackage{amsmath,amssymb,mathtools}' \
    '\usepackage{amsthm,bm}' \
    '\usepackage{newtxmath}' \
    '\usepackage[shortlabels]{enumitem}' \
    '\usepackage{tasks}' \
    '\usepackage{tikz}' \
    '\usepackage{tkz-euclide}' \
    '\usepackage{diagbox}' \
    '\usepackage{booktabs,longtable,array}' \
    '\usepackage{newunicodechar}' \
    '\usepackage{setspace}' \
    '\newtheorem{prb}{题}' \
    '\settasks{label=\Alph*.}' \
    '\newcommand{\blank}[1][3em]{\underline{\hspace{#1}}}' \
    '\begin{document}' \
    '高中数学卷面验收：设 $\bm{a}=(1,2)$，函数 $f(x)=\lg(x^{2}-4)$。' \
    '\begin{equation}f(x)=2\sin\left(2x+\dfrac{\pi}{3}\right)+1\end{equation}' \
    '\begin{enumerate}[label=\arabic*.]' \
    '  \item 已知集合 $A=\{x \mid x^{2}-3x+2=0\}$，则 $A$ 的元素个数为 \blank[2.5cm]。' \
    '\end{enumerate}' \
    '\begin{tasks}(4)' \
    '  \task $1$' \
    '  \task $2$' \
    '  \task $3$' \
    '  \task $4$' \
    '\end{tasks}' \
    '\begin{tikzpicture}[scale=0.7]' \
    '  \tkzDefPoint(0,0){A} \tkzDefPoint(4,0){B} \tkzDefPoint(1,3){C}' \
    '  \tkzDrawPolygon(A,B,C) \tkzLabelPoints(A,B,C)' \
    '\end{tikzpicture}' \
    '\begin{tabular}{|c|c|}\hline \diagbox{方案}{指标} & 合格率 \\\hline 甲 & $95\%$ \\\hline\end{tabular}' \
    '\begin{longtable}{cc}\toprule $x$ & $y$ \\\midrule 1 & 2 \\\bottomrule\end{longtable}' \
    '\begin{prb}证明：$BD\perp AC$。\end{prb}' \
    '\end{document}' > t.tex \
 && latexmk -xelatex -interaction=nonstopmode t.tex > latexmk.log 2>&1; \
 (test -s t.pdf || { echo 'GATE A (math) FAILED'; tail -n 80 t.log latexmk.log 2>/dev/null; exit 1; }) \
 && cd / && rm -rf /tmp/hs-gate-a \
 && echo "hs gate A (math) OK"

# 门 B 技术卷：信息技术（Verbatim 代码 / tasks）+ 通用技术（tikz 圈号 /
# 控制系统流程）+ 页脚页码引用，镜像 technology.sty 的最小特征集。
RUN mkdir -p /tmp/hs-gate-b && cd /tmp/hs-gate-b \
 && printf '%s\n' \
    '\documentclass[zihao=-4,a4paper]{ctexart}' \
    '\usepackage{enumitem,tasks,graphicx,tikz,fancyvrb,fancyhdr,lastpage,geometry,array,booktabs,amsmath,amssymb,xcolor}' \
    '\pagestyle{fancy}' \
    '\fancyhf{}' \
    '\setlength{\headheight}{14pt}' \
    '\fancyfoot[C]{第 \thepage 页（共 \pageref{LastPage} 页）}' \
    '\settasks{label=\Alph*.,label-width=1.1em,item-indent=1.5em}' \
    '\DefineVerbatimEnvironment{code}{Verbatim}{frame=none,numbers=none,baselinestretch=1.0,xleftmargin=2em}' \
    '\newcommand{\mycircled}[1]{\tikz[baseline=(char.base)]{\node[draw,circle,inner sep=0.5pt,minimum size=1.4em](char){#1};}}' \
    '\begin{document}' \
    '高中技术卷验收（信息技术 + 通用技术）。' \
    '\begin{code}' \
    'for i in range(10):' \
    '    print(i, "hello")' \
    '\end{code}' \
    '\begin{tasks}(4)' \
    '  \task 甲 \task 乙 \task 丙 \task 丁' \
    '\end{tasks}' \
    '控制系统方框图：\mycircled{1} 输入 $\to$ \mycircled{2} 处理 $\to$ \mycircled{3} 输出。' \
    '\begin{tabular}{lr}\toprule 设备 & 数量 \\\midrule 传感器 & 3 \\\bottomrule\end{tabular}' \
    '\end{document}' > t.tex \
 && latexmk -xelatex -interaction=nonstopmode t.tex > latexmk.log 2>&1; \
 (test -s t.pdf || { echo 'GATE B (technology) FAILED'; tail -n 80 t.log latexmk.log 2>/dev/null; exit 1; }) \
 && cd / && rm -rf /tmp/hs-gate-b \
 && echo "hs gate B (technology) OK"

# 门 C 理化生：physics 与 siunitx 都定义 \qty（著名冲突），不可同文档加载，
# 拆两份文档分别验收：
#   t1 = physics 导数记号 + circuitikz 电路 + forest 遗传图谱（物理 / 生物）
#   t2 = siunitx 单位 + mhchem / chemfig / chemformula 化学式（物理单位 / 化学）
RUN mkdir -p /tmp/hs-gate-c && cd /tmp/hs-gate-c \
 && printf '%s\n' \
    '\documentclass[zihao=-4,a4paper]{ctexart}' \
    '\usepackage{physics}' \
    '\usepackage{circuitikz}' \
    '\usepackage{forest}' \
    '\begin{document}' \
    '物理：$v=\dv{s}{t}$，动量 $p=\dv{E}{v}$。' \
    '\begin{circuitikz}' \
    '  \draw (0,0) to[R=$R$] (3,0) -- (3,2) -- (0,2) -- (0,0);' \
    '\end{circuitikz}' \
    '生物（遗传图谱）：' \
    '\begin{forest}' \
    '  for tree={l sep=1.5em, s sep=1.5em}' \
    '  [亲代' \
    '    [子代A]' \
    '    [子代B]' \
    '  ]' \
    '\end{forest}' \
    '\end{document}' > t1.tex \
 && printf '%s\n' \
    '\documentclass[zihao=-4,a4paper]{ctexart}' \
    '\usepackage{siunitx}' \
    '\usepackage[version=4]{mhchem}' \
    '\usepackage{chemfig}' \
    '\usepackage{chemformula}' \
    '\begin{document}' \
    '物理单位：重力加速度 \qty{9.8}{m/s^2}，光速 \num{3e8}。' \
    '化学：\ce{2H2 + O2 -> 2H2O}，结构式 \chemfig{CH_3-CH_2-OH}，\ch{CO2}。' \
    '\end{document}' > t2.tex \
 && latexmk -xelatex -interaction=nonstopmode t1.tex > latexmk1.log 2>&1; \
 (test -s t1.pdf || { echo 'GATE C1 (physics/circuitikz/forest) FAILED'; tail -n 80 t1.log latexmk1.log 2>/dev/null; exit 1; }) \
 && latexmk -xelatex -interaction=nonstopmode t2.tex > latexmk2.log 2>&1; \
 (test -s t2.pdf || { echo 'GATE C2 (siunitx/chem) FAILED'; tail -n 80 t2.log latexmk2.log 2>/dev/null; exit 1; }) \
 && cd / && rm -rf /tmp/hs-gate-c \
 && echo "hs gate C (physics/chem/bio) OK"

# 门 D 英史地政 + 语文注音：tipa 音标命令 + chronosys 年表 + csvsimple
# 数据表 + pgf-pie 饼图 + tcolorbox 知识框 + xpinyin 拼音注音。
RUN mkdir -p /tmp/hs-gate-d && cd /tmp/hs-gate-d \
 && printf '城市,年降水mm\n北京,570\n杭州,1454\n' > data.csv \
 && printf '%s\n' \
    '\documentclass[zihao=-4,a4paper]{ctexart}' \
    '\usepackage{tipa}' \
    '\usepackage{chronosys}' \
    '\usepackage{csvsimple}' \
    '\usepackage{pgf-pie}' \
    '\usepackage{tcolorbox}' \
    '\usepackage{xpinyin}' \
    '\begin{document}' \
    '语文注音：\pinyin{语文}。' \
    '英语音标：\textschwa\ \textesh\ \texttheta\ \textlengthmark。' \
    '历史年表：' \
    '\startchronology[startyear=1900,stopyear=2000,height=7pt]' \
    '\chronoevent{1949}{新中国成立}' \
    '\chronoevent{1978}{改革开放}' \
    '\stopchronology' \
    '地理数据表：\csvautotabular{data.csv}' \
    '\begin{tikzpicture}' \
    '  \pie{30/山地, 20/丘陵, 50/平原}' \
    '\end{tikzpicture}' \
    '\begin{tcolorbox}[title=矛盾的对立统一]' \
    '  矛盾双方既对立又统一，推动事物的运动变化和发展。' \
    '\end{tcolorbox}' \
    '\end{document}' > t.tex \
 && latexmk -xelatex -interaction=nonstopmode t.tex > latexmk.log 2>&1; \
 (test -s t.pdf || { echo 'GATE D (en/hs/geopol) FAILED'; tail -n 80 t.log latexmk.log 2>/dev/null; exit 1; }) \
 && cd / && rm -rf /tmp/hs-gate-d \
 && echo "hs gate D (en/hs/geopol) OK"

# 门 E 答题卡：eso-pic 定位框 + tikz + lastpage 页码引用
# （answersheet.sty 的最小特征集）。
RUN mkdir -p /tmp/hs-gate-e && cd /tmp/hs-gate-e \
 && printf '%s\n' \
    '\documentclass[a4paper]{ctexart}' \
    '\usepackage{eso-pic,tikz,lastpage,fancyhdr}' \
    '\AddToShipoutPicture{\AtPageLowerLeft{\tikz{\draw[red,line width=2pt] (0,0) rectangle (2,2);}}}' \
    '\pagestyle{fancy}' \
    '\fancyhf{}' \
    '\setlength{\headheight}{14pt}' \
    '\fancyfoot[C]{第 \thepage 页（共 \pageref{LastPage} 页）}' \
    '\begin{document}' \
    '答题卡版面验收：定位框与页码引用。' \
    '姓名：\underline{\hspace{2.4cm}}\quad 考号：\underline{\hspace{2.4cm}}' \
    '\end{document}' > t.tex \
 && latexmk -xelatex -interaction=nonstopmode t.tex > latexmk.log 2>&1; \
 (test -s t.pdf || { echo 'GATE E (answer sheet) FAILED'; tail -n 80 t.log latexmk.log 2>/dev/null; exit 1; }) \
 && cd / && rm -rf /tmp/hs-gate-e \
 && echo "hs gate E (answer sheet) OK"

# 门 F 内置模板回归：journal 双栏 + thesis 行距/超链接 + exam 页眉页脚 +
# contest 表格（longtable 由门 A 覆盖；twocolumn 下不并测）。
RUN mkdir -p /tmp/hs-gate-f && cd /tmp/hs-gate-f \
 && printf '%s\n' \
    '\documentclass[twocolumn,zihao=5,a4paper]{ctexart}' \
    '\usepackage{amsmath,amssymb}' \
    '\usepackage[a4paper,left=1.8cm,right=1.8cm,columnsep=0.8cm]{geometry}' \
    '\usepackage{graphicx,booktabs}' \
    '\usepackage{setspace}' \
    '\usepackage[hidelinks]{hyperref}' \
    '\usepackage{enumitem}' \
    '\usepackage{fancyhdr}' \
    '\usepackage{lastpage}' \
    '\begin{document}' \
    '内置模板回归验收：journal 双栏 + thesis 行距 + exam 页眉页脚。' \
    '\begin{equation}E=mc^{2}\end{equation}' \
    '\begin{table}[h]' \
    '  \centering' \
    '  \begin{tabular}{lr}\toprule 科目 & 分数 \\\midrule 语文 & 95 \\\bottomrule\end{tabular}' \
    '  \caption{成绩表}' \
    '\end{table}' \
    '\end{document}' > t.tex \
 && latexmk -xelatex -interaction=nonstopmode t.tex > latexmk.log 2>&1; \
 (test -s t.pdf || { echo 'GATE F (builtin templates) FAILED'; tail -n 80 t.log latexmk.log 2>/dev/null; exit 1; }) \
 && cd / && rm -rf /tmp/hs-gate-f \
 && echo "hs gate F (builtin templates) OK"

# ---------- 阶段二：单层压缩（squash） ----------
# 配置来源：wslc inspect sharelatex/sharelatex:server-pro 的 Config 输出，
# 逐项保持一致；后续上游镜像配置变化时需同步更新这里。
FROM scratch

COPY --from=trim / /

ENV PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin \
    DEBIAN_FRONTEND=teletype \
    LANG=en_US.UTF-8 \
    LANGUAGE=en_US:en \
    LC_ALL=en_US.UTF-8 \
    TEXMFVAR=/var/lib/overleaf/tmp/texmf-var \
    REBUILT_AFTER=2026-12-02 \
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
      org.opencontainers.image.title="Ayakaleaf Overleaf server-pro (hs-lite)"
