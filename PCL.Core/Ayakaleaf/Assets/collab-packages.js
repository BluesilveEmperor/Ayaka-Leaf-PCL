// Served by the host to both CollabLite browsers and the guest workbench.
(() => {
  'use strict'
  const project = location.pathname.match(/^\/project\/([a-f0-9]{24})\/?$/)?.[1]
  const meta = key => document.querySelector('meta[name="ol-' + key + '"]')?.content
  if (!project || window !== window.top || !meta('csrfToken') ||
      document.getElementById('ayaka-package-dialog')) return
  if (meta('usersEmail') && !meta('usersEmail').endsWith('@collab.ayaka.local')) return

  const entry = document.createElement('button')
  entry.type = 'button'
  entry.id = 'ayaka-package-entry'
  entry.textContent = '宏包管理'
  entry.title = '管理房主服务上的 TeX Live 宏包'
  const dialog = document.createElement('dialog')
  dialog.id = 'ayaka-package-dialog'
  dialog.setAttribute('aria-labelledby', 'ayaka-package-title')
  dialog.innerHTML = `
    <header><strong id="ayaka-package-title">协作宏包管理</strong><button type="button" aria-label="关闭">×</button></header>
    <p>操作会影响房主服务中的所有项目。房主会记录账号、项目、时间、操作和结果。</p>
    <form>
      <select aria-label="宏包范围"><option value="installed">已安装</option><option value="available">可安装</option><option value="all">全部宏包</option></select>
      <input type="search" maxlength="100" aria-label="搜索宏包" placeholder="包名、描述或文件名，如 tikz.sty">
      <button type="submit">搜索</button>
    </form>
    <div role="status"></div>
    <section aria-label="宏包列表"></section>
    <footer><span></span><button type="button">上一页</button><button type="button">下一页</button></footer>`
  const sheet = new CSSStyleSheet()
  sheet.replaceSync(`
    #ayaka-package-entry { color:inherit; border:1px solid currentColor; padding:4px 9px; font:inherit; font-size:13px; background:transparent; border-radius:6px; white-space:nowrap; cursor:pointer }
    #ayaka-package-entry:hover { background:#80808025 }
    #ayaka-package-dialog { position:fixed; inset:0; width:min(680px,94vw); max-height:88vh; box-sizing:border-box; border:0; padding:22px; margin:auto; border-radius:14px; color:#182936; background:white; font:14px/1.5 system-ui,sans-serif; box-shadow:0 16px 56px #122a4140 }
    #ayaka-package-dialog::backdrop { background:#17263575 }
    #ayaka-package-dialog[open] { display:flex; flex-direction:column; gap:12px }
    #ayaka-package-dialog :is(form,header,article,footer) { display:flex; align-items:center; gap:10px; margin:0 }
    #ayaka-package-dialog :is(strong,article>div,footer>span,input) { flex:1; min-width:0; overflow-wrap:anywhere }
    #ayaka-package-dialog strong { font-size:20px }
    #ayaka-package-dialog :is(p,small,footer) { display:block; margin:0; font-size:13px; color:#526478 }
    #ayaka-package-dialog footer { display:flex }
    #ayaka-package-dialog :is(button,input,select) { font:inherit; color:inherit; border-radius:7px; background:white; border:1px solid #bac6d0; padding:6px 10px }
    #ayaka-package-dialog button { cursor:pointer; white-space:nowrap; color:#075f3c }
    #ayaka-package-dialog :is(form button,.install) { color:white; background:#087348; border-color:#087348 }
    #ayaka-package-dialog .remove { color:#ab3028 }
    #ayaka-package-dialog button:disabled { opacity:.55; cursor:default }
    #ayaka-package-dialog header button { font-size:22px; padding:0 9px; border:0 }
    #ayaka-package-dialog section { min-height:72px; overflow:auto; overscroll-behavior:contain }
    #ayaka-package-dialog article { padding:11px 1px; border-top:1px solid #e0e6ea }
    #ayaka-package-dialog [role=status] { color:#12633b; overflow-wrap:anywhere }
    #ayaka-package-dialog [role=status].error { color:#a62e27 }
    @media(max-width:520px) {
      #ayaka-package-dialog {padding:14px}
      #ayaka-package-dialog form {flex-wrap:wrap}
      #ayaka-package-dialog form select {width:100%}
    }
  `)
  document.adoptedStyleSheets.push(sheet)
  document.body.append(dialog)
  const find = selector => dialog.querySelector(selector)
  const status = find('[role=status]'), results = find('section')
  const input = find('input'), scope = find('select')
  const [prev, next] = dialog.querySelectorAll('footer button')
  let busy = false, page = 1, pages = 1, allowed = false

  function mount() {
    if (!allowed || entry.isConnected) return
    document.querySelector('.ide-redesign-toolbar-actions, .ide-react-toolbar .toolbar-right, #toolbar .toolbar-right')?.prepend(entry)
  }
  const observer = new MutationObserver(mount)
  function revoke() {
    allowed = false
    if (dialog.open) dialog.close()
    observer.disconnect()
    entry.remove()
    results.replaceChildren()
    find('footer span').textContent = ''
    page = pages = 1
  }
  async function request(action, data = {}) {
    const response = await fetch('/project/' + project + '/ayaka-packages', {
      method: 'POST', credentials: 'same-origin', cache: 'no-store', redirect: 'error',
      headers: { 'Content-Type': 'application/json', 'X-Csrf-Token': meta('csrfToken') },
      body: JSON.stringify({ action, ...data })
    })
    if (response.status === 403) {
      revoke()
      throw Error('请确认协作仍在进行，且你拥有房主项目的编辑权限。')
    }
    if (!response.ok) throw Error('协作宏包管理暂不可用，请联系房主。')
    const result = await response.json()
    if (result.denied) revoke()
    if (!result.ok) throw Error(result.message || '操作失败，请刷新后核对。')
    return result
  }
  function setBusy(value) {
    busy = value
    for (const c of dialog.querySelectorAll('form > *, article button:not(.protected)')) c.disabled = value
    prev.disabled = value || page <= 1
    next.disabled = value || page >= pages
  }
  function message(text, error = false) {
    status.classList.toggle('error', error)
    status.textContent = text
  }
  function row(item) {
    const el = document.createElement('article')
    const info = document.createElement('div')
    const name = document.createElement('b')
    const desc = document.createElement('small')
    name.textContent = item.name
    desc.textContent = [item.protection, item.description].filter(Boolean).join(' · ')
    info.append(name, desc)
    const button = document.createElement('button')
    button.type = 'button'
    button.textContent = item.protection ? '已安装' : item.installed ? '卸载' : '安装'
    button.className = item.protection ? 'protected' : item.installed ? 'remove' : 'install'
    button.disabled = !!item.protection
    button.onclick = () => change(item)
    el.append(info, button)
    return el
  }
  async function list(target = 1, feedback = '') {
    if (busy) return
    setBusy(true)
    message('正在查询房主的宏包库…')
    results.replaceChildren()
    try {
      const data = await request('list', { scope: scope.value, query: input.value.trim(), page: target })
      page = data.page
      pages = data.pages
      results.replaceChildren(...data.items.map(row))
      results.scrollTop = 0
      find('footer span').textContent = '共 ' + data.total + ' 项 · ' + page + ' / ' + pages
      message(feedback || (data.total ? '选择宏包进行管理。' : '当前范围内没有匹配的宏包。'))
    } catch (e) {
      message(feedback + ' ' + e.message, true)
    } finally { setBusy(false) }
  }
  async function change(item) {
    const verb = item.installed ? '卸载' : '安装'
    if (busy || item.protection || !confirm('确定在房主服务上' + verb + ' ' + item.name + '？这会影响所有项目，操作将被记录。')) return
    setBusy(true)
    message('正在' + verb + ' ' + item.name + '，请稍候…')
    try {
      const data = await request(item.installed ? 'remove' : 'install', { name: item.name })
      setBusy(false)
      await list(page, item.name + ' ' + data.message)
    } catch (e) {
      message(e.message + ' 请重新查询以核对状态。', true)
      results.replaceChildren()
    } finally { setBusy(false) }
  }
  find('header button').onclick = () => dialog.close()
  find('form').onsubmit = e => { e.preventDefault(); list() }
  scope.onchange = () => list()
  prev.onclick = () => list(page - 1)
  next.onclick = () => list(page + 1)
  entry.onclick = () => { dialog.showModal(); list() }
  dialog.addEventListener('keydown', e => e.stopPropagation())
  async function check() {
    if (busy || document.hidden) return
    try {
      await request('check')
      allowed = true
      mount()
      observer.observe(document.body, { childList: true, subtree: true })
    } catch { revoke() }
  }
  check()
  setTimeout(check, 6500) // 首次配对时房主可能尚未刷新网络成员名单。
  setInterval(check, 60000)
  document.addEventListener('visibilitychange', check)
})()
