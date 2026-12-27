// 只处理用户在项目页下载的单个源码包。同步、MCP、历史版本和多项目下载仍使用原始字节。
;(function () {
  'use strict'
  const maxArchive = 256 * 1024 * 1024
  const maxSource = 8 * 1024 * 1024

  function shortName(name, id) {
    const title = name.replace(/\.zip$/i, '').replace(/[\\/:*?"<>|\x00-\x1f]/g, '_').replace(/[. ]+$/, '')
    const chars = Array.from(title)
    return (chars.length > 48 ? chars.slice(0, 36).join('') + '-' + id.slice(-8) : title || id) + '-portable.zip'
  }

  async function convert(zip) {
    const files = Object.values(zip.files).filter(f => !f.dir)
    const names = new Map()
    let size = 0
    for (const file of files) {
      if (file.unsafeOriginalName && file.unsafeOriginalName !== file.name ||
          /(^\/|\\|^[a-z]:|(^|\/)\.\.(\/|$))/i.test(file.name)) throw Error('路径不安全')
      size += file._data.uncompressedSize
      if (size > maxArchive * 2) throw Error('解压后文件过大')
      const key = file.name.toLowerCase()
      names.set(key, names.has(key) ? null : file.name)
    }
    const sources = files.filter(f => /\.tex$/i.test(f.name))
    if (!sources.length) throw Error('没有 TeX 源码')
    const aliases = new Map(), roots = [], warnings = new Set()
    let fixed = 0, serial = 0, sourceBytes = 0
    function resolve(raw, source, graphic) {
      const original = raw.replace(/^"([^"]+)"$/, '$1')
      if (!original || /[#$%{}~^"\\]/.test(original) || original.startsWith('/')) return raw
      const path = original.replace(/^(\.\/)+/, '')
      const options = [path]
      if (graphic && !/\.(pdf|png|jpe?g|eps|mps|jbig2|jb2|bmp)$/i.test(path))
        options.push(...['.pdf', '.png', '.jpg', '.jpeg', '.eps'].map(ext => path + ext))
      if (!graphic && !/\.tex$/i.test(path)) options.push(path + '.tex')
      // 同名不同格式、重复文件名或宏生成的路径均不猜测。
      const matches = options.map(n => names.get(n.toLowerCase())).filter(Boolean)
      if (!matches.length && source.includes('/') && !path.includes('..')) {
        const dir = source.slice(0, source.lastIndexOf('/') + 1)
        matches.push(...options.map(n => names.get((dir + n).toLowerCase())).filter(Boolean))
      }
      if (matches.length !== 1) {
        if (!matches.length) warnings.add(source + '  ' + raw)
        return raw
      }
      let name = matches[0]
      if (graphic && (/[^\x21-\x7e]/.test(name) || name.length > 100) && /\.[a-z0-9]+$/i.test(name)) {
        if (!aliases.has(name)) {
          const ext = name.slice(name.lastIndexOf('.'))
          let target
          do { target = 'ayaka-img-' + (++serial) + ext } while (names.has(target.toLowerCase()))
          aliases.set(name, target)
        }
        name = aliases.get(name)
      }
      if (raw !== name) fixed++
      return name
    }

    for (const file of sources) {
      sourceBytes += file._data.uncompressedSize
      if (sourceBytes > maxSource) throw Error('源码过大')
      const data = await file.async('uint8array')
      const source = new TextDecoder('utf-8', { fatal: true, ignoreBOM: true }).decode(data)
      if (/^[ \t]*\\documentclass\b/m.test(source)) roots.push(file.name)
      // 保留注释、代码环境、动态路径及自定义图形搜索目录的原有语义。
      const custom = /\\(?:graphicspath|DeclareGraphicsExtensions|DeclareGraphicsRule|input@path)\b/.test(source)
      const figcell = /\\newcommand\s*\{\\figcell\}\[1\].*\\includegraphics.*\{#1\}/.test(source)
      const next = source.replace(/\\begin\{(verbatim\*?|lstlisting|minted|comment|filecontents\*?)\}[\s\S]*?\\end\{\1\}|\\verb\*?([^\w\s])[^\r\n]*?\2|\\%|%[^\r\n]*|(\\(includegraphics\*?|figcell|input)\s*(?:\[[^\]\r\n]*\]\s*)?\{)([^{}\r\n]+)\}/g,
        (all, env, verb, prefix, command, arg) => {
          if (!command || custom || command === 'figcell' && !figcell) return all
          return prefix + resolve(arg, file.name, command !== 'input') + '}'
        })
      if (next !== source) zip.file(file.name, next, { date: file.date, createFolders: false })
    }
    // 保留原文件，防止其他宏、附录或脚本仍使用原路径。
    let extra = 0
    for (const [from, to] of aliases) {
      const entry = zip.file(from)
      extra += entry._data.uncompressedSize
      if (extra > 48 * 1024 * 1024) throw Error('图片副本过大')
      zip.file(to, await entry.async('uint8array'), { date: entry.date, compression: 'STORE' })
    }
    const main = roots.length === 1 ? roots[0] : ''
    const info = [
      'Ayakaleaf · 便携源码包',
      '请将整个 ZIP 解压到较短的目录，保留子目录结构。不要直接在压缩包内打开 .tex。',
      '在解压根目录运行编译器。使用编辑器时，请将工作目录设为解压根目录。',
      '主文件候选 / Main file: ' + (roots.join(', ') || '请确认项目主文件'),
      'Use the same TeX engine and packages as the original project.',
      'Extract all files to a short path and compile from the project root.',
      '已调整的静态文件引用数: ' + fixed,
      ...Array.from(aliases, ([from, to]) => to + '  <-  ' + from),
    ]
    if (warnings.size) info.push('以下路径未能静态确认，已保留原写法，请结合宏和编译日志核对。', ...warnings)
    if (!names.has('ayaka-build.txt')) zip.file('AYAKA-BUILD.txt', '\ufeff' + info.join('\r\n') + '\r\n')
    return { main, fixed, aliases, warnings }
  }

  if (typeof window === 'undefined' && typeof module !== 'undefined' && module.exports) {
    module.exports = { convert, shortName }
    return
  }
  if (window.__ayakaPortableZip) return
  window.__ayakaPortableZip = true
  const script = document.currentScript
  const nonce = script.nonce
  const libUrl = script.src.replace('ayaka-portable-zip.js', 'ayaka-jszip.js')
  let lib, busy = false, notice
  function loadZip() {
    if (!lib) lib = new Promise((resolve, reject) => {
      const s = document.createElement('script')
      s.src = libUrl
      s.nonce = nonce
      s.onload = () => resolve(window.AyakaJSZip)
      s.onerror = reject
      document.head.appendChild(s)
    })
    return lib
  }
  function show(text, raw, delay) {
    if (notice) notice.remove()
    const div = document.createElement('div')
    notice = div
    div.setAttribute('role', 'status')
    div.style.cssText = 'position:fixed;bottom:24px;right:24px;z-index:2147483647;max-width:min(410px,90vw);background:#f4fbff;color:#124765;border:1px solid #a1d7f5;border-radius:10px;padding:16px 20px;font:14px/1.6 system-ui;box-shadow:0 4px 20px #00496e26'
    div.textContent = text
    if (raw) {
      const a = document.createElement('a')
      a.href = raw
      a.textContent = ' 下载原始 ZIP'
      a.style.color = '#006eae'
      div.appendChild(a)
    }
    document.body.appendChild(div)
    if (delay) setTimeout(() => div.remove(), delay)
  }
  function save(blob, name) {
    const a = document.createElement('a')
    a.href = URL.createObjectURL(blob)
    a.download = name
    document.body.appendChild(a)
    a.click()
    a.remove()
    setTimeout(() => URL.revokeObjectURL(a.href), 60000)
  }
  function project(raw) {
    const u = new URL(raw, location.href)
    if (u.origin !== location.origin || u.searchParams.has('ayaka-original')) return
    const m = /^\/project\/([a-f0-9]{24})\/download\/zip\/?$/i.exec(u.pathname)
    if (m) return { u, id: m[1] }
    const id = u.searchParams.get('project_ids')
    if (/^\/project\/download\/zip$/i.test(u.pathname) && /^[a-f0-9]{24}$/i.test(id)) {
      return { u: new URL('/project/' + id + '/download/zip', location.origin), id }
    }
  }
  async function download({ u, id }) {
    if (busy) return
    busy = true
    const raw = new URL(u)
    raw.searchParams.set('ayaka-original', '1')
    let blob, name = 'project-' + id.slice(-8) + '.zip'
    try {
      show('正在检查项目路径并整理便携 ZIP…')
      const shield = window.__ayakaDownloadShield
      const res = shield?.fetchAttachment
        ? await shield.fetchAttachment(u)
        : await fetch(u, { credentials: 'same-origin' })
      if (res.status === 403) throw Object.assign(Error('没有项目导出权限'), { status: 403 })
      if (res.status !== 200 || res.redirected || /text\/html/i.test(res.headers.get('Content-Type'))) throw Error('下载失败')
      const cd = res.headers.get('Content-Disposition') || ''
      const encoded = /filename\*=utf-8''([^;]+)/i.exec(cd)
      const plain = /filename="([^"]+)"/i.exec(cd)
      if (encoded) name = decodeURIComponent(encoded[1])
      else if (plain) name = plain[1]
      if (+res.headers.get('Content-Length') > maxArchive) throw Error('文件过大')
      // WebView2 和防护脚本未加载时直接读取原始响应。只允许 ZIP 进入原包回退。
      const archive = await res.blob()
      if (archive.size < 22 || await archive.slice(0, 2).text() !== 'PK') throw Error('无效的 ZIP 响应')
      blob = archive
      if (blob.size > maxArchive) throw Error('文件过大')
      const JSZip = await loadZip()
      const zip = await JSZip.loadAsync(blob)
      const result = await convert(zip)
      const out = await zip.generateAsync({ type: 'blob', compression: 'DEFLATE' })
      save(out, shortName(name, id))
      show('已导出便携 ZIP。请完整解压后从根目录编译' + (result.main ? ' ' + result.main : '') +
        (result.warnings.size ? '，部分路径请查看 AYAKA-BUILD.txt。' : '。'), raw.href, 16000)
    } catch (err) {
      if (err.status === 403) {
        show('导出 ZIP 需要项目编辑权限。', null, 10000)
      } else if (blob) {
        save(blob, name)
        show('无法整理此项目，已保留原始 ZIP。请完整解压后编译。', null, 10000)
      } else show('项目未能导出，请确认登录状态或使用原始下载。', raw.href, 18000)
    } finally { busy = false }
  }
  // 项目列表用 location.assign，编辑器用普通链接。Chromium 的 Location 方法不可重写。
  if (window.navigation) window.navigation.addEventListener('navigate', e => {
    if (!e.cancelable || e.formData || e.defaultPrevented) return
    const target = project(e.destination.url)
    if (target) { e.preventDefault(); download(target) }
  })
  window.addEventListener('click', e => {
    if (e.button || e.defaultPrevented || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return
    const a = e.target.closest && e.target.closest('a[href]')
    const target = a && project(a.href)
    if (target) { e.preventDefault(); e.stopImmediatePropagation(); download(target) }
  }, true)
})()
