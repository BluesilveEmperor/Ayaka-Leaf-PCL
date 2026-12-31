const catalog = [
  {
    "key": "lsu",
    "title": "丽水学院",
    "alias": "丽院 LSU Lishui University 教师教育学院",
    "city": "丽水",
    "kind": "school",
    "options": {
      "b": {
        "id": "lsu-bachelor",
        "package": "lsu-thesis",
        "source": "https://github.com/BluesilveEmperor/LaTeX-Templates-Collected/tree/main/Lishui-University",
        "revision": "e0cc3c71ff1febdfd7b0638470524b93c8659d00",
        "note": "依据教师教育学院 2026 届格式要求编写，支持文史类和理工类两种标题编号。画廊版使用 Fandol 和 TeX Gyre Termes，封面校名使用楷体。",
        "files": {
          "main.tex": {
            "path": "Lishui-University/main.tex",
            "size": 7931,
            "sha256": "cf98f91dc250f2bc0e33ef4608b1a812a904b7373ba201dc3391ff5834bc9366"
          },
          "references.bib": {
            "path": "Lishui-University/references.bib",
            "size": 3193,
            "sha256": "cd22867df3c1eefeb9820b84b7a1c7691671d0b96820d0e3cc9d404da133d98a"
          },
          "README.md": {
            "path": "Lishui-University/README.md",
            "size": 4740,
            "sha256": "b0e8435736e1e7789b233c752f91459fbe8b20bd108227fff80fc42cfd24a0c1"
          },
          "latexmkrc": {
            "path": "Lishui-University/latexmkrc",
            "size": 217,
            "sha256": "c510eab1968ea4e6ca195b5accec726cff09f18a6f6d9366c4a517166cefce78"
          },
          "lsu-thesis.cls": {
            "path": "Lishui-University/lsu-thesis.cls",
            "size": 11852,
            "sha256": "f6c0a8ecf7afd2338b507630a3925ad2efc0c2ffeab11292fab18afb0317b38d",
            "replace": [
              [
                "fontset=windows,UTF8",
                "fontset=fandol,UTF8"
              ],
              [
                "\\setmainfont{Times New Roman}",
                "\\setmainfont{TeX Gyre Termes}"
              ],
              [
                "\\lishu\\fontsize",
                "\\kaishu\\fontsize"
              ]
            ]
          },
          "figures/example-figure.pdf": {
            "path": "Lishui-University/figures/example-figure.pdf",
            "size": 12976,
            "sha256": "ebc19c6dbf3992b4895c6748a73bfaf6b3d8a3bfcd4eb4e1d57fc6cba2a39484"
          },
          "figures/example-figure.tex": {
            "path": "Lishui-University/figures/example-figure.tex",
            "size": 1130,
            "sha256": "b1230193241e9ebf2dfc48c0f214deade28f120e2fa3dd3d8d41cf4cc7c8a89a",
            "replace": [
              [
                "fontset=windows",
                "fontset=fandol"
              ]
            ]
          }
        }
      }
    }
  },
  {
    "key": "xjnu",
    "title": "新疆师范大学",
    "alias": "新疆师大 新师大 XJNU Xinjiang Normal University",
    "city": "乌鲁木齐",
    "kind": "school",
    "options": {
      "b": {
        "id": "xjnu-bachelor",
        "package": "xjnuthesis",
        "source": "https://github.com/BluesilveEmperor/LaTeX-Templates-Collected/tree/main/Xinjiang-Normal-University",
        "revision": "e0cc3c71ff1febdfd7b0638470524b93c8659d00",
        "note": "依据本科毕业论文（设计）范例编写，含封面、中英文摘要、双语图表题注和 GB/T 7714 参考文献。",
        "files": {
          "main.tex": {
            "path": "Xinjiang-Normal-University/main.tex",
            "size": 11332,
            "sha256": "7ee6e8b37bfe2b54484aa1bfabd7b8a6fd1abe81457d9a61f5375ec974475796"
          },
          "references.bib": {
            "path": "Xinjiang-Normal-University/references.bib",
            "size": 869,
            "sha256": "9bcb33547e030da5cae74b8cca6e33cc67733bbcd0a8d7681c882276e806c072"
          },
          "README.md": {
            "path": "Xinjiang-Normal-University/README.md",
            "size": 5787,
            "sha256": "646afc4155a0bb490d1c702b52fb05de7a783111b19e2574a66f7f05dcdcfc1d"
          },
          "latexmkrc": {
            "path": "Xinjiang-Normal-University/latexmkrc",
            "size": 217,
            "sha256": "c510eab1968ea4e6ca195b5accec726cff09f18a6f6d9366c4a517166cefce78"
          },
          "xjnuthesis.cls": {
            "path": "Xinjiang-Normal-University/xjnuthesis.cls",
            "size": 9928,
            "sha256": "1f2a7497fc0fc3307a9a69e0738b33e192831f96d3fedfaf897561c7be4007f0"
          },
          "xjnuthesis.sty": {
            "path": "Xinjiang-Normal-University/xjnuthesis.sty",
            "size": 7660,
            "sha256": "b600a08d00dfc8c652901ed3e6bec5226f85876d9b4f8753e3ecedec0bb926b2"
          },
          "figures/fig-demo.png": {
            "path": "Xinjiang-Normal-University/figures/fig-demo.png",
            "size": 4379,
            "sha256": "64b767b684bb38f88d1ace2a3c668342ea74ab8da74e2d64bd2f99e6342a0504"
          },
          "figures/xjnu-cover-logo.pdf": {
            "path": "Xinjiang-Normal-University/figures/xjnu-cover-logo.pdf",
            "size": 9191,
            "sha256": "5b502aad4c9580a31b4777482b12fa3eba5ca3c83b35a5989163ef90fceeb187"
          },
          "figures/xjnu-cover-logo.svg": {
            "path": "Xinjiang-Normal-University/figures/xjnu-cover-logo.svg",
            "size": 13705,
            "sha256": "2c9d1f928c302f4692b1b36ee269d8bdca80e02a599a105f45b305982c9cd86b"
          },
          "figures/xjnu-cover-logo.png": {
            "path": "Xinjiang-Normal-University/figures/xjnu-cover-logo.png",
            "size": 138550,
            "sha256": "e19490a3cdfed197261bb379d94af8afa3d6d9e85e8c0da8a14298899dd6af54"
          }
        }
      },
      "m": {
        "id": "xjnu-master",
        "package": "ctexbook",
        "source": "https://github.com/BluesilveEmperor/LaTeX-Templates-Collected/tree/main/Xinjiang-Normal-University/master",
        "revision": "e2589b958089f8ae3a80bc8c97f996bc9aeb7f67",
        "note": "按新疆师范大学编写范例及两份硕士封面制作。默认专业型，学术型请用 academic 目录的三个文件替换根目录同名文件。个人信息在 info.tex 中填写。",
        "files": {
          "main.tex": {
            "path": "Xinjiang-Normal-University/master/professional/main.tex",
            "size": 510,
            "sha256": "e268ff23cc41c0696368facc91c64adaf7d5e84dcb59265bf29a4286773206f0"
          },
          "README.md": {
            "path": "Xinjiang-Normal-University/master/professional/README.md",
            "size": 1206,
            "sha256": "66a352b1ece835d0a81850fdb0af198ab228defab19eddb29ff0d04b65cd6991"
          },
          "latexmkrc": {
            "path": "Xinjiang-Normal-University/master/professional/latexmkrc",
            "size": 46,
            "sha256": "04c57acec977b2fb6b0ada1ce8db51771c2272ddf1eedf9b5fd6e1a202a61ecb"
          },
          "abstract.tex": {
            "path": "Xinjiang-Normal-University/master/professional/abstract.tex",
            "size": 2047,
            "sha256": "2b017e227d8ed41576e7f558e6a2b26fe91759c986a959c2581df55493e39c66"
          },
          "back.tex": {
            "path": "Xinjiang-Normal-University/master/professional/back.tex",
            "size": 915,
            "sha256": "fc0b0d2184725ea5fdab410a18c978f902f4aacd6dfed6b46f20180d92d40d78"
          },
          "chapters.tex": {
            "path": "Xinjiang-Normal-University/master/professional/chapters.tex",
            "size": 1988,
            "sha256": "3f75325dd69a88f09e5c6272c56dc3835b276ba8b33765d01862e04995815651"
          },
          "committee.tex": {
            "path": "Xinjiang-Normal-University/master/professional/committee.tex",
            "size": 512,
            "sha256": "8553ba691acdaf7dc5ec03ce090e22ddcacc1c736209a47ba446979bbe3a5833"
          },
          "declaration.tex": {
            "path": "Xinjiang-Normal-University/master/professional/declaration.tex",
            "size": 1332,
            "sha256": "7ac86daf52609197525b47c93c4af0098a934b792fd9ffdbe0600eb6f598f218"
          },
          "info.tex": {
            "path": "Xinjiang-Normal-University/master/professional/info.tex",
            "size": 784,
            "sha256": "7a400da7c3c8d01cee0d38277e75e8facd99c113f56e3fc6202951e3b03a00d1"
          },
          "layout.tex": {
            "path": "Xinjiang-Normal-University/master/professional/layout.tex",
            "size": 3211,
            "sha256": "55e798154f79c26c95967ecf219916343d691614d784a3b7c4f0539341307cac"
          },
          "cover.jpg": {
            "path": "Xinjiang-Normal-University/master/professional/cover.jpg",
            "size": 242769,
            "sha256": "c219498f9d243bda3422655ad67b35a76d6a0c4684c3ab144578f8fae4d435d6"
          },
          "academic/info.tex": {
            "path": "Xinjiang-Normal-University/master/academic/info.tex",
            "size": 775,
            "sha256": "f5636e9e02b081047444ad68359127ce4f15d191f2691777907bb0c7d23d497e"
          },
          "academic/layout.tex": {
            "path": "Xinjiang-Normal-University/master/academic/layout.tex",
            "size": 3134,
            "sha256": "d32580b0e8bbeb9aeab53c2516bbf9ab8686032ae0c0a65f125addb236839df4"
          },
          "academic/cover.jpg": {
            "path": "Xinjiang-Normal-University/master/academic/cover.jpg",
            "size": 246550,
            "sha256": "668657bc0e7fb30299296ef57cdb2e3262e884668d06fa949c68909c73ac2538"
          }
        }
      }
    }
  },
  {
    "key": "pku",
    "classRepo": "https://codeberg.org/CasperVector/pkuthss",
    "title": "北京大学",
    "alias": "北大 PKU Peking",
    "city": "北京",
    "kind": "school",
    "options": {
      "b": {
        "package": "pkuthss",
        "source": "https://ctan.org/pkg/pkuthss",
        "note": "封面可填写院系、研究方向与导师。学位名称由示例设置，提交前请按学院要求校对。",
        "id": "pku-bachelor"
      },
      "m": {
        "package": "pkuthss",
        "source": "https://ctan.org/pkg/pkuthss",
        "note": "封面可填写院系、研究方向与导师。学位名称由示例设置，提交前请按学院要求校对。",
        "id": "pku-master"
      },
      "d": {
        "package": "pkuthss",
        "source": "https://ctan.org/pkg/pkuthss",
        "note": "封面可填写院系、研究方向与导师。学位名称由示例设置，提交前请按学院要求校对。",
        "id": "pku-doctor"
      }
    }
  },
  {
    "key": "sjtu",
    "classRepo": "https://github.com/sjtug/SJTUTeX",
    "title": "上海交通大学",
    "alias": "上海交大 上交 SJTU",
    "city": "上海",
    "kind": "school",
    "options": {
      "b": {
        "package": "sjtuthesis",
        "source": "https://ctan.org/pkg/sjtutex",
        "note": "基于 SJTUTeX，使用中英文字段配置题名、作者、院系与导师。",
        "id": "sjtu-bachelor"
      },
      "m": {
        "package": "sjtuthesis",
        "source": "https://ctan.org/pkg/sjtutex",
        "note": "基于 SJTUTeX，使用中英文字段配置题名、作者、院系与导师。",
        "id": "sjtu-master"
      },
      "d": {
        "package": "sjtuthesis",
        "source": "https://ctan.org/pkg/sjtutex",
        "note": "基于 SJTUTeX，使用中英文字段配置题名、作者、院系与导师。",
        "id": "sjtu-doctor"
      }
    }
  },
  {
    "key": "fdu",
    "classRepo": "https://github.com/stone-zeng/fduthesis",
    "title": "复旦大学",
    "alias": "复旦 FDU",
    "city": "上海",
    "kind": "school",
    "options": {
      "b": {
        "package": "fduthesis",
        "source": "https://ctan.org/pkg/fduthesis",
        "note": "通过 type 选择学位，封面支持中英文标题和学术学位信息。",
        "id": "fdu-bachelor"
      },
      "m": {
        "package": "fduthesis",
        "source": "https://ctan.org/pkg/fduthesis",
        "note": "通过 type 选择学位，封面支持中英文标题和学术学位信息。",
        "id": "fdu-master"
      },
      "d": {
        "package": "fduthesis",
        "source": "https://ctan.org/pkg/fduthesis",
        "note": "通过 type 选择学位，封面支持中英文标题和学术学位信息。",
        "id": "fdu-doctor"
      }
    }
  },
  {
    "key": "jr-tog",
    "title": "ACM TOG · 图形学",
    "kind": "journal",
    "city": "",
    "alias": "TOG · ACM Transactions on Graphics",
    "venues": [
      "TOG · ACM Transactions on Graphics"
    ],
    "publisher": "ACM",
    "subjects": [
      "图形与视觉"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "acmart",
        "note": "acmtog 排版示例，含三角网格、面积比公式和对照表。匿名初审时请另核对投稿要求。",
        "source": "https://ctan.org/pkg/acmart",
        "id": "jr-tog",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-cs",
    "title": "IEEE · 计算机学会",
    "kind": "journal",
    "city": "",
    "alias": "TVCG · IEEE Transactions on Visualization and Computer Graphics TPAMI · IEEE Transactions on Pattern Analysis and Machine Intelligence TKDE · IEEE Transactions on Knowledge and Data Engineering TSE · IEEE Transactions on Software Engineering TC · IEEE Transactions on Computers",
    "venues": [
      "TVCG · IEEE Transactions on Visualization and Computer Graphics",
      "TPAMI · IEEE Transactions on Pattern Analysis and Machine Intelligence",
      "TKDE · IEEE Transactions on Knowledge and Data Engineering",
      "TSE · IEEE Transactions on Software Engineering",
      "TC · IEEE Transactions on Computers"
    ],
    "publisher": "IEEE",
    "subjects": [
      "图形与视觉",
      "计算机与AI",
      "图像与信号"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "IEEEtran",
        "note": "journal 与 compsoc 选项，含作者单位、索引词和网格示意图。各刊匿名与页数限制单独核对。",
        "source": "https://ctan.org/pkg/ieeetran",
        "id": "jr-cs",
        "engine": "pdflatex",
        "guide": "https://journals.ieeeauthorcenter.ieee.org/create-your-ieee-journal-article/authoring-tools-and-templates/tools-for-ieee-authors/ieee-article-templates/"
      }
    }
  },
  {
    "key": "jr-els",
    "title": "Elsevier · 预印稿",
    "kind": "journal",
    "city": "",
    "alias": "CAG · Computers & Graphics CAGD · Computer Aided Geometric Design CAD · Computer-Aided Design GMOD · Graphical Models JCP · Journal of Computational Physics CMAME · Computer Methods in Applied Mechanics and Engineering",
    "venues": [
      "CAG · Computers & Graphics",
      "CAGD · Computer Aided Geometric Design",
      "CAD · Computer-Aided Design",
      "GMOD · Graphical Models",
      "JCP · Journal of Computational Physics",
      "CMAME · Computer Methods in Applied Mechanics and Engineering"
    ],
    "publisher": "Elsevier",
    "subjects": [
      "图形与视觉",
      "工程技术",
      "数学与统计"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "elsarticle",
        "note": "preprint 版式，适合先写几何处理论文。可替换期刊名、作者单位与文末引用。",
        "source": "https://ctan.org/pkg/elsarticle",
        "id": "jr-els",
        "engine": "pdflatex",
        "guide": "https://www.elsevier.com/en-gb/researcher/author/policies-and-guidelines/latex-instructions"
      }
    }
  },
  {
    "key": "thu",
    "classRepo": "https://github.com/tuna/thuthesis",
    "title": "清华大学",
    "alias": "清华 THU Tsinghua",
    "city": "北京",
    "kind": "school",
    "options": {
      "b": {
        "package": "thuthesis",
        "source": "https://ctan.org/pkg/thuthesis",
        "note": "本科为综合论文训练，硕士、博士使用研究生封面。可编辑培养单位、学科和导师。",
        "id": "thu-bachelor"
      },
      "m": {
        "package": "thuthesis",
        "source": "https://ctan.org/pkg/thuthesis",
        "note": "本科为综合论文训练，硕士、博士使用研究生封面。可编辑培养单位、学科和导师。",
        "id": "thu-master"
      },
      "d": {
        "package": "thuthesis",
        "source": "https://ctan.org/pkg/thuthesis",
        "note": "本科为综合论文训练，硕士、博士使用研究生封面。可编辑培养单位、学科和导师。",
        "id": "thu-doctor"
      }
    }
  },
  {
    "key": "nju",
    "classRepo": "https://github.com/nju-lug/NJUThesis",
    "title": "南京大学",
    "alias": "南大 NJU",
    "city": "南京",
    "kind": "school",
    "options": {
      "b": {
        "package": "njuthesis",
        "source": "https://ctan.org/pkg/njuthesis",
        "note": "使用学位对应的封面，可在 njusetup 中补齐院系、学号和指导教师。",
        "id": "nju-bachelor"
      },
      "m": {
        "package": "njuthesis",
        "source": "https://ctan.org/pkg/njuthesis",
        "note": "使用学位对应的封面，可在 njusetup 中补齐院系、学号和指导教师。",
        "id": "nju-master"
      },
      "d": {
        "package": "njuthesis",
        "source": "https://ctan.org/pkg/njuthesis",
        "note": "使用学位对应的封面，可在 njusetup 中补齐院系、学号和指导教师。",
        "id": "nju-doctor"
      }
    }
  },
  {
    "key": "sysu",
    "classRepo": "https://github.com/irenier/sysuthesis",
    "title": "中山大学",
    "alias": "中大 SYSU",
    "city": "广州",
    "kind": "school",
    "options": {
      "b": {
        "package": "sysuthesis",
        "source": "https://ctan.org/pkg/sysuthesis",
        "note": "本科生毕业论文与研究生学位论文。使用文档类内置的校名图形备选方案。",
        "id": "sysu-bachelor"
      },
      "m": {
        "package": "sysuthesis",
        "source": "https://ctan.org/pkg/sysuthesis",
        "note": "本科生毕业论文与研究生学位论文。使用文档类内置的校名图形备选方案。",
        "id": "sysu-master"
      },
      "d": {
        "package": "sysuthesis",
        "source": "https://ctan.org/pkg/sysuthesis",
        "note": "本科生毕业论文与研究生学位论文。使用文档类内置的校名图形备选方案。",
        "id": "sysu-doctor"
      }
    }
  },
  {
    "key": "jr-ieee",
    "title": "IEEE Transactions · 工程与图像",
    "kind": "journal",
    "city": "",
    "alias": "TIP · IEEE Transactions on Image Processing TSP · IEEE Transactions on Signal Processing TMI · IEEE Transactions on Medical Imaging TMM · IEEE Transactions on Multimedia TNNLS · IEEE Transactions on Neural Networks and Learning Systems TCSVT · IEEE Transactions on Circuits and Systems for Video Technology TGRS · IEEE Transactions on Geoscience and Remote Sensing TIT · IEEE Transactions on Information Theory TRO · IEEE Transactions on Robotics",
    "venues": [
      "TIP · IEEE Transactions on Image Processing",
      "TSP · IEEE Transactions on Signal Processing",
      "TMI · IEEE Transactions on Medical Imaging",
      "TMM · IEEE Transactions on Multimedia",
      "TNNLS · IEEE Transactions on Neural Networks and Learning Systems",
      "TCSVT · IEEE Transactions on Circuits and Systems for Video Technology",
      "TGRS · IEEE Transactions on Geoscience and Remote Sensing",
      "TIT · IEEE Transactions on Information Theory",
      "TRO · IEEE Transactions on Robotics"
    ],
    "publisher": "IEEE",
    "subjects": [
      "图像与信号",
      "工程技术",
      "计算机与AI"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "IEEEtran",
        "note": "期刊标准 journal 选项，演示图像恢复中的误差定义和指标表。建议在 IEEE Template Selector 复核目标刊物。",
        "source": "https://ctan.org/pkg/ieeetran",
        "id": "jr-ieee",
        "engine": "pdflatex",
        "guide": "https://journals.ieeeauthorcenter.ieee.org/create-your-ieee-journal-article/authoring-tools-and-templates/tools-for-ieee-authors/ieee-article-templates/"
      }
    }
  },
  {
    "key": "jr-review",
    "title": "Elsevier · 审稿稿件",
    "kind": "journal",
    "city": "",
    "alias": "PR · Pattern Recognition PRL · Pattern Recognition Letters CVIU · Computer Vision and Image Understanding IVC · Image and Vision Computing MEDIA · Medical Image Analysis SPIC · Signal Processing: Image Communication SP · Signal Processing",
    "venues": [
      "PR · Pattern Recognition",
      "PRL · Pattern Recognition Letters",
      "CVIU · Computer Vision and Image Understanding",
      "IVC · Image and Vision Computing",
      "MEDIA · Medical Image Analysis",
      "SPIC · Signal Processing: Image Communication",
      "SP · Signal Processing"
    ],
    "publisher": "Elsevier",
    "subjects": [
      "图像与信号",
      "计算机与AI",
      "图形与视觉"
    ],
    "layout": "审稿",
    "options": {
      "x": {
        "package": "elsarticle",
        "note": "review 选项提供宽行距，包含图像误差、实验协议和局限性段落。可在文档开头切换预印稿模式。",
        "source": "https://ctan.org/pkg/elsarticle",
        "id": "jr-review",
        "engine": "pdflatex",
        "guide": "https://www.elsevier.com/en-gb/researcher/author/policies-and-guidelines/latex-instructions"
      }
    }
  },
  {
    "key": "jr-jmlr",
    "title": "JMLR · 机器学习",
    "kind": "journal",
    "city": "",
    "alias": "JMLR · Journal of Machine Learning Research",
    "venues": [
      "JMLR · Journal of Machine Learning Research"
    ],
    "publisher": "JMLR",
    "subjects": [
      "计算机与AI"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "jmlr",
        "note": "使用 TeX Live 的 jmlr 文档类演示学习任务、指标和验证集。投稿前核对期刊当前提供的样式文件。",
        "source": "https://ctan.org/pkg/jmlr",
        "id": "jr-jmlr",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "bit",
    "classRepo": "https://github.com/BITNP/BIThesis",
    "title": "北京理工大学",
    "alias": "北理工 BIT",
    "city": "北京",
    "kind": "school",
    "options": {
      "b": {
        "package": "bithesis",
        "source": "https://ctan.org/pkg/bithesis",
        "note": "本科毕业设计与研究生学位论文。示例未附单独的校名图片，请按学院要求补充。",
        "id": "bit-bachelor"
      },
      "m": {
        "package": "bithesis",
        "source": "https://ctan.org/pkg/bithesis",
        "note": "本科毕业设计与研究生学位论文。示例未附单独的校名图片，请按学院要求补充。",
        "id": "bit-master"
      },
      "d": {
        "package": "bithesis",
        "source": "https://ctan.org/pkg/bithesis",
        "note": "本科毕业设计与研究生学位论文。示例未附单独的校名图片，请按学院要求补充。",
        "id": "bit-doctor"
      }
    }
  },
  {
    "key": "hust",
    "classRepo": "https://github.com/hust-latex/hustthesis",
    "title": "华中科技大学",
    "alias": "华科 华科大 HUST",
    "city": "武汉",
    "kind": "school",
    "options": {
      "m": {
        "package": "hustthesis",
        "source": "https://ctan.org/pkg/hustthesis",
        "note": "面向硕博的学术学位示例，含中英文题名、学科和导师配置。",
        "id": "hust-master"
      },
      "d": {
        "package": "hustthesis",
        "source": "https://ctan.org/pkg/hustthesis",
        "note": "面向硕博的学术学位示例，含中英文题名、学科和导师配置。",
        "id": "hust-doctor"
      }
    }
  },
  {
    "key": "xmu",
    "classRepo": "https://github.com/CamuseCao/XMU-thesis",
    "title": "厦门大学",
    "alias": "厦大 XMU",
    "city": "厦门",
    "kind": "school",
    "options": {
      "b": {
        "package": "xmuthesis",
        "source": "https://ctan.org/pkg/xmuthesis",
        "note": "封面区分本科和硕博，使用文档类随附的校名绘制宏包。",
        "id": "xmu-bachelor"
      },
      "m": {
        "package": "xmuthesis",
        "source": "https://ctan.org/pkg/xmuthesis",
        "note": "封面区分本科和硕博，使用文档类随附的校名绘制宏包。",
        "id": "xmu-master"
      },
      "d": {
        "package": "xmuthesis",
        "source": "https://ctan.org/pkg/xmuthesis",
        "note": "封面区分本科和硕博，使用文档类随附的校名绘制宏包。",
        "id": "xmu-doctor"
      }
    }
  },
  {
    "key": "nxu",
    "title": "宁夏大学",
    "alias": "宁大 NXU",
    "city": "银川",
    "kind": "school",
    "options": {
      "m": {
        "package": "nxuthesis",
        "source": "https://ctan.org/pkg/nxuthesis",
        "note": "研究生学位论文文档类，提供硕士和博士选项。"
      },
      "d": {
        "package": "nxuthesis",
        "source": "https://ctan.org/pkg/nxuthesis",
        "note": "研究生学位论文文档类，提供硕士和博士选项。"
      }
    }
  },
  {
    "key": "njust",
    "title": "南京理工大学",
    "alias": "南理工 NJUST",
    "city": "南京",
    "kind": "school",
    "options": {
      "b": {
        "package": "njustthesis",
        "source": "https://ctan.org/pkg/njustthesis",
        "note": "本科毕业设计说明书示例，适合参考封面和页眉设置。"
      }
    }
  },
  {
    "key": "zju",
    "title": "浙江大学",
    "alias": "浙大 ZJU",
    "city": "杭州",
    "kind": "school",
    "options": {
      "b": {
        "package": "zjuthesis",
        "source": "https://github.com/TheNetAdmin/zjuthesis",
        "note": "提供 Overleaf 专用发布包。打开 zjuthesis.tex，按手册选择学位与院系配置。",
        "download": "https://github.com/TheNetAdmin/zjuthesis/releases/download/v10.0.1/zjuthesis-v10.0.1-overleaf.zip"
      },
      "m": {
        "package": "zjuthesis",
        "source": "https://github.com/TheNetAdmin/zjuthesis",
        "note": "提供 Overleaf 专用发布包。打开 zjuthesis.tex，按手册选择学位与院系配置。",
        "download": "https://github.com/TheNetAdmin/zjuthesis/releases/download/v10.0.1/zjuthesis-v10.0.1-overleaf.zip"
      },
      "d": {
        "package": "zjuthesis",
        "source": "https://github.com/TheNetAdmin/zjuthesis",
        "note": "提供 Overleaf 专用发布包。打开 zjuthesis.tex，按手册选择学位与院系配置。",
        "download": "https://github.com/TheNetAdmin/zjuthesis/releases/download/v10.0.1/zjuthesis-v10.0.1-overleaf.zip"
      }
    }
  },
  {
    "key": "ustc",
    "title": "中国科学技术大学",
    "alias": "中科大 USTC",
    "city": "合肥",
    "kind": "school",
    "options": {
      "b": {
        "package": "ustcthesis",
        "source": "https://github.com/ustctug/ustcthesis",
        "note": "发布包内含 main.tex、ustcsetup.tex 和说明文档。请按所选学位修改配置。",
        "download": "https://github.com/ustctug/ustcthesis/releases/download/v5.1.1/ustcthesis-v5.1.1.zip"
      },
      "m": {
        "package": "ustcthesis",
        "source": "https://github.com/ustctug/ustcthesis",
        "note": "发布包内含 main.tex、ustcsetup.tex 和说明文档。请按所选学位修改配置。",
        "download": "https://github.com/ustctug/ustcthesis/releases/download/v5.1.1/ustcthesis-v5.1.1.zip"
      },
      "d": {
        "package": "ustcthesis",
        "source": "https://github.com/ustctug/ustcthesis",
        "note": "发布包内含 main.tex、ustcsetup.tex 和说明文档。请按所选学位修改配置。",
        "download": "https://github.com/ustctug/ustcthesis/releases/download/v5.1.1/ustcthesis-v5.1.1.zip"
      }
    }
  },
  {
    "key": "whu",
    "title": "武汉大学",
    "alias": "武大 WHU",
    "city": "武汉",
    "kind": "school",
    "options": {
      "b": {
        "package": "whu-thesis",
        "source": "https://github.com/whutug/whu-thesis",
        "note": "发布包内含 demo.tex、编译示例与使用手册。先在示例中选择学位。",
        "download": "https://github.com/whutug/whu-thesis/releases/download/v2.4.0/whuthesis.zip"
      },
      "m": {
        "package": "whu-thesis",
        "source": "https://github.com/whutug/whu-thesis",
        "note": "发布包内含 demo.tex、编译示例与使用手册。先在示例中选择学位。",
        "download": "https://github.com/whutug/whu-thesis/releases/download/v2.4.0/whuthesis.zip"
      },
      "d": {
        "package": "whu-thesis",
        "source": "https://github.com/whutug/whu-thesis",
        "note": "发布包内含 demo.tex、编译示例与使用手册。先在示例中选择学位。",
        "download": "https://github.com/whutug/whu-thesis/releases/download/v2.4.0/whuthesis.zip"
      }
    }
  },
  {
    "key": "hit",
    "title": "哈尔滨工业大学",
    "alias": "哈工大 HIT",
    "city": "哈尔滨",
    "kind": "school",
    "options": {
      "b": {
        "package": "hithesis",
        "source": "https://github.com/hithesis/hithesis",
        "note": "下载按钮对应哈尔滨校区中文版本。深圳、威海校区请到项目发布页选择对应版本。",
        "download": "https://github.com/hithesis/hithesis/releases/download/v3.2a/chinese-harbin-bachelor.zip"
      },
      "m": {
        "package": "hithesis",
        "source": "https://github.com/hithesis/hithesis",
        "note": "下载按钮对应哈尔滨校区中文版本。深圳、威海校区请到项目发布页选择对应版本。",
        "download": "https://github.com/hithesis/hithesis/releases/download/v3.2a/chinese-harbin-master.zip"
      },
      "d": {
        "package": "hithesis",
        "source": "https://github.com/hithesis/hithesis",
        "note": "下载按钮对应哈尔滨校区中文版本。深圳、威海校区请到项目发布页选择对应版本。",
        "download": "https://github.com/hithesis/hithesis/releases/download/v3.2a/chinese-harbin-doctor.zip"
      }
    }
  },
  {
    "key": "ucas",
    "title": "中国科学院大学",
    "alias": "国科大 中科院 UCAS",
    "city": "北京",
    "kind": "school",
    "options": {
      "b": {
        "package": "ucasthesis",
        "source": "https://github.com/mohuangrui/ucasthesis",
        "note": "主文件 Thesis.tex，分章管理。下载为上游发布版本，使用前对照仓库近期更新。",
        "download": "https://github.com/mohuangrui/ucasthesis/releases/download/v1.0/ucasthesis-1.0.zip"
      },
      "m": {
        "package": "ucasthesis",
        "source": "https://github.com/mohuangrui/ucasthesis",
        "note": "主文件 Thesis.tex，分章管理。下载为上游发布版本，使用前对照仓库近期更新。",
        "download": "https://github.com/mohuangrui/ucasthesis/releases/download/v1.0/ucasthesis-1.0.zip"
      },
      "d": {
        "package": "ucasthesis",
        "source": "https://github.com/mohuangrui/ucasthesis",
        "note": "主文件 Thesis.tex，分章管理。下载为上游发布版本，使用前对照仓库近期更新。",
        "download": "https://github.com/mohuangrui/ucasthesis/releases/download/v1.0/ucasthesis-1.0.zip"
      }
    }
  },
  {
    "key": "sustech",
    "title": "南方科技大学",
    "alias": "南科大 SUSTech",
    "city": "深圳",
    "kind": "school",
    "options": {
      "b": {
        "package": "sustechthesis",
        "source": "https://github.com/SUSTech-CRA/sustech-master-thesis",
        "note": "本科与研究生分包。硕博使用共用工程，请在配置中选择学位。",
        "download": "https://github.com/SUSTech-CRA/sustech-master-thesis/releases/download/v1.5.1/sustech-thesis-undergraduate-v1.5.1.zip"
      },
      "m": {
        "package": "sustechthesis",
        "source": "https://github.com/SUSTech-CRA/sustech-master-thesis",
        "note": "本科与研究生分包。硕博使用共用工程，请在配置中选择学位。",
        "download": "https://github.com/SUSTech-CRA/sustech-master-thesis/releases/download/v1.5.1/sustech-thesis-graduate-v1.5.1.zip"
      },
      "d": {
        "package": "sustechthesis",
        "source": "https://github.com/SUSTech-CRA/sustech-master-thesis",
        "note": "本科与研究生分包。硕博使用共用工程，请在配置中选择学位。",
        "download": "https://github.com/SUSTech-CRA/sustech-master-thesis/releases/download/v1.5.1/sustech-thesis-graduate-v1.5.1.zip"
      }
    }
  },
  {
    "key": "ruc",
    "title": "中国人民大学",
    "alias": "人大 RUC",
    "city": "北京",
    "kind": "school",
    "options": {
      "b": {
        "package": "RUC Thesis",
        "source": "https://github.com/GH1995/RUC-thesis-template-for-LaTeX",
        "note": "区分本科、学硕、专硕和博士，从文档类选项切换。"
      },
      "m": {
        "package": "RUC Thesis",
        "source": "https://github.com/GH1995/RUC-thesis-template-for-LaTeX",
        "note": "区分本科、学硕、专硕和博士，从文档类选项切换。"
      },
      "d": {
        "package": "RUC Thesis",
        "source": "https://github.com/GH1995/RUC-thesis-template-for-LaTeX",
        "note": "区分本科、学硕、专硕和博士，从文档类选项切换。"
      }
    }
  },
  {
    "key": "buaa",
    "title": "北京航空航天大学",
    "alias": "北航 BUAA",
    "city": "北京",
    "kind": "school",
    "options": {
      "b": {
        "package": "BUAAthesis",
        "source": "https://github.com/BHOSC/BUAAthesis",
        "note": "项目提供三个学位的示例。使用前请核对所在学院的最新格式。"
      },
      "m": {
        "package": "BUAAthesis",
        "source": "https://github.com/BHOSC/BUAAthesis",
        "note": "项目提供三个学位的示例。使用前请核对所在学院的最新格式。"
      },
      "d": {
        "package": "BUAAthesis",
        "source": "https://github.com/BHOSC/BUAAthesis",
        "note": "项目提供三个学位的示例。使用前请核对所在学院的最新格式。"
      }
    }
  },
  {
    "key": "uestc",
    "title": "电子科技大学",
    "alias": "成电 UESTC",
    "city": "成都",
    "kind": "school",
    "options": {
      "b": {
        "package": "UESTCthesis",
        "source": "https://github.com/shifujun/UESTCthesis",
        "note": "项目分别说明本科、各类硕士与博士的使用方法。"
      },
      "m": {
        "package": "UESTCthesis",
        "source": "https://github.com/shifujun/UESTCthesis",
        "note": "项目分别说明本科、各类硕士与博士的使用方法。"
      },
      "d": {
        "package": "UESTCthesis",
        "source": "https://github.com/shifujun/UESTCthesis",
        "note": "项目分别说明本科、各类硕士与博士的使用方法。"
      }
    }
  },
  {
    "key": "cqu",
    "title": "重庆大学",
    "alias": "重大 CQU",
    "city": "重庆",
    "kind": "school",
    "options": {
      "b": {
        "package": "CQUThesis",
        "source": "https://ctan.org/pkg/cquthesis",
        "note": "支持本科、硕士和博士。上游版本较早，使用前请逐项核对规范。"
      },
      "m": {
        "package": "CQUThesis",
        "source": "https://ctan.org/pkg/cquthesis",
        "note": "支持本科、硕士和博士。上游版本较早，使用前请逐项核对规范。"
      },
      "d": {
        "package": "CQUThesis",
        "source": "https://ctan.org/pkg/cquthesis",
        "note": "支持本科、硕士和博士。上游版本较早，使用前请逐项核对规范。"
      }
    }
  },
  {
    "key": "xjtu",
    "title": "西安交通大学",
    "alias": "西交 西交大 XJTU",
    "city": "西安",
    "kind": "school",
    "options": {
      "b": {
        "package": "XJTU Thesis",
        "source": "https://github.com/bbrroo321/XJTU_LaTeX_2026",
        "note": "面向 2026 届本科毕业设计的排版示例。"
      },
      "m": {
        "package": "XJTU-thesis",
        "source": "https://github.com/obster-y/XJTU-thesis",
        "note": "维护者说明尚未跟进 2025 年的格式变更。该历史项目只适合参考。"
      },
      "d": {
        "package": "XJTU-thesis",
        "source": "https://github.com/obster-y/XJTU-thesis",
        "note": "维护者说明尚未跟进 2025 年的格式变更。该历史项目只适合参考。"
      }
    }
  },
  {
    "key": "xdu",
    "title": "西安电子科技大学",
    "alias": "西电 XDU",
    "city": "西安",
    "kind": "school",
    "options": {
      "b": {
        "package": "xduthesis",
        "source": "https://ctan.org/pkg/xduthesis",
        "note": "提供本科、学硕、专硕和博士主文件。历史版本仅供参考。"
      },
      "m": {
        "package": "xduthesis",
        "source": "https://ctan.org/pkg/xduthesis",
        "note": "提供本科、学硕、专硕和博士主文件。历史版本仅供参考。"
      },
      "d": {
        "package": "xduthesis",
        "source": "https://ctan.org/pkg/xduthesis",
        "note": "提供本科、学硕、专硕和博士主文件。历史版本仅供参考。"
      }
    }
  },
  {
    "key": "nwafu",
    "title": "西北农林科技大学",
    "alias": "西农 NWAFU",
    "city": "杨凌",
    "kind": "school",
    "options": {
      "b": {
        "package": "nwafuthesis",
        "source": "https://ctan.org/pkg/nwafuthesis",
        "note": "本科毕业论文与研究生学位论文。需按上游说明准备校名图形资源。"
      },
      "m": {
        "package": "nwafuthesis",
        "source": "https://ctan.org/pkg/nwafuthesis",
        "note": "本科毕业论文与研究生学位论文。需按上游说明准备校名图形资源。"
      },
      "d": {
        "package": "nwafuthesis",
        "source": "https://ctan.org/pkg/nwafuthesis",
        "note": "本科毕业论文与研究生学位论文。需按上游说明准备校名图形资源。"
      }
    }
  },
  {
    "key": "sht",
    "title": "上海科技大学",
    "alias": "上科大 ShanghaiTech",
    "city": "上海",
    "kind": "school",
    "options": {
      "b": {
        "package": "shtthesis",
        "source": "https://ctan.org/pkg/shtthesis",
        "note": "文档类支持本科和研究生学位，校徽需按项目说明另行配置。"
      },
      "m": {
        "package": "shtthesis",
        "source": "https://ctan.org/pkg/shtthesis",
        "note": "文档类支持本科和研究生学位，校徽需按项目说明另行配置。"
      },
      "d": {
        "package": "shtthesis",
        "source": "https://ctan.org/pkg/shtthesis",
        "note": "文档类支持本科和研究生学位，校徽需按项目说明另行配置。"
      }
    }
  },
  {
    "key": "hdu",
    "title": "杭州电子科技大学",
    "alias": "杭电 HDU",
    "city": "杭州",
    "kind": "school",
    "options": {
      "b": {
        "package": "hduthesis",
        "source": "https://ctan.org/pkg/hduthesis",
        "note": "提供本科与硕士示例，包括 bachelor、mphil 两种入口。"
      },
      "m": {
        "package": "hduthesis",
        "source": "https://ctan.org/pkg/hduthesis",
        "note": "提供本科与硕士示例，包括 bachelor、mphil 两种入口。"
      }
    }
  },
  {
    "key": "bjfu",
    "title": "北京林业大学",
    "alias": "北林 BJFU",
    "city": "北京",
    "kind": "school",
    "options": {
      "b": {
        "package": "bjfuthesis",
        "source": "https://ctan.org/pkg/bjfuthesis",
        "note": "本科毕业论文与设计示例，请查阅 CTAN 文档类手册。"
      }
    }
  },
  {
    "key": "seu",
    "title": "东南大学",
    "alias": "东大 SEU",
    "city": "南京",
    "kind": "school",
    "options": {
      "b": {
        "package": "SEUThesis",
        "source": "https://github.com/seucs/seuthesis",
        "note": "本科版由社区维护。硕博版单独链接到 seuthesix。"
      },
      "m": {
        "package": "seuthesix",
        "source": "https://ctan.org/pkg/seuthesix",
        "note": "区分学术硕士、工程硕士和博士，按学位选择文档类选项。"
      },
      "d": {
        "package": "seuthesix",
        "source": "https://ctan.org/pkg/seuthesix",
        "note": "区分学术硕士、工程硕士和博士，按学位选择文档类选项。"
      }
    }
  },
  {
    "key": "tju",
    "title": "天津大学",
    "alias": "天大 TJU",
    "city": "天津",
    "kind": "school",
    "options": {
      "b": {
        "package": "TJU Thesis",
        "source": "https://github.com/twtstudio/TJUThesisLatexTemplate",
        "note": "本科毕业论文模板，仓库列出历次格式调整。"
      },
      "m": {
        "package": "tjuthesis",
        "source": "https://github.com/haimingz/tjuthesis",
        "note": "依据 2021 年修订的硕博格式规定编写，使用前核对最新要求。"
      },
      "d": {
        "package": "tjuthesis",
        "source": "https://github.com/haimingz/tjuthesis",
        "note": "依据 2021 年修订的硕博格式规定编写，使用前核对最新要求。"
      }
    }
  },
  {
    "key": "nku",
    "title": "南开大学",
    "alias": "南开 NKU",
    "city": "天津",
    "kind": "school",
    "options": {
      "m": {
        "package": "NKThesis",
        "source": "https://github.com/NewFuture/NKThesis",
        "note": "研究生论文社区项目，请先查阅版本与维护说明。"
      },
      "d": {
        "package": "NKThesis",
        "source": "https://github.com/NewFuture/NKThesis",
        "note": "研究生论文社区项目，请先查阅版本与维护说明。"
      }
    }
  },
  {
    "key": "tongji",
    "title": "同济大学",
    "alias": "同济 Tongji",
    "city": "上海",
    "kind": "school",
    "options": {
      "b": {
        "package": "Tongji Thesis",
        "source": "https://github.com/SXKDZ/tongjithesis",
        "note": "本科毕业设计与论文示例，使用前请对照所在学院的要求。"
      },
      "m": {
        "package": "TongjiThesis",
        "source": "https://github.com/marquistj13/TongjiThesis",
        "note": "硕博士学位论文排版示例，先检查所需字体。"
      },
      "d": {
        "package": "TongjiThesis",
        "source": "https://github.com/marquistj13/TongjiThesis",
        "note": "硕博士学位论文排版示例，先检查所需字体。"
      }
    }
  },
  {
    "key": "bupt",
    "title": "北京邮电大学",
    "alias": "北邮 BUPT",
    "city": "北京",
    "kind": "school",
    "options": {
      "b": {
        "package": "BUPT Thesis",
        "source": "https://github.com/jackfiled/BUPTBachelorThesis",
        "note": "按 2025 届本科指导手册整理的社区模板。"
      },
      "m": {
        "package": "BUPT Graduate",
        "source": "https://github.com/csjjfu/BUPTGraduateThesisLatexTemplate",
        "note": "按 2024 年硕博格式整理，含中英文封面。"
      },
      "d": {
        "package": "BUPT Graduate",
        "source": "https://github.com/csjjfu/BUPTGraduateThesisLatexTemplate",
        "note": "按 2024 年硕博格式整理，含中英文封面。"
      }
    }
  },
  {
    "key": "scut",
    "title": "华南理工大学",
    "alias": "华工 SCUT",
    "city": "广州",
    "kind": "school",
    "options": {
      "b": {
        "package": "SCUT Thesis",
        "source": "https://github.com/FeatherRed/scut-latex-2026",
        "note": "本科 2026 届适配版，封面、原创性声明需另行核对。"
      },
      "m": {
        "package": "SCUT Thesis",
        "source": "https://github.com/zhaoxi-scut/scut_thesis_template",
        "note": "硕士与博士选项可切换，按仓库说明选择论文版本。"
      },
      "d": {
        "package": "SCUT Thesis",
        "source": "https://github.com/zhaoxi-scut/scut_thesis_template",
        "note": "硕士与博士选项可切换，按仓库说明选择论文版本。"
      }
    }
  },
  {
    "key": "npu",
    "title": "西北工业大学",
    "alias": "西工大 西北工大 NPU NWPU",
    "city": "西安",
    "kind": "school",
    "options": {
      "b": {
        "package": "NPU Thesis",
        "source": "https://github.com/polossk/LaTeX-Template-For-NPU-Thesis",
        "note": "本科毕业设计论文文档类及示例。"
      },
      "m": {
        "package": "NPU Thesis",
        "source": "https://github.com/RowanSu/NPU-Thesis-LaTeX-Template",
        "note": "硕博模板，可选择学术、专业学位及盲审版本。"
      },
      "d": {
        "package": "NPU Thesis",
        "source": "https://github.com/RowanSu/NPU-Thesis-LaTeX-Template",
        "note": "硕博模板，可选择学术、专业学位及盲审版本。"
      }
    }
  },
  {
    "key": "sdu",
    "title": "山东大学",
    "alias": "山大 SDU",
    "city": "济南",
    "kind": "school",
    "options": {
      "b": {
        "package": "SDU Thesis",
        "source": "https://github.com/Karcen/sdu-undergrad-thesis-latex",
        "note": "本科毕业论文与设计的社区模板。"
      },
      "m": {
        "package": "SDU Thesis",
        "source": "https://github.com/cnDelbert/SDU_thesis_template_for_postgraduate",
        "note": "研究生论文模板，针对理工科学位调整。"
      },
      "d": {
        "package": "SDU Thesis",
        "source": "https://github.com/cnDelbert/SDU_thesis_template_for_postgraduate",
        "note": "研究生论文模板，针对理工科学位调整。"
      }
    }
  },
  {
    "key": "scu",
    "title": "四川大学",
    "alias": "川大 SCU",
    "city": "成都",
    "kind": "school",
    "options": {
      "b": {
        "package": "SCU Thesis",
        "source": "https://github.com/wodex1nhaoIeng/SCU_undergraduate_thesis_template_2025",
        "note": "本科生毕业论文社区示例，使用前核对学院要求。"
      }
    }
  },
  {
    "key": "jlu",
    "title": "吉林大学",
    "alias": "吉大 JLU",
    "city": "长春",
    "kind": "school",
    "options": {
      "b": {
        "package": "JLU Thesis",
        "source": "https://github.com/OceanPresentChao/JLU-SE-Thesis-Template",
        "note": "软件学院 2024 年本科模板，其他学院应单独核对。"
      },
      "m": {
        "package": "JLUThesis2020",
        "source": "https://github.com/maxuewei2/JLUThesis2020",
        "note": "区分学硕、专硕和博士装订版本，适合参考排版结构。"
      },
      "d": {
        "package": "JLUThesis2020",
        "source": "https://github.com/maxuewei2/JLUThesis2020",
        "note": "区分学硕、专硕和博士装订版本，适合参考排版结构。"
      }
    }
  },
  {
    "key": "dut",
    "title": "大连理工大学",
    "alias": "大工 DUT DLUT",
    "city": "大连",
    "kind": "school",
    "options": {
      "b": {
        "package": "DUT Thesis",
        "source": "https://github.com/Anplus/DUT-Bachelor-Thesis-Latex-Template",
        "note": "本科毕业设计与论文模板。"
      },
      "m": {
        "package": "DLUT Thesis",
        "source": "https://github.com/01xz/dlut-thesis",
        "note": "硕士学位论文社区模板。"
      },
      "d": {
        "package": "DLUTThesis",
        "source": "https://github.com/Khaos/DLUTThesis",
        "note": "博士学位论文模板，含绘图相关宏包。"
      }
    }
  },
  {
    "key": "ecnu",
    "title": "华东师范大学",
    "alias": "华东师大 ECNU",
    "city": "上海",
    "kind": "school",
    "options": {
      "b": {
        "package": "ECNU Thesis",
        "source": "https://github.com/YijunYuan/ECNU-Undergraduate-LaTeX",
        "note": "本科历史项目，作者注明已停止维护，供参考。"
      },
      "m": {
        "package": "ECNU Thesis",
        "source": "https://github.com/ddusen/ecnu-master-thesis-template",
        "note": "2022 年硕士论文示例，使用前需核对最新规范。"
      }
    }
  },
  {
    "key": "ecust",
    "title": "华东理工大学",
    "alias": "华理 ECUST",
    "city": "上海",
    "kind": "school",
    "options": {
      "m": {
        "package": "ECUST Thesis",
        "source": "https://github.com/blanche07/ecust-master-thesis-latex",
        "note": "硕士学位论文项目，推荐 XeLaTeX，使用 BibLaTeX 管理文献。"
      }
    }
  },
  {
    "key": "exam",
    "title": "中学试卷",
    "kind": "exam",
    "city": "",
    "alias": "试卷 期末 教师 exam paper",
    "options": {
      "x": {
        "id": "exam",
        "noUpstream": true,
        "package": "Ayaka Leaf",
        "note": "适用于中学各学科单元测验、期中期末试卷排版，内置选择、填空、解答三种题型版式，带左侧密封线与阅卷评分表，替换题目即可使用。"
      }
    }
  },
  {
    "key": "answersheet",
    "title": "高中答题卡",
    "kind": "exam",
    "city": "",
    "alias": "高中 答题卡 answer sheet",
    "options": {
      "x": {
        "id": "answersheet",
        "noUpstream": true,
        "package": "Ayaka Leaf",
        "note": "与「中学试卷」配套的答题卡：准考证号涂点区、客观题填涂区与主观题作答框齐备，左侧带密封线与条形码粘贴处，改题号数量即可用于任意学科。"
      }
    }
  },
  {
    "key": "thesis",
    "title": "本科毕设",
    "kind": "thesis",
    "city": "",
    "alias": "本科 毕业论文 学位 论文 thesis",
    "options": {
      "x": {
        "id": "thesis",
        "noUpstream": true,
        "package": "Ayaka Leaf",
        "note": "面向本科毕业设计（论文）撰写：封面、摘要、目录、分章正文、GB/T 7714 参考文献与致谢一应俱全，章节文件独立存放便于多人协作。"
      }
    }
  },
  {
    "key": "journal",
    "title": "国内期刊投稿",
    "kind": "journal",
    "city": "",
    "alias": "期刊 发表 paper journal 双栏 中图分类号 中文期刊",
    "options": {
      "x": {
        "id": "journal",
        "noUpstream": true,
        "package": "Ayaka Leaf",
        "note": "国内科技期刊通用双栏版式：通栏标题作者摘要、关键词与中图分类号齐备，正文五号双栏，参考文献按 GB/T 7714 著录，投稿前按目标期刊简则微调即可。",
        "engine": "xelatex"
      }
    },
    "publisher": "Ayaka Leaf",
    "subjects": [
      "中文期刊",
      "工程技术"
    ],
    "layout": "双栏",
    "venues": []
  },
  {
    "key": "contest",
    "title": "竞赛报告",
    "kind": "contest",
    "city": "",
    "alias": "竞赛 数模 建模 contest",
    "options": {
      "x": {
        "id": "contest",
        "noUpstream": true,
        "package": "Ayaka Leaf",
        "note": "数学建模等学科竞赛报告模板：独立摘要页、问题重述、模型假设、符号说明、模型建立与求解、模型评价与附录代码，符合通行评审版式。"
      }
    }
  },
  {
    "key": "jr-cgf",
    "title": "Computer Graphics Forum",
    "kind": "journal",
    "city": "",
    "alias": "CGF · Computer Graphics Forum",
    "venues": [
      "CGF · Computer Graphics Forum"
    ],
    "publisher": "Eurographics",
    "subjects": [
      "图形与视觉"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "egpubl",
        "note": "Eurographics 的 CGF 发布包。初投稿可从 EGauthorGuidelines-cgf-sub.tex 开始，勿误选 fin 终稿。",
        "source": "https://www.eg.org/wp/eurographics-publications/guidelines/",
        "download": "https://www.eg.org/wp/wp-content/uploads/2024/12/egPublStyle-cgf.zip",
        "guide": "https://www.eg.org/wp/eurographics-publications/guidelines/preparing-and-submitting-a-paper/"
      }
    }
  },
  {
    "key": "jr-siims",
    "title": "SIAM · 成像与动力系统",
    "kind": "journal",
    "city": "",
    "alias": "SIIMS · SIAM Journal on Imaging Sciences SIADS · SIAM Journal on Applied Dynamical Systems",
    "venues": [
      "SIIMS · SIAM Journal on Imaging Sciences",
      "SIADS · SIAM Journal on Applied Dynamical Systems"
    ],
    "publisher": "SIAM",
    "subjects": [
      "图像与信号",
      "数学与统计",
      "图形与视觉"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "SIAM Multimedia",
        "note": "SIIMS 的作者指南推荐多媒体宏包。链接指向 SIAM 在 Overleaf 的在线期刊示例，版本较早，请先核对下方投稿指南。",
        "source": "https://www.overleaf.com/latex/templates/template-for-siam-online-only-journals/zsntjqvxdqgp",
        "guide": "https://epubs.siam.org/siims/instructions-for-authors"
      }
    }
  },
  {
    "key": "jr-sn",
    "title": "Springer Nature · 期刊论文",
    "kind": "journal",
    "city": "",
    "alias": "TVC · The Visual Computer CVM · Computational Visual Media IJCV · International Journal of Computer Vision MVA · Machine Vision and Applications JSC · Journal of Scientific Computing Numerische Mathematik Mathematical Programming Machine Learning Neural Computing and Applications Journal of Mathematical Imaging and Vision Scientific Reports Nature Communications",
    "venues": [
      "TVC · The Visual Computer",
      "CVM · Computational Visual Media",
      "IJCV · International Journal of Computer Vision",
      "MVA · Machine Vision and Applications",
      "JSC · Journal of Scientific Computing",
      "Numerische Mathematik",
      "Mathematical Programming",
      "Machine Learning",
      "Neural Computing and Applications",
      "Journal of Mathematical Imaging and Vision",
      "Scientific Reports",
      "Nature Communications"
    ],
    "publisher": "Springer Nature",
    "subjects": [
      "图形与视觉",
      "图像与信号",
      "计算机与AI",
      "数学与统计",
      "化学与生命",
      "物理与天文"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "sn-jnl",
        "note": "出版方的模板包，以 sn-article.tex 为入口。按具体期刊指南选择引文样式、审稿行距和匿名设置。",
        "source": "https://www.springernature.com/gp/authors/campaigns/latex-author-support",
        "download": "https://cms-resources.apps.public.k8s.springernature.io/springer-cms/rest/v1/content/18782940/data/v12"
      }
    }
  },
  {
    "key": "jr-ams",
    "title": "AMS · 数学论文",
    "kind": "journal",
    "city": "",
    "alias": "JAMS · Journal of the American Mathematical Society PAMS · Proceedings of the American Mathematical Society TAMS · Transactions of the American Mathematical Society MCOM · Mathematics of Computation",
    "venues": [
      "JAMS · Journal of the American Mathematical Society",
      "PAMS · Proceedings of the American Mathematical Society",
      "TAMS · Transactions of the American Mathematical Society",
      "MCOM · Mathematics of Computation"
    ],
    "publisher": "AMS",
    "subjects": [
      "数学与统计"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "amsart",
        "note": "使用 amsart，含数学主题分类、命题、证明、公式交叉引用和参考文献。",
        "source": "https://ctan.org/pkg/amscls",
        "id": "jr-ams",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-zhimg",
    "title": "中文图像处理 · 实验论文",
    "kind": "journal",
    "city": "",
    "alias": "图像恢复 图像分析 计算机视觉 工程期刊",
    "venues": [
      "图像恢复 图像分析 计算机视觉 工程期刊"
    ],
    "publisher": "Ayaka Leaf",
    "subjects": [
      "中文期刊",
      "图像与信号"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "ctexart",
        "note": "含双语摘要、图像误差、消融对比表和示意图。自主编写的通用框架，需按刊物要求调整。",
        "source": "https://ctan.org/pkg/ctex",
        "id": "jr-zhimg",
        "noUpstream": true,
        "engine": "xelatex"
      }
    }
  },
  {
    "key": "jr-cjc",
    "title": "计算机学报",
    "kind": "journal",
    "city": "",
    "alias": "CJC · Chinese Journal of Computers",
    "venues": [
      "CJC · Chinese Journal of Computers"
    ],
    "publisher": "中文期刊",
    "subjects": [
      "中文期刊",
      "计算机与AI"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "CJC",
        "note": "中文期刊社区示例，使用 XeLaTeX 编译。注意中文字体及匿名投稿要求。",
        "source": "https://www.overleaf.com/latex/templates/latextemplet-cjc-xelatex/ybmmymncrrmw"
      }
    }
  },
  {
    "key": "jr-acmreview",
    "title": "ACM · 匿名审稿",
    "kind": "journal",
    "city": "",
    "alias": "TOG · ACM Transactions on Graphics TOMM · ACM Transactions on Multimedia Computing, Communications, and Applications TIST · ACM Transactions on Intelligent Systems and Technology TOIS · ACM Transactions on Information Systems TAP · ACM Transactions on Applied Perception",
    "venues": [
      "TOG · ACM Transactions on Graphics",
      "TOMM · ACM Transactions on Multimedia Computing, Communications, and Applications",
      "TIST · ACM Transactions on Intelligent Systems and Technology",
      "TOIS · ACM Transactions on Information Systems",
      "TAP · ACM Transactions on Applied Perception"
    ],
    "publisher": "ACM",
    "subjects": [
      "计算机与AI",
      "图形与视觉"
    ],
    "layout": "审稿",
    "options": {
      "x": {
        "package": "acmart",
        "note": "manuscript、review、anonymous 选项。匿名模式不会替你清理正文、附录和文件中的身份信息。",
        "source": "https://ctan.org/pkg/acmart",
        "id": "jr-acmreview",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-casdc",
    "title": "Elsevier CAS · 双栏",
    "kind": "journal",
    "city": "",
    "alias": "KBS · Knowledge-Based Systems ESWA · Expert Systems with Applications INS · Information Sciences ASC · Applied Soft Computing Neurocomputing NN · Neural Networks",
    "venues": [
      "KBS · Knowledge-Based Systems",
      "ESWA · Expert Systems with Applications",
      "INS · Information Sciences",
      "ASC · Applied Soft Computing",
      "Neurocomputing",
      "NN · Neural Networks"
    ],
    "publisher": "Elsevier",
    "subjects": [
      "计算机与AI",
      "图像与信号",
      "工程技术"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "cas-dc",
        "note": "示例使用 CAS 双栏类，含机构信息和关键词。仅在目标刊接受 CAS 版式时采用。",
        "source": "https://ctan.org/pkg/els-cas-templates",
        "id": "jr-casdc",
        "engine": "pdflatex",
        "guide": "https://www.elsevier.com/en-gb/researcher/author/policies-and-guidelines/latex-instructions"
      }
    }
  },
  {
    "key": "jr-casc",
    "title": "Elsevier CAS · 单栏",
    "kind": "journal",
    "city": "",
    "alias": "AMC · Applied Mathematics and Computation AMM · Applied Mathematical Modelling JComputAppMath · Journal of Computational and Applied Mathematics CMA · Computers & Mathematics with Applications EJOR · European Journal of Operational Research",
    "venues": [
      "AMC · Applied Mathematics and Computation",
      "AMM · Applied Mathematical Modelling",
      "JComputAppMath · Journal of Computational and Applied Mathematics",
      "CMA · Computers & Mathematics with Applications",
      "EJOR · European Journal of Operational Research"
    ],
    "publisher": "Elsevier",
    "subjects": [
      "数学与统计",
      "工程技术",
      "计算机与AI"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "cas-sc",
        "note": "单栏数学排版，适合展示递推式与收敛条件。仅在目标刊接受 CAS 版式时采用。",
        "source": "https://ctan.org/pkg/els-cas-templates",
        "id": "jr-casc",
        "engine": "pdflatex",
        "guide": "https://www.elsevier.com/en-gb/researcher/author/policies-and-guidelines/latex-instructions"
      }
    }
  },
  {
    "key": "jr-toms",
    "title": "ACM TOMS · 数学软件",
    "kind": "journal",
    "city": "",
    "alias": "TOMS · ACM Transactions on Mathematical Software",
    "venues": [
      "TOMS · ACM Transactions on Mathematical Software"
    ],
    "publisher": "ACM",
    "subjects": [
      "计算机与AI",
      "数学与统计"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "acmart",
        "note": "acmsmall 版式，展示误差界、算法和复现实验的组织方式。",
        "source": "https://ctan.org/pkg/acmart",
        "id": "jr-toms",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-letter",
    "title": "IEEE · 短文通信",
    "kind": "journal",
    "city": "",
    "alias": "SPL · IEEE Signal Processing Letters LSP · IEEE Signal Processing Letters WCL · IEEE Wireless Communications Letters CL · IEEE Communications Letters",
    "venues": [
      "SPL · IEEE Signal Processing Letters",
      "LSP · IEEE Signal Processing Letters",
      "WCL · IEEE Wireless Communications Letters",
      "CL · IEEE Communications Letters"
    ],
    "publisher": "IEEE",
    "subjects": [
      "图像与信号",
      "工程技术"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "IEEEtran",
        "note": "IEEEtran 的 technote 紧凑示例，适合起草简短技术报告。实际栏目和篇幅以对应期刊为准。",
        "source": "https://ctan.org/pkg/ieeetran",
        "id": "jr-letter",
        "engine": "pdflatex",
        "guide": "https://journals.ieeeauthorcenter.ieee.org/create-your-ieee-journal-article/authoring-tools-and-templates/tools-for-ieee-authors/ieee-article-templates/"
      }
    }
  },
  {
    "key": "jr-csur",
    "title": "ACM CSUR · 综述",
    "kind": "journal",
    "city": "",
    "alias": "CSUR · ACM Computing Surveys",
    "venues": [
      "CSUR · ACM Computing Surveys"
    ],
    "publisher": "ACM",
    "subjects": [
      "计算机与AI"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "acmart",
        "note": "使用 acmlarge 版式，演示综述的检索范围、筛选规则与方法对照表。",
        "source": "https://ctan.org/pkg/acmart",
        "id": "jr-csur",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-elsdc",
    "title": "Elsevier · 5p 双栏",
    "kind": "journal",
    "city": "",
    "alias": "Measurement Sensors and Actuators A: Physical Applied Surface Science Optics Communications Optik",
    "venues": [
      "Measurement",
      "Sensors and Actuators A: Physical",
      "Applied Surface Science",
      "Optics Communications",
      "Optik"
    ],
    "publisher": "Elsevier",
    "subjects": [
      "工程技术",
      "物理与天文",
      "化学与生命"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "elsarticle",
        "note": "5p 双栏排版预览，适合检查窄栏的公式、图题和表格。初投稿请按作者指南选择格式。",
        "source": "https://ctan.org/pkg/elsarticle",
        "id": "jr-elsdc",
        "engine": "pdflatex",
        "guide": "https://www.elsevier.com/en-gb/researcher/author/policies-and-guidelines/latex-instructions"
      }
    }
  },
  {
    "key": "jr-aom",
    "title": "Annals of Mathematics",
    "kind": "journal",
    "city": "",
    "alias": "Ann. Math. · Annals of Mathematics",
    "venues": [
      "Ann. Math. · Annals of Mathematics"
    ],
    "publisher": "数学年刊",
    "subjects": [
      "数学与统计"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "aomart",
        "note": "用 aomart 排版数学年刊风格的短证明，示例给出命题、推导和收敛界。",
        "source": "https://ctan.org/pkg/aomart",
        "id": "jr-aom",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-cjs",
    "title": "Canadian Journal of Statistics",
    "kind": "journal",
    "city": "",
    "alias": "CJS · Canadian Journal of Statistics",
    "venues": [
      "CJS · Canadian Journal of Statistics"
    ],
    "publisher": "SSC",
    "subjects": [
      "数学与统计"
    ],
    "layout": "审稿",
    "options": {
      "x": {
        "package": "cjs-rcs-article",
        "note": "使用 cjs-rcs-article 排版统计论文。按期刊要求准备英文和法文摘要。",
        "source": "https://ctan.org/pkg/cjs-rcs-article",
        "id": "jr-cjs",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-prl",
    "title": "Physical Review Letters",
    "kind": "journal",
    "city": "",
    "alias": "PRL · Physical Review Letters",
    "venues": [
      "PRL · Physical Review Letters"
    ],
    "publisher": "APS",
    "subjects": [
      "物理与天文"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "revtex4-2",
        "note": "REVTeX 4.2 的 aps、prl、reprint 版式，演示短篇物理论文与误差传播。",
        "source": "https://ctan.org/pkg/revtex",
        "id": "jr-prl",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-prb",
    "title": "Physical Review · 全文",
    "kind": "journal",
    "city": "",
    "alias": "PRB · Physical Review B PRA · Physical Review A PRC · Physical Review C PRD · Physical Review D PRE · Physical Review E PRX · Physical Review X",
    "venues": [
      "PRB · Physical Review B",
      "PRA · Physical Review A",
      "PRC · Physical Review C",
      "PRD · Physical Review D",
      "PRE · Physical Review E",
      "PRX · Physical Review X"
    ],
    "publisher": "APS",
    "subjects": [
      "物理与天文"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "revtex4-2",
        "note": "默认 prb，按目标刊调整期刊代码。演示分节、图表及附录位置。",
        "source": "https://ctan.org/pkg/revtex",
        "id": "jr-prb",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-aps",
    "title": "APS · 预印稿",
    "kind": "journal",
    "city": "",
    "alias": "PRA · Physical Review A PRB · Physical Review B PRL · Physical Review Letters PRX · Physical Review X",
    "venues": [
      "PRA · Physical Review A",
      "PRB · Physical Review B",
      "PRL · Physical Review Letters",
      "PRX · Physical Review X"
    ],
    "publisher": "APS",
    "subjects": [
      "物理与天文"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "revtex4-2",
        "note": "preprint 单栏宽行距，适合审阅公式和批注。默认使用 pra。",
        "source": "https://ctan.org/pkg/revtex",
        "id": "jr-aps",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-aip",
    "title": "AIP · 应用物理",
    "kind": "journal",
    "city": "",
    "alias": "APL · Applied Physics Letters JAP · Journal of Applied Physics JCP · The Journal of Chemical Physics Chaos PoF · Physics of Fluids",
    "venues": [
      "APL · Applied Physics Letters",
      "JAP · Journal of Applied Physics",
      "JCP · The Journal of Chemical Physics",
      "Chaos",
      "PoF · Physics of Fluids"
    ],
    "publisher": "AIP",
    "subjects": [
      "物理与天文",
      "工程技术",
      "化学与生命"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "revtex4-2",
        "note": "REVTeX 4.2 的 aip、apl、reprint 选项，包含单位、误差模型和结果表。改投时切换期刊代码。",
        "source": "https://ctan.org/pkg/revtex",
        "id": "jr-aip",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-jps",
    "title": "JPSJ · 物理学",
    "kind": "journal",
    "city": "",
    "alias": "JPSJ · Journal of the Physical Society of Japan",
    "venues": [
      "JPSJ · Journal of the Physical Society of Japan"
    ],
    "publisher": "JPSJ",
    "subjects": [
      "物理与天文"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "jpsj2",
        "note": "演示 JPSJ 的作者、机构、摘要、关键词和测量结果版式。",
        "source": "https://ctan.org/pkg/jpsj",
        "id": "jr-jps",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-aas",
    "title": "AAS · 天体物理",
    "kind": "journal",
    "city": "",
    "alias": "ApJ · The Astrophysical Journal ApJL · The Astrophysical Journal Letters ApJS · The Astrophysical Journal Supplement Series AJ · The Astronomical Journal PSJ · The Planetary Science Journal",
    "venues": [
      "ApJ · The Astrophysical Journal",
      "ApJL · The Astrophysical Journal Letters",
      "ApJS · The Astrophysical Journal Supplement Series",
      "AJ · The Astronomical Journal",
      "PSJ · The Planetary Science Journal"
    ],
    "publisher": "AAS",
    "subjects": [
      "物理与天文"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "aastex701",
        "note": "AASTeX 7.0.1 双栏演示，含观测单位、作者邮箱与观测误差表。",
        "source": "https://ctan.org/pkg/aastex",
        "id": "jr-aas",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-mnras",
    "title": "MNRAS · 天文学",
    "kind": "journal",
    "city": "",
    "alias": "MNRAS · Monthly Notices of the Royal Astronomical Society",
    "venues": [
      "MNRAS · Monthly Notices of the Royal Astronomical Society"
    ],
    "publisher": "RAS",
    "subjects": [
      "物理与天文"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "mnras",
        "note": "含短标题、作者缩写、天文关键词、数据可用性段落及页码引用。",
        "source": "https://ctan.org/pkg/mnras",
        "id": "jr-mnras",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-quantum",
    "title": "Quantum · 量子科学",
    "kind": "journal",
    "city": "",
    "alias": "Quantum · Quantum Journal",
    "venues": [
      "Quantum · Quantum Journal"
    ],
    "publisher": "Quantum",
    "subjects": [
      "物理与天文"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "quantumarticle",
        "note": "使用 quantumarticle 演示信号测量与噪声分析，含可编辑的矢量图。",
        "source": "https://ctan.org/pkg/quantumarticle",
        "id": "jr-quantum",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-acs",
    "title": "ACS · 化学研究论文",
    "kind": "journal",
    "city": "",
    "alias": "JACS · Journal of the American Chemical Society Analytical Chemistry ACS Nano Langmuir Inorganic Chemistry",
    "venues": [
      "JACS · Journal of the American Chemical Society",
      "Analytical Chemistry",
      "ACS Nano",
      "Langmuir",
      "Inorganic Chemistry"
    ],
    "publisher": "ACS",
    "subjects": [
      "化学与生命"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "achemso",
        "note": "achemso 研究论文示例，预设 jacsat，含化学测量与材料可用性说明。根据期刊切换 journal 代码。",
        "source": "https://ctan.org/pkg/achemso",
        "id": "jr-acs",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-acslet",
    "title": "ACS · 化学快报",
    "kind": "journal",
    "city": "",
    "alias": "Organic Letters ACS Photonics Nano Letters",
    "venues": [
      "Organic Letters",
      "ACS Photonics",
      "Nano Letters"
    ],
    "publisher": "ACS",
    "subjects": [
      "化学与生命"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "achemso",
        "note": "预设 orlef7 和 communication 类型，含合成步骤与测量不确定度示例。",
        "source": "https://ctan.org/pkg/achemso",
        "id": "jr-acslet",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-oup",
    "title": "Oxford · 当代版式",
    "kind": "journal",
    "city": "",
    "alias": "Bioinformatics Bioinformatics Advances NAR · Nucleic Acids Research Biostatistics",
    "venues": [
      "Bioinformatics",
      "Bioinformatics Advances",
      "NAR · Nucleic Acids Research",
      "Biostatistics"
    ],
    "publisher": "OUP",
    "subjects": [
      "化学与生命",
      "数学与统计",
      "计算机与AI"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "oup-authoring-template",
        "note": "OUP contemporary、large 版式，演示研究设计、机构信息和可复现性声明。核对适用刊物及文献样式。",
        "source": "https://ctan.org/pkg/oup-authoring-template",
        "id": "jr-oup",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-apa",
    "title": "APA 7 · 心理学手稿",
    "kind": "journal",
    "city": "",
    "alias": "心理学 · APA Style Behavioral Science",
    "venues": [
      "心理学 · APA Style",
      "Behavioral Science"
    ],
    "publisher": "APA",
    "subjects": [
      "社科与心理"
    ],
    "layout": "审稿",
    "options": {
      "x": {
        "package": "apa7",
        "note": "man 选项演示标题页、作者信息、摘要、实验设计与伦理说明。请按期刊细则补充作者声明。",
        "source": "https://ctan.org/pkg/apa7",
        "id": "jr-apa",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-apaj",
    "title": "APA 7 · 期刊排版",
    "kind": "journal",
    "city": "",
    "alias": "心理学 · APA Style Behavioral Science",
    "venues": [
      "心理学 · APA Style",
      "Behavioral Science"
    ],
    "publisher": "APA",
    "subjects": [
      "社科与心理"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "apa7",
        "note": "jou 双栏预览，方便检查实验设计、统计量和表格在窄栏中的可读性。",
        "source": "https://ctan.org/pkg/apa7",
        "id": "jr-apaj",
        "engine": "pdflatex"
      }
    }
  },
  {
    "key": "jr-zhmath",
    "title": "中文数学 · 定理与证明",
    "kind": "journal",
    "city": "",
    "alias": "数学期刊 数值分析 数学论文",
    "venues": [
      "数学期刊 数值分析 数学论文"
    ],
    "publisher": "Ayaka Leaf",
    "subjects": [
      "中文期刊",
      "数学与统计"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "ctexart",
        "note": "含中英文题名、定理编号、证明、误差界和文献。自主编写的通用框架，需按刊物要求调整。",
        "source": "https://ctan.org/pkg/ctex",
        "id": "jr-zhmath",
        "noUpstream": true,
        "engine": "xelatex"
      }
    }
  },
  {
    "key": "jr-zhreview",
    "title": "中文综述 · 方法对比",
    "kind": "journal",
    "city": "",
    "alias": "文献综述 系统综述 计算机 人工智能",
    "venues": [
      "文献综述 系统综述 计算机 人工智能"
    ],
    "publisher": "Ayaka Leaf",
    "subjects": [
      "中文期刊",
      "计算机与AI"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "ctexart",
        "note": "含文献检索策略、筛选条件、分类对照表和局限性。自主编写的通用框架，需按刊物要求调整。",
        "source": "https://ctan.org/pkg/ctex",
        "id": "jr-zhreview",
        "noUpstream": true,
        "engine": "xelatex"
      }
    }
  },
  {
    "key": "jr-siam",
    "title": "SIAM · 应用与计算数学",
    "kind": "journal",
    "city": "",
    "alias": "SISC · SIAM Journal on Scientific Computing SINUM · SIAM Journal on Numerical Analysis SIOPT · SIAM Journal on Optimization SIMAX · SIAM Journal on Matrix Analysis and Applications SIAP · SIAM Journal on Applied Mathematics SIMA · SIAM Journal on Mathematical Analysis MMS · Multiscale Modeling and Simulation",
    "venues": [
      "SISC · SIAM Journal on Scientific Computing",
      "SINUM · SIAM Journal on Numerical Analysis",
      "SIOPT · SIAM Journal on Optimization",
      "SIMAX · SIAM Journal on Matrix Analysis and Applications",
      "SIAP · SIAM Journal on Applied Mathematics",
      "SIMA · SIAM Journal on Mathematical Analysis",
      "MMS · Multiscale Modeling and Simulation"
    ],
    "publisher": "SIAM",
    "subjects": [
      "数学与统计"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "siamart",
        "note": "SIAM 的标准期刊示例，含独立补充材料。Overleaf 示例版本较早，正式投稿请从作者指南核对宏包。",
        "source": "https://www.overleaf.com/latex/templates/template-for-siam-journals/cbbdwqgfhrkd",
        "guide": "https://epubs.siam.org/preparing-manuscript"
      }
    }
  },
  {
    "key": "jr-access",
    "title": "IEEE Access",
    "kind": "journal",
    "city": "",
    "alias": "IEEE Access",
    "venues": [
      "IEEE Access"
    ],
    "publisher": "IEEE",
    "subjects": [
      "工程技术",
      "计算机与AI",
      "图像与信号"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "IEEE Access",
        "note": "专用排版示例，包含作者、摘要、关键词及个人简介。下载前检查最新版本。",
        "source": "https://www.overleaf.com/latex/templates/ieee-access-latex-template/cdxrhtbjgszv",
        "guide": "https://journals.ieeeauthorcenter.ieee.org/create-your-ieee-journal-article/authoring-tools-and-templates/tools-for-ieee-authors/ieee-article-templates/"
      }
    }
  },
  {
    "key": "jr-wj",
    "title": "Wiley · NJD 第五版",
    "kind": "journal",
    "city": "",
    "alias": "Wiley New Journal Design",
    "venues": [
      "Wiley New Journal Design"
    ],
    "publisher": "Wiley",
    "subjects": [
      "工程技术",
      "数学与统计",
      "化学与生命"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "NJD v5",
        "note": "用于采用 Wiley NJD 版式的期刊。按期刊要求选择参考文献及栏目。",
        "source": "https://www.overleaf.com/latex/templates/wiley-new-journal-design-version-5-njd-v5/nrvzqjmwtrdw"
      }
    }
  },
  {
    "key": "jr-mdpi",
    "title": "MDPI · 研究论文",
    "kind": "journal",
    "city": "",
    "alias": "Sensors Remote Sensing Applied Sciences Mathematics Electronics Algorithms Symmetry Entropy Biomolecules Journal of Imaging",
    "venues": [
      "Sensors",
      "Remote Sensing",
      "Applied Sciences",
      "Mathematics",
      "Electronics",
      "Algorithms",
      "Symmetry",
      "Entropy",
      "Biomolecules",
      "Journal of Imaging"
    ],
    "publisher": "MDPI",
    "subjects": [
      "工程技术",
      "图像与信号",
      "计算机与AI",
      "数学与统计",
      "化学与生命"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "MDPI",
        "note": "在主文件中修改期刊代码、作者单位和声明项，保留 Definitions 目录。",
        "source": "https://www.overleaf.com/latex/templates/mdpi-article-template/fcpwsspfzsph"
      }
    }
  },
  {
    "key": "jr-optica",
    "title": "Optica · 光学与成像",
    "kind": "journal",
    "city": "",
    "alias": "Optics Express Optics Letters Applied Optics JOSA A · Journal of the Optical Society of America A JOSA B · Journal of the Optical Society of America B Biomedical Optics Express",
    "venues": [
      "Optics Express",
      "Optics Letters",
      "Applied Optics",
      "JOSA A · Journal of the Optical Society of America A",
      "JOSA B · Journal of the Optical Society of America B",
      "Biomedical Optics Express"
    ],
    "publisher": "Optica",
    "subjects": [
      "图像与信号",
      "物理与天文",
      "工程技术"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "Optica",
        "note": "Optica Publishing Group 通用稿件示例。请核对目标刊和文章类型。",
        "source": "https://www.overleaf.com/latex/templates/universal-manuscript-template-for-optica-publishing-group-journals/ybkgndgdxpzy"
      }
    }
  },
  {
    "key": "jr-front",
    "title": "Frontiers · 研究论文",
    "kind": "journal",
    "city": "",
    "alias": "Frontiers in Neuroscience Frontiers in Psychology Frontiers in Artificial Intelligence Frontiers in Bioinformatics",
    "venues": [
      "Frontiers in Neuroscience",
      "Frontiers in Psychology",
      "Frontiers in Artificial Intelligence",
      "Frontiers in Bioinformatics"
    ],
    "publisher": "Frontiers",
    "subjects": [
      "化学与生命",
      "计算机与AI",
      "社科与心理"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "Frontiers",
        "note": "包含正文和补充材料示例，使用前核对分刊的参考文献格式。",
        "source": "https://www.overleaf.com/latex/templates/template-for-frontiers-journal/bksdwvxrvypb"
      }
    }
  },
  {
    "key": "jr-science",
    "title": "Science · 期刊系列",
    "kind": "journal",
    "city": "",
    "alias": "Science Science Advances Science Robotics Science Translational Medicine Science Immunology Science Signaling",
    "venues": [
      "Science",
      "Science Advances",
      "Science Robotics",
      "Science Translational Medicine",
      "Science Immunology",
      "Science Signaling"
    ],
    "publisher": "AAAS",
    "subjects": [
      "物理与天文",
      "化学与生命",
      "工程技术"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "Science",
        "note": "Science 系列投稿示例，检查各刊的主文、图题与补充材料要求。",
        "source": "https://www.overleaf.com/latex/templates/latex-template-for-science-family-journals/kjytmmfyxthd"
      }
    }
  },
  {
    "key": "jr-plos",
    "title": "PLOS · 研究论文",
    "kind": "journal",
    "city": "",
    "alias": "PLOS ONE PLOS Biology PLOS Genetics PLOS Computational Biology PLOS Pathogens",
    "venues": [
      "PLOS ONE",
      "PLOS Biology",
      "PLOS Genetics",
      "PLOS Computational Biology",
      "PLOS Pathogens"
    ],
    "publisher": "PLOS",
    "subjects": [
      "化学与生命"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "PLOS",
        "note": "开放获取期刊写作示例。按目标刊检查图表提交方式与数据声明。",
        "source": "https://www.overleaf.com/latex/templates/latex-template-for-plos-public-library-of-science-articles/wdmgcwzgvhnn"
      }
    }
  },
  {
    "key": "jr-iop",
    "title": "IOP · 物理期刊",
    "kind": "journal",
    "city": "",
    "alias": "Inverse Problems Physics in Medicine and Biology Journal of Physics A: Mathematical and Theoretical Journal of Optics Nanotechnology",
    "venues": [
      "Inverse Problems",
      "Physics in Medicine and Biology",
      "Journal of Physics A: Mathematical and Theoretical",
      "Journal of Optics",
      "Nanotechnology"
    ],
    "publisher": "IOP",
    "subjects": [
      "物理与天文",
      "工程技术",
      "图像与信号"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "IOP",
        "note": "参考 IOP 期刊 LaTeX 写作样例，按目标刊说明确认文档类版本。",
        "source": "https://www.overleaf.com/latex/templates/template-for-iop-publishing-journals/dbftskdgszdz"
      }
    }
  },
  {
    "key": "jr-pnas",
    "title": "PNAS · 数学论文",
    "kind": "journal",
    "city": "",
    "alias": "PNAS · Proceedings of the National Academy of Sciences",
    "venues": [
      "PNAS · Proceedings of the National Academy of Sciences"
    ],
    "publisher": "PNAS",
    "subjects": [
      "数学与统计"
    ],
    "layout": "单栏",
    "options": {
      "x": {
        "package": "PNAS",
        "note": "PNAS 的数学论文单栏版，包含可在 Overleaf 打开的示例工程。",
        "source": "https://www.overleaf.com/latex/templates/pnas-latex-template-for-preparing-single-column-mathematics-articles-on-overleaf-2023/drfxwmkrtdhr"
      }
    }
  },
  {
    "key": "jr-tf",
    "title": "Taylor & Francis · Interact",
    "kind": "journal",
    "city": "",
    "alias": "Taylor & Francis · APA",
    "venues": [
      "Taylor & Francis · APA"
    ],
    "publisher": "Taylor & Francis",
    "subjects": [
      "社科与心理",
      "数学与统计"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "Interact",
        "note": "Interact 布局配 APA 引文样式，适用于有相应格式要求的刊物。",
        "source": "https://www.overleaf.com/latex/templates/taylor-and-francis-latex-template-for-authors-interact-layout-plus-apa-reference-style/jqhskrsqqzfz"
      }
    }
  },
  {
    "key": "jr-sage",
    "title": "SAGE · 期刊论文",
    "kind": "journal",
    "city": "",
    "alias": "SAGE Publications",
    "venues": [
      "SAGE Publications"
    ],
    "publisher": "SAGE",
    "subjects": [
      "社科与心理",
      "工程技术"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "SAGE",
        "note": "演示 SAGE 期刊的作者信息、正文和文献样式。",
        "source": "https://www.overleaf.com/latex/templates/a-demonstration-of-the-latex2e-class-file-for-sage-publications/jcdyknyjrkzb"
      }
    }
  },
  {
    "key": "jr-jos",
    "title": "软件学报",
    "kind": "journal",
    "city": "",
    "alias": "JoS · Journal of Software",
    "venues": [
      "JoS · Journal of Software"
    ],
    "publisher": "中文期刊",
    "subjects": [
      "中文期刊",
      "计算机与AI"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "JoS",
        "note": "社区维护的 LaTeX 工程。下载后先阅读仓库说明，再按期刊官网调整。",
        "source": "https://github.com/VansWaston/software-journal-LaTex-Template"
      }
    }
  },
  {
    "key": "jr-scis",
    "title": "中国科学 · 信息科学（英文）",
    "kind": "journal",
    "city": "",
    "alias": "SCIS · Science China Information Sciences",
    "venues": [
      "SCIS · Science China Information Sciences"
    ],
    "publisher": "Science China",
    "subjects": [
      "计算机与AI",
      "工程技术"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "SCIS",
        "note": "英文刊社区维护示例，适配 Overleaf。中文刊投稿请另查作者指南。",
        "source": "https://www.overleaf.com/latex/templates/scis-template-stable-for-overleaf/sskfqbpbzjkg"
      }
    }
  },
  {
    "key": "jr-acta",
    "title": "物理学报",
    "kind": "journal",
    "city": "",
    "alias": "物理学报 · Acta Physica Sinica",
    "venues": [
      "物理学报 · Acta Physica Sinica"
    ],
    "publisher": "中文期刊",
    "subjects": [
      "中文期刊",
      "物理与天文"
    ],
    "layout": "通用",
    "options": {
      "x": {
        "package": "Acta Phys. Sin.",
        "note": "中文论文排版示例，使用前检查字体、英文摘要与参考文献要求。",
        "source": "https://www.overleaf.com/latex/templates/wu-li-xue-bao-mo-ban-acta-physica-sinica/xcnxsgjrdfnb"
      }
    }
  },
  {
    "key": "jr-jthu",
    "title": "清华大学学报（自然科学版）",
    "kind": "journal",
    "city": "",
    "alias": "JTHU · Journal of Tsinghua University (Science and Technology)",
    "venues": [
      "JTHU · Journal of Tsinghua University (Science and Technology)"
    ],
    "publisher": "中文期刊",
    "subjects": [
      "中文期刊",
      "工程技术"
    ],
    "layout": "双栏",
    "options": {
      "x": {
        "package": "JTHU-ST",
        "note": "非官方期刊论文示例。该条目面向期刊投稿，学位论文请到高校索引查找。",
        "source": "https://www.overleaf.com/latex/templates/jthu-st-journal-of-tsinghua-university-unofficial-latex-template/hbthswjhhxbb"
      }
    }
  }
];
