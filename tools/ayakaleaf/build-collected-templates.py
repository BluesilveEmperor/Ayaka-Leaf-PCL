"""Rebuild the two reviewed gallery packages from a local LaTeX-Templates-Collected clone.

Run with Python 3, Git, TeX Live and Poppler. To update, review the upstream changes
and bump the revision in gallery/catalog.js before running this script.
"""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Plain Craft Launcher 2/Resources/ayakaleaf"
CLONE = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT.parent / "LaTeX-Templates-Collected"
FILES = {
    "lsu": ["lsu-thesis.cls", "figures/example-figure.pdf", "figures/example-figure.tex"],
    "xjnu": ["xjnuthesis.cls", "xjnuthesis.sty", "figures/fig-demo.png",
             "figures/xjnu-cover-logo.pdf", "figures/xjnu-cover-logo.svg", "figures/xjnu-cover-logo.png"],
}


def build(row, work):
    key = row["key"]
    opt = row["options"]["b"]
    rev = opt["revision"]
    folder = opt["source"].split("/tree/main/")[1]
    files = {}
    for name in ["main.tex", "references.bib", "README.md", "latexmkrc", *FILES[key]]:
        files[name] = subprocess.check_output(
            ["git", "-C", str(CLONE), "show", f"{rev}:{folder}/{name}"])
    if key == "lsu":
        # Follow the upstream Overleaf instructions, without bundling system fonts.
        cls = files["lsu-thesis.cls"].decode()
        cls = cls.replace("fontset=windows,UTF8", "fontset=fandol,UTF8")
        cls = cls.replace(r"\setmainfont{Times New Roman}", r"\setmainfont{TeX Gyre Termes}")
        cls = cls.replace(r"\lishu\fontsize", r"\kaishu\fontsize")
        files["lsu-thesis.cls"] = cls.encode()
        figure = "figures/example-figure.tex"
        files[figure] = files[figure].replace(b"fontset=windows", b"fontset=fandol")
    source = opt["source"].replace("/tree/main/", f"/tree/{rev}/")
    intro = (f"> 本工程收录自 [LaTeX-Templates-Collected]({source})，版本 {rev[:7]}。\n"
             f"> {opt['note']} 仅包含可编辑工程，原版样例与附件请在仓库查看。\n\n")
    files["README.md"] = intro.encode() + files["README.md"]
    for name, data in files.items():
        path = work / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
    subprocess.run(["latexmk", "-xelatex", "-interaction=nonstopmode", "-halt-on-error", "main.tex"],
                   check=True, cwd=work)
    subprocess.run(["pdftoppm", "-png", "-singlefile", "-scale-to", "1040", "main.pdf", "preview"],
                   check=True, cwd=work)
    manifest = dict(id=opt["id"], title=row["title"] + "本科毕业论文", description=opt["note"],
                    category="thesis", version="1.0.0", entry="main.tex", engine="xelatex",
                    minImageVariant="full", source=source)
    payload = {"template.json": json.dumps(manifest, ensure_ascii=False, indent=2).encode(),
               "preview.png": (work / "preview.png").read_bytes()}
    payload.update({"content/" + name: data for name, data in files.items()})
    with zipfile.ZipFile(ASSETS / "templates" / (opt["id"] + ".zip"), "w") as package:
        for name, data in payload.items():
            package.writestr(zipfile.ZipInfo(name), data, compress_type=zipfile.ZIP_DEFLATED)


if __name__ == "__main__":
    text = (ASSETS / "gallery/catalog.js").read_text(encoding="utf-8")
    rows = json.loads(text[text.index("["):text.rindex("]") + 1])
    for row in rows:
        if row["key"] in FILES:
            with tempfile.TemporaryDirectory() as tmp:
                build(row, Path(tmp))
