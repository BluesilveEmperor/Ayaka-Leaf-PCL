// 在 Overleaf 的品牌区与折叠菜单之间插入本地画廊入口。
(() => {
  'use strict'
  // 启动器注入允许的本机来源列表。服务端版本传 null，由浏览器打开同源画廊。
  const origins = __AYAKA_ORIGINS__
  const webview = window.chrome?.webview
  if (window !== window.top) return
  if (origins ? !webview || !origins.includes(location.origin) : webview) return

  const isGalleryPage = () => /^\/(?:project\/?|templates(?:\/.*)?)?$/.test(location.pathname)
  const sheet = new CSSStyleSheet()
  sheet.replaceSync(`
    /* 仅在本地画廊已挂载时隐藏原生模板菜单项，避免留下空白。 */
    #ayaka-gallery-nav ~ .navbar-collapse .navbar-nav > li:has(> a:is([href="/templates/all"], [href="/templates"])) {
      display: none;
    }
    #ayaka-gallery-nav {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      flex: none;
      gap: 7px;
      margin-inline: 8px;
      box-sizing: border-box;
      height: 36px;
      padding: 0 15px;
      border: 1px solid currentColor;
      border-radius: 999px;
      color: var(--ds-nav-active-color, #126238);
      background: transparent;
      font: inherit;
      font-size: 15px;
      line-height: 1.4;
      font-weight: 600;
      white-space: nowrap;
      cursor: pointer;
    }
    #ayaka-gallery-nav:hover { background: var(--ds-nav-active-bg, #e8f5ed) }
    #ayaka-gallery-nav:active { background: #126238; color: white }
    #ayaka-gallery-nav:focus-visible { outline: 2px solid currentColor; outline-offset: 3px }
    @media (min-width: 992px) {
      #ayaka-gallery-nav { order: 1; margin-inline: 6px 0 }
    }
    @media (max-width: 480px) {
      #ayaka-gallery-nav { width: 36px; padding: 0 }
      #ayaka-gallery-nav span { display: none }
    }
  `)

  const button = document.createElement('button')
  button.type = 'button'
  button.id = 'ayaka-gallery-nav'
  button.title = '浏览本地模板画廊'
  button.setAttribute('aria-label', '本地画廊，打开模板画廊窗口')
  const icon = document.createElementNS('http://www.w3.org/2000/svg', 'svg')
  icon.setAttribute('width', '18')
  icon.setAttribute('height', '18')
  icon.setAttribute('viewBox', '0 0 20 20')
  icon.setAttribute('aria-hidden', 'true')
  icon.setAttribute('fill', 'none')
  icon.setAttribute('stroke', 'currentColor')
  icon.setAttribute('stroke-width', '1.6')
  for (const x of [2, 12]) {
    for (const y of [2, 12]) {
      const tile = document.createElementNS(icon.namespaceURI, 'rect')
      for (const [key, value] of Object.entries({ x, y, width: 6, height: 6, rx: 1.3 }))
        tile.setAttribute(key, value)
      icon.append(tile)
    }
  }
  const label = document.createElement('span')
  label.textContent = '本地画廊'
  button.append(icon, label)
  button.addEventListener('click', () => {
    if (!isGalleryPage()) return
    if (origins) webview.postMessage({ type: 'ayaka:openTemplateGallery' })
    else window.open('/ayaka-gallery/', '_blank', 'noopener')
  })

  // 导航栏可能在 React 初始化或切换视图后重新挂载。只在入口缺失时查找锚点。
  function mount() {
    if (button.isConnected) return
    document.querySelector('.navbar-main .navbar-container > .navbar-header')?.after(button)
  }
  const observer = new MutationObserver(mount)
  function syncPage() {
    observer.disconnect()
    if (isGalleryPage()) {
      if (!document.adoptedStyleSheets.includes(sheet)) document.adoptedStyleSheets.push(sheet)
      mount()
      observer.observe(document, { childList: true, subtree: true })
    } else {
      button.remove()
    }
  }
  window.navigation?.addEventListener('currententrychange', syncPage)
  window.addEventListener('popstate', syncPage)
  syncPage()
})()
