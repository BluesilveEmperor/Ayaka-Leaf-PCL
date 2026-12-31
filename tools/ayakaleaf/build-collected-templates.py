"""Generate a pinned on-demand source manifest. Only the first-page PNG is bundled.
Run after reviewing changes to the upstream Git revision in gallery/catalog.js.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Plain Craft Launcher 2/Resources/ayakaleaf"
DEFAULT_CLONE = ROOT.parent / "LaTeX-Templates-Collected"
FILES = {
    "lsu": ["lsu-thesis.cls", "figures/example-figure.pdf", "figures/example-figure.tex"],
    "xjnu": ["xjnuthesis.cls", "xjnuthesis.sty", "figures/fig-demo.png",
             "figures/xjnu-cover-logo.pdf", "figures/xjnu-cover-logo.svg", "figures/xjnu-cover-logo.png"],
}



MASTER_FILES = ["main.tex", "README.md", "latexmkrc", "abstract.tex", "back.tex",
                "chapters.tex", "committee.tex", "declaration.tex", "info.tex", "layout.tex", "cover.jpg"]


def manifest(opt, clone):
    rev = opt["revision"]
    folder = opt["source"].split("/tree/main/")[1]
    key = opt["id"].split("-")[0]
    if opt["id"] == "xjnu-master":
        paths = {name: "professional/" + name for name in MASTER_FILES}
        paths.update({"academic/" + name: "academic/" + name for name in ["info.tex", "layout.tex", "cover.jpg"]})
    else:
        paths = {name: name for name in ["main.tex", "references.bib", "README.md", "latexmkrc", *FILES[key]]}
    result = {}
    for name, path in paths.items():
        data = subprocess.check_output(["git", "-C", str(clone), "show", f"{rev}:{folder}/{path}"])
        item = dict(path=folder + "/" + path, size=len(data), sha256=hashlib.sha256(data).hexdigest())
        if name == "lsu-thesis.cls":
            item["replace"] = [["fontset=windows,UTF8", "fontset=fandol,UTF8"],
                              [r"\setmainfont{Times New Roman}", r"\setmainfont{TeX Gyre Termes}"],
                              [r"\lishu\fontsize", r"\kaishu\fontsize"]]
        elif name == "figures/example-figure.tex":
            item["replace"] = [["fontset=windows", "fontset=fandol"]]
        result[name] = item
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("clone", nargs="?", type=Path, default=DEFAULT_CLONE)
    parser.add_argument("--preview", action="store_true", help="refresh previews from the pinned main.pdf")
    args = parser.parse_args()
    clone = args.clone
    catalog = ASSETS / "gallery/catalog.js"
    text = catalog.read_text(encoding="utf-8")
    rows = json.loads(text[text.index("["):text.rindex("]") + 1])
    for row in rows:
        for opt in row["options"].values():
            if "/LaTeX-Templates-Collected/tree/main/" not in opt.get("source", ""):
                continue
            opt["files"] = manifest(opt, clone)
            preview = ASSETS / "gallery" / (opt["id"] + ".png")
            if not preview.exists() or args.preview:
                path = opt["source"].split("/tree/main/")[1]
                if opt["id"] == "xjnu-master":
                    path += "/professional"
                with tempfile.TemporaryDirectory() as tmp:
                    pdf = Path(tmp) / "main.pdf"
                    pdf.write_bytes(subprocess.check_output(
                        ["git", "-C", str(clone), "show", f"{opt['revision']}:{path}/main.pdf"]))
                    subprocess.run(["pdftoppm", "-png", "-singlefile", "-scale-to", "1040",
                                    str(pdf), str(preview.with_suffix(""))], check=True)
    catalog.write_text(text[:text.index("[")] + json.dumps(rows, ensure_ascii=False, indent=2)
                       + text[text.rindex("]")+1:], encoding="utf-8")
