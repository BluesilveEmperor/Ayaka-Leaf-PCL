/*
 * Ayakaleaf 下载防护（浏览器通用版）
 * ---------------------------------------------------------------------------
 * 由启动器部署进容器（/overleaf/services/web/public/ayaka-download-shield.js），
 * 经 nginx sub_filter 注入所有 HTML 页面，配合 server 级 nginx location：
 *   location ^~ /ayaka-view/ { rewrite ^/ayaka-view(/.*)$ $1.pdf break;
 *     proxy_pass http://127.0.0.1:8080; proxy_hide_header Content-Type;
 *     add_header Content-Type text/plain always; }
 * （代理 clsi-nginx 还原真实路径的同时屏蔽响应的 application/pdf MIME——
 *  IDM 等扩展经 webRequest 按响应 Content-Type 嗅探 fetch/XHR 并弹捕获，
 *  仅去 URL 扩展名不够）
 *
 * IDM 等下载工具的浏览器扩展有三个捕获入口，逐一封堵：
 *   1. 编译预览 PDF：实际地址为 build 产物
 *      /project/:id/user/:uid/build/:bid/output/output.pdf。
 *      pdfViewer=pdfjs 时由 pdf.js 经自己的 fetch/XHR 拉取——已全局改写
 *      window.fetch 与 XMLHttpRequest.open，一律重定向到无扩展名、
 *      MIME 屏蔽的别名 /ayaka-view/...（保留完整真实路径，nginx 还原，
 *      响应字节一致）；pdfViewer=native 时前端 <iframe src="...output.pdf">
 *      ——改写为脚本内 fetch 别名地址 → blob: URL 内嵌渲染（无 .pdf 网络
 *      请求、无导航/下载项，扩展无从感知），fetch 失败回落原始地址保底渲染。
 *   2. 点击 / 跳转 / 弹窗打开下载地址（源码 ZIP、编译 PDF 等）—— 改写为
 *      fetch + showSaveFilePicker 直写磁盘（File System Access API，
 *      完全不经过浏览器下载管理器，扩展无从感知）；不支持的浏览器回落
 *      blob 下载（扩展对 blob: URL 同样难以接管）。
 *   3. 修饰键（Ctrl/Shift/Alt/⌘）+ 点击不拦截，保留手动走下载工具的通道。
 *
 * /project/.../build/.../output/output.pdf 是编译预览。
 * /download/project/... 和源码 ZIP 必须由 web 按当前会话校验项目权限。
 *
 * WebView2 工作台跳过：内嵌环境没有浏览器扩展，无需防护。
 */

(() => {
  'use strict'

  // WebView2 工作台环境：无浏览器扩展，无需防护
  if (window.chrome && window.chrome.webview) return
  if (window.__ayakaDownloadShield) return
  window.__ayakaDownloadShield = { fetchAttachment: fetchAttachment }

  // 并发去重：同一地址在下载完成（或失败）前不重复发起
  var inFlight = {}

  function toAbsolute(raw) {
    try {
      return new URL(String(raw), window.location.href)
    } catch (e) {
      return null
    }
  }

  var previewPath = /^\/project\/[0-9a-f]+\/(?:user\/[0-9a-f]+\/)?build\/[0-9a-f-]+\/output\/output\.pdf$/i
  var pdfPath = /^\/download\/project\/([0-9a-f]{24})\/build\/([0-9a-f-]+)\/output\/((?:cached\/)?output)\.pdf$/i
  var zipPath = /^\/project\/([0-9a-f]{24})\/download\/zip\/?$/i

  // 只有编译预览走 clsi。web 下载地址即使以 /output/output.pdf 结尾也需要登录态。
  function kindOf(u) {
    if (u.origin !== window.location.origin || !/^https?:$/.test(u.protocol)) return ''
    if (u.searchParams.get('download') === 'true' || u.searchParams.get('popupDownload') === 'true') return 'attachment'
    if (previewPath.test(u.pathname)) return 'preview'
    if (u.pathname.indexOf('/download/') >= 0) return 'attachment'
    if (/\.zip$/i.test(u.pathname)) return 'attachment'
    return ''
  }

  // 预览 PDF 的无扩展名别名：路径去掉 .pdf（防下载扩展按扩展名/关键字匹配
  // URL），由 nginx location /ayaka-view/ 代理还原真实路径并屏蔽响应的
  // application/pdf Content-Type（防扩展经 webRequest 按响应 MIME 嗅探捕获）
  function toAlias(u) {
    return '/ayaka-view' + u.pathname.replace(/\.pdf$/i, '') + (u.search || '')
  }

  function exportUrl(u) {
    var path = u.pathname.toLowerCase()
    var pdf = pdfPath.exec(path)
    if (pdf) return '/ayaka-export/pdf/' + pdf[1] + '/' + pdf[2] + '/' + pdf[3] + u.search
    var zip = zipPath.exec(path)
    if (zip) return '/ayaka-export/source/' + zip[1] + u.search
    if (path === '/project/download/zip') return '/ayaka-export/sources' + u.search
    if (previewPath.test(u.pathname)) return toAlias(u)
    return null
  }

  // 取少量字节验证格式，保留原始流供大文件直接写盘。HTTP 204 也会令 res.ok 为 true。
  async function checkSignature(res, signature) {
    var reader = res.clone().body.getReader()
    var offset = 0
    try {
      while (offset < signature.length) {
        var chunk = await reader.read()
        if (chunk.done) throw Error('下载内容为空或不完整')
        for (var byte of chunk.value) {
          if (byte !== signature.charCodeAt(offset)) throw Error('下载内容与文件格式不符')
          offset++
          if (offset === signature.length) return
        }
      }
    } finally {
      reader.cancel().catch(function () {})
    }
  }

  async function fetchAttachment(u) {
    var alias = exportUrl(u)
    var res = await window.fetch(alias || u.href, { credentials: 'same-origin' })
    if (alias && res.status === 403) throw Object.assign(Error('没有项目导出权限'), { status: 403 })
    if (!res.ok || !res.body) throw Error('下载失败（HTTP ' + res.status + '）')
    if (!alias) return res
    if (res.status !== 200 || res.redirected || /text\/html/i.test(res.headers.get('Content-Type'))) {
      throw Error('下载失败（HTTP ' + res.status + '）')
    }
    var pdf = /\.pdf$/i.test(u.pathname)
    await checkSignature(res, pdf ? '%PDF-' : 'PK')
    var headers = new Headers(res.headers)
    headers.set('Content-Type', pdf ? 'application/pdf' : 'application/zip')
    var disposition = headers.get('X-Ayaka-Disposition')
    if (disposition) headers.set('Content-Disposition', disposition)
    return new Response(res.body, { headers: headers })
  }

  // 元素当前占用的 blob: URL（替换/清理用）
  var previewBlobs = new WeakMap()

  // 预览 PDF 的 blob 内嵌装载：fetch 别名地址（URL 无 .pdf、响应无 PDF MIME）
  // → 显式按 application/pdf 构建 blob: URL → 经 apply 渲染到元素；
  // fetch 失败回落原始地址保底渲染
  function loadPreviewBlob(el, apply, u) {
    window
      .fetch(toAlias(u), { credentials: 'same-origin' })
      .then(function (res) {
        if (!res.ok) throw new Error('HTTP ' + res.status)
        return res.arrayBuffer()
      })
      .then(function (buf) {
        var prev = previewBlobs.get(el)
        var url = URL.createObjectURL(new Blob([buf], { type: 'application/pdf' }))
        previewBlobs.set(el, url)
        apply(url)
        if (prev) {
          // 延迟回收：确认新 blob 已完成渲染后再释放旧的
          window.setTimeout(function () {
            URL.revokeObjectURL(prev)
          }, 5000)
        }
      })
      .catch(function () {
        apply(u.href)
      })
  }

  // 预览地址的同步改写入口：立即返回 about:blank 占位（阻止原地址发出任何
  // 含 .pdf 的网络请求），异步以 blob: 渲染；非预览地址原样返回
  function previewOrPlaceholder(el, apply, raw) {
    if (typeof raw !== 'string' || !raw) return raw
    var u = toAbsolute(raw)
    if (!u || kindOf(u) !== 'preview') return raw
    loadPreviewBlob(el, apply, u)
    return 'about:blank'
  }

  // 从 Content-Disposition 提取文件名（RFC 5987 filename* 优先，回落 filename=）
  function fileNameFromDisposition(value) {
    if (!value) return ''
    var m = value.match(/filename\*=(?:utf-8|UTF-8)''([^;\s]+)/)
    if (m) {
      try {
        return decodeURIComponent(m[1])
      } catch (e) {
        // 编码异常时回落到 filename=
      }
    }
    m = value.match(/filename="([^"]*)"/i)
    if (m) return m[1]
    m = value.match(/filename=([^;]+)/i)
    return m ? m[1].trim() : ''
  }

  function fileNameFromUrl(u) {
    var seg = u.pathname.substring(u.pathname.lastIndexOf('/') + 1)
    try {
      seg = decodeURIComponent(seg)
    } catch (e) {
      // 保留原始串
    }
    return seg || 'download'
  }

  // 保留原生 assign 供改写与回退使用；改写失败时为 null（回退改用原生 location.assign）
  var nativeAssign = null

  // blob 回落：扩展对 blob: URL 难以接管，下载仍由浏览器自身完成
  function blobSave(res, name) {
    return res.blob().then(function (blob) {
      var url = URL.createObjectURL(blob)
      var a = document.createElement('a')
      a.href = url
      a.download = name
      document.body.appendChild(a)
      a.click()
      a.remove()
      window.setTimeout(function () {
        URL.revokeObjectURL(url)
      }, 60000)
    })
  }

  // 附件直写磁盘：fetch → showSaveFilePicker → 流式写盘，
  // 完全不创建浏览器下载项，下载扩展（chrome.downloads 层）无从感知
  function saveAs(raw) {
    var u = toAbsolute(raw)
    if (!u || inFlight[u.href]) return
    inFlight[u.href] = true
    fetchAttachment(u)
      .then(function (res) {
        var name =
          fileNameFromDisposition(res.headers.get('Content-Disposition')) ||
          fileNameFromUrl(u)
        if (typeof window.showSaveFilePicker !== 'function') return blobSave(res, name)
        return window
          .showSaveFilePicker({ suggestedName: name })
          .then(function (handle) {
            return handle.createWritable().then(function (writable) {
              return res.body.pipeTo(writable)
            })
          })
          .catch(function (err) {
            // 用户取消保存对话框：静默结束，不回落（避免违背用户意愿）
            if (err && err.name === 'AbortError') return undefined
            // 无用户手势 / 环境不支持等：回落 blob 下载
            return blobSave(res, name)
          })
      })
      .catch(function (err) {
        if (exportUrl(u)) {
          console.warn('[Ayakaleaf] 文件下载失败', err)
          var notice = document.createElement('div')
          notice.setAttribute('role', 'alert')
          notice.style.cssText = 'position:fixed;bottom:24px;right:24px;z-index:2147483647;padding:14px;background:#fff4ef;color:#762800;border:1px solid #f3ba96;border-radius:8px'
          notice.textContent = err.status === 403
            ? '下载 PDF 或导出 ZIP 需要所选项目的编辑权限。'
            : /\.pdf$/i.test(u.pathname)
            ? 'PDF 下载失败，请确认仍已登录并重新编译后再试。'
            : 'ZIP 下载失败，请检查协作连接和登录状态后重试。'
          document.body.appendChild(notice)
          window.setTimeout(function () { notice.remove() }, 10000)
          return
        }
        console.warn('[Ayakaleaf] 浏览器内直接下载失败，回退为普通导航下载：', err)
        try {
          if (nativeAssign) nativeAssign.call(window.location, u.href)
          else window.location.assign(u.href)
        } catch (e) {
          // 回退失败则放弃（保持当前页面可用）
        }
      })
      .then(function () {
        delete inFlight[u.href]
      })
  }

  // ---- 1. 预览 iframe / embed / object 改为 blob 内嵌渲染 ----
  // React 经属性赋值设置 iframe src（改写属性原型 setter 后同步置为 about:blank
  // 占位，异步 fetch 别名地址 → blob: 渲染；元素上不再出现任何含 .pdf 的地址，
  // 下载扩展的内容脚本与 MutationObserver 无从发现，亦无导航/下载项产生）
  function installPreviewRewriters() {
    var defs = [
      [window.HTMLIFrameElement, 'src'],
      [window.HTMLEmbedElement, 'src'],
      [window.HTMLObjectElement, 'src'],
      [window.HTMLObjectElement, 'data'],
    ]
    defs.forEach(function (def) {
      var proto = def[0]
      var prop = def[1]
      if (!proto) return
      try {
        var desc = Object.getOwnPropertyDescriptor(proto, prop)
        if (!desc || !desc.configurable || typeof desc.set !== 'function') return
        var nativeSet = desc.set
        Object.defineProperty(proto, prop, {
          configurable: true,
          enumerable: desc.enumerable,
          get: desc.get,
          set: function (v) {
            var el = this
            nativeSet.call(
              el,
              previewOrPlaceholder(el, function (x) {
                nativeSet.call(el, x)
              }, v)
            )
          },
        })
      } catch (e) {
        // 该属性不可改写：仅此入口失去防护
      }
    })

    // setAttribute 路径（属性与特性是两条路，防御非 React 的设置方式）
    try {
      var nativeSetAttribute = Element.prototype.setAttribute
      Element.prototype.setAttribute = function (name, value) {
        var lower = String(name).toLowerCase()
        if ((lower === 'src' || lower === 'data') && typeof value === 'string') {
          var tag = this.tagName
          if (tag === 'IFRAME' || tag === 'EMBED' || tag === 'OBJECT') {
            var el = this
            value = previewOrPlaceholder(
              el,
              function (x) {
                nativeSetAttribute.call(el, name, x)
              },
              value
            )
          }
        }
        return nativeSetAttribute.call(this, name, value)
      }
    } catch (e) {
      // 忽略
    }

    // 脚本注入晚于元素渲染时（如浏览器 BFCache 恢复）的兜底扫描
    try {
      var nodes = document.querySelectorAll('iframe[src],embed[src],object[data]')
      for (var i = 0; i < nodes.length; i++) {
        // IIFE 捕获本次迭代的元素与属性，避免异步回调读到循环末次值
        ;(function (el, attr) {
          var cur = el.getAttribute(attr)
          var u = toAbsolute(cur)
          if (!u || kindOf(u) !== 'preview') return
          loadPreviewBlob(el, function (x) {
            try {
              nativeSetAttribute.call(el, attr, x)
            } catch (e) {
              // 忽略
            }
          }, u)
          nativeSetAttribute.call(el, attr, 'about:blank')
        })(nodes[i], nodes[i].tagName === 'OBJECT' ? 'data' : 'src')
      }
    } catch (e) {
      // 忽略
    }
  }
  installPreviewRewriters()

  // ---- 1b. window.fetch / XMLHttpRequest 全局改写（pdf.js 等页面内部请求同样走别名） ----
  // pdfViewer=pdfjs 时 pdf.js 经自己的 fetch/XHR 拉取原始 /project/.../output.pdf，
  // IDM 扩展按 URL 扩展名监控请求并接管/中断；统一改写为无扩展名别名（响应一致）
  try {
    var nativeFetch = window.fetch
    window.fetch = function (input, init) {
      try {
        var raw = ''
        if (typeof input === 'string') raw = input
        else if (input && typeof input.url === 'string') raw = input.url
        else if (input && typeof input.href === 'string') raw = input.href
        if (raw) {
          var u = toAbsolute(raw)
          if (u && kindOf(u) === 'preview') {
            var aliased = toAlias(u)
            if (typeof input === 'string' || (input && typeof input.href === 'string'))
              return nativeFetch.call(window, aliased, init)
            // Request 对象：以新地址重建（保留 method/headers/body 等）
            return nativeFetch.call(window, new Request(aliased, input), init)
          }
        }
      } catch (e) {
        // 分类异常：按原样调用，不因本补丁破坏页面请求
      }
      return nativeFetch.apply(window, arguments)
    }
  } catch (e) {
    // 忽略
  }

  try {
    var nativeXhrOpen = XMLHttpRequest.prototype.open
    XMLHttpRequest.prototype.open = function (method, raw) {
      try {
        var u = toAbsolute(raw)
        if (u && kindOf(u) === 'preview') {
          var rest = Array.prototype.slice.call(arguments, 2)
          return nativeXhrOpen.apply(this, [method, toAlias(u)].concat(rest))
        }
      } catch (e) {
        // 按原样调用
      }
      return nativeXhrOpen.apply(this, arguments)
    }
  } catch (e) {
    // 忽略
  }

  // ---- 2. 下载链接点击（window 捕获阶段，先于下载扩展的 document 级监听） ----
  window.addEventListener(
    'click',
    function (ev) {
      if (ev.button !== 0) return
      if (ev.ctrlKey || ev.metaKey || ev.shiftKey || ev.altKey) return
      var node = ev.target
      var a = node && node.closest ? node.closest('a[href]') : null
      if (!a) return
      var href = a.getAttribute('href')
      if (!href || href.charAt(0) === '#') return
      var u = toAbsolute(href)
      var kind = u ? kindOf(u) : ''
      if (kind !== 'attachment' && kind !== 'preview') return
      if (ev.defaultPrevented) return
      ev.preventDefault()
      // 阻断下载扩展的内容脚本按扩展名捕获本次点击（跨 world 生效）
      ev.stopImmediatePropagation()
      saveAs(href)
    },
    true
  )

  // ---- 3. 项目列表用 location.assign，Chromium 通过 Navigation API 捕获 ----
  if (window.navigation) window.navigation.addEventListener('navigate', function (ev) {
    if (!ev.cancelable || ev.defaultPrevented || ev.formData || ev.sourceElement) return
    var u = toAbsolute(ev.destination.url)
    if (!u || kindOf(u) !== 'attachment' || !exportUrl(u) || inFlight[u.href]) return
    ev.preventDefault()
    saveAs(u.href)
  })
  try {
    var proto = window.Location && window.Location.prototype
    var desc = proto ? Object.getOwnPropertyDescriptor(proto, 'assign') : null
    if (desc && desc.writable) {
      nativeAssign = desc.value
      desc.value = function (raw) {
        var u = toAbsolute(raw)
        var kind = u ? kindOf(u) : ''
        if (kind === 'preview') return nativeAssign.call(this, toAlias(u))
        if (kind === 'attachment') {
          saveAs(raw)
          return
        }
        return nativeAssign.call(this, raw)
      }
      Object.defineProperty(proto, 'assign', desc)
    }
  } catch (e) {
    nativeAssign = null
  }

  // ---- 4. window.open 打开下载 / 预览地址（防御性，覆盖其它触发路径） ----
  var nativeOpen = window.open
  window.open = function (raw) {
    var u = raw ? toAbsolute(raw) : null
    var kind = u ? kindOf(u) : ''
    if (kind === 'preview') return nativeOpen(toAlias(u))
    if (kind === 'attachment') {
      saveAs(raw)
      return null
    }
    return nativeOpen.apply(window, arguments)
  }
})()
