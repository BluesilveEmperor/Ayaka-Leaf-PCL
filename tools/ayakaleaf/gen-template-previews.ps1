# 用 XeLaTeX + Poppler 生成真实首页。只处理受信任的内置模板，不在 content/ 中产生构建文件。
# 执行完成后运行 build-templates.ps1，把预览连同原始项目打包。
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$xelatex = (Get-Command xelatex -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$renderer = (Get-Command pdftoppm -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$templates = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'templates') -Directory
$build = [System.IO.Directory]::CreateTempSubdirectory('ayaka-previews-')
try {
    foreach ($template in $templates) {
        $meta = Get-Content -LiteralPath (Join-Path $template.FullName 'template.json') -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($meta.engine -ne 'xelatex' -or $meta.entry -ne 'main.tex') {
            throw "未支持的编译配置 $($template.Name)"
        }
        $dir = Join-Path $build.FullName $template.Name
        Copy-Item -LiteralPath (Join-Path $template.FullName 'content') -Destination $dir -Recurse
        Push-Location -LiteralPath $dir
        try {
            # 与 Linux 镜像使用相同的 Fandol 字体，二次编译使交叉引用与 TikZ 定位生效。
            foreach ($pass in 1, 2) {
                $log = & $xelatex -no-shell-escape -interaction=nonstopmode -halt-on-error -file-line-error -jobname=main '\PassOptionsToClass{fontset=fandol}{ctexart}\input{main.tex}' 2>&1
                if ($LASTEXITCODE -ne 0) {
                    throw "$($template.Name) XeLaTeX ($pass) failed. $($log | Select-Object -Last 16 | Out-String)"
                }
            }
            & $renderer -f 1 -l 1 -singlefile -scale-to 1440 -png main.pdf preview
            if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath 'preview.png')) {
                throw "无法渲染 $($template.Name) 首页"
            }
            Write-Host "$($template.Name) $($log | Select-String 'Output written')"
        } finally {
            Pop-Location
        }
    }
    foreach ($template in $templates) {
        Copy-Item -LiteralPath (Join-Path $build.FullName "$($template.Name)/preview.png") -Destination $template.FullName -Force
    }
} finally {
    $tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
    if ($build.Parent.FullName.TrimEnd('\','/') -eq $tempRoot.TrimEnd('\','/') -and $build.Name -like 'ayaka-previews-*') {
        Remove-Item -LiteralPath $build.FullName -Recurse -Force
    }
}
