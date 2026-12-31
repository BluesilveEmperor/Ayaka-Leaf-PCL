// 只展示项目历史中已经生效的变更。协作端的草稿留在当前标签页。
(() => {
  'use strict'
  const project = location.pathname.match(/^\/project\/([a-f0-9]{24})\/?$/)?.[1]
  const meta = name => document.querySelector('meta[name="ol-' + name + '"]')?.content
  const user = meta('user_id')
  if (!project || window !== window.top || !meta('csrfToken') || !user ||
      document.getElementById('ayaka-sync-dialog')) return
  const base = '/project/' + project
  const entry = document.createElement('button')
  entry.id = 'ayaka-sync-entry'
  entry.type = 'button'
  entry.textContent = '同步活动'
  entry.title = '查看协作项目的变更，对照并合并文本'
  const dialog = document.createElement('dialog')
  dialog.id = 'ayaka-sync-dialog'
  dialog.setAttribute('aria-label', '同步活动')
  dialog.innerHTML = `
    <header><strong>同步活动</strong><button type="button">刷新</button><button type="button">关闭</button></header>
    <div role="status"></div>
    <section></section>
    <main hidden>
      <div class="compare">
        <label>所选历史变更<pre></pre></label>
        <label>当前协作版本<textarea readonly></textarea></label>
        <label>我的草稿<textarea spellcheck="false"></textarea></label>
      </div>
      <footer><button>返回活动</button><button>重新对照</button><button>保存草稿</button><button disabled>提交合并</button></footer>
    </main>`
  const style = new CSSStyleSheet()
  style.replaceSync(`
    #ayaka-sync-entry { font:inherit; font-size:13px; color:inherit; border:1px solid currentColor; background:transparent; border-radius:6px; padding:4px 9px; cursor:pointer; white-space:nowrap }
    #ayaka-sync-dialog { margin:auto; width:min(1060px,94vw); color:#183244; background:white; max-height:90vh; border-radius:14px; border:0; padding:22px; font:14px/1.6 system-ui,sans-serif; box-shadow:0 14px 60px #10284145 }
    #ayaka-sync-dialog::backdrop { background:#10284173 }
    #ayaka-sync-dialog :is(header,footer,article) { display:flex; align-items:center; flex-wrap:wrap; gap:10px }
    #ayaka-sync-dialog strong { flex:1; font-size:20px; overflow-wrap:anywhere }
    #ayaka-sync-dialog button { border:1px solid #bacad3; background:white; color:#07573c; border-radius:6px; padding:5px 10px; cursor:pointer }
    #ayaka-sync-dialog footer { margin-top:14px; justify-content:flex-end }
    #ayaka-sync-dialog footer button:last-child { background:#087348; color:white }
    #ayaka-sync-dialog button:disabled { opacity:.5; cursor:default }
    #ayaka-sync-dialog [role=status] { margin:12px 0; color:#466070; overflow-wrap:anywhere }
    #ayaka-sync-dialog section { max-height:60vh; overflow:auto }
    #ayaka-sync-dialog article { padding:12px 0; border-top:1px solid #dee6ed; overflow-wrap:anywhere }
    #ayaka-sync-dialog article span { width:100% }
    #ayaka-sync-dialog .compare { display:grid; gap:12px; grid-template-columns:repeat(3,minmax(0,1fr)) }
    #ayaka-sync-dialog :is(pre,textarea) { display:block; box-sizing:border-box; width:100%; height:48vh; margin:6px 0 0; padding:10px; resize:none; overflow:auto; font:13px/1.6 Consolas,monospace; color:#172f41; border:1px solid #cedbe3; border-radius:7px; background:#f6f9fb; white-space:pre-wrap; overflow-wrap:anywhere }
    #ayaka-sync-dialog textarea:not([readonly]) { background:white; border-color:#198158 }
    #ayaka-sync-dialog ins { background:#c8f4dc; text-decoration:none }
    #ayaka-sync-dialog del { background:#ffe0dd }
    @media(max-width:680px){ #ayaka-sync-dialog .compare {grid-template-columns:1fr} #ayaka-sync-dialog :is(pre,textarea){height:21vh} }
  `)
  document.adoptedStyleSheets.push(style)
  document.body.append(dialog)
  const find = selector => dialog.querySelector(selector)
  const status = find('[role=status]'), list = find('section'), review = find('main')
  const [refresh, close] = dialog.querySelectorAll('header button')
  const [back, reload, save, apply] = dialog.querySelectorAll('footer button')
  const [live, draft] = dialog.querySelectorAll('textarea')
  let current, busy = false
  const key = path => JSON.stringify(['ayaka-sync', user, project, path])
  async function request(path, payload) {
    const result = await fetch(base + path, {
      method: payload ? 'POST' : 'GET', cache: 'no-store', redirect: 'error', credentials: 'same-origin',
      headers: { Accept: 'application/json', 'Content-Type': 'application/json', 'X-Csrf-Token': meta('csrfToken') },
      body: payload && JSON.stringify({ ...payload, expectedUser: user })
    })
    if (result.status === 403) throw Error('当前账号没有权限，请向房主确认。')
    if (result.status === 409) throw Error('协作版本已更新或文件已改名，请重新对照。草稿仍保留。')
    if (!result.ok) throw Error('读取或提交失败，HTTP ' + result.status)
    return result.json()
  }
  const unresolved = text => /^(<<<<<<< 本地草稿|======= 协作分界|>>>>>>> 协作版本)$/m.test(text)
  function updateSubmit() {
    apply.disabled = busy || !current?.doc.writable || current.stale || unresolved(draft.value)
  }
  draft.oninput = updateSubmit
  // 重读时只在两侧改动范围明确分离时自动合入。重叠或大范围重排需要手工核对。
  function rebase(original, local, remote) {
    if (local === original || local === remote) return remote
    if (remote === original) return local
    const lines = original.split('\n')
    function change(text) {
      const next = text.split('\n')
      let start = 0, a = lines.length, b = next.length
      while (start < a && start < b && lines[start] === next[start]) start++
      while (a > start && b > start && lines[a - 1] === next[b - 1]) { a--; b-- }
      return { start, end: a, lines: next.slice(start, b) }
    }
    const [first, last] = [change(local), change(remote)].sort((a, b) => a.start - b.start)
    if (first.start !== last.start && first.end <= last.start)
      return lines.slice(0, first.start).concat(first.lines, lines.slice(first.end, last.start),
        last.lines, lines.slice(last.end)).join('\n')
    const end = Math.max(first.end, last.end)
    function section(edit) {
      return lines.slice(first.start, edit.start).concat(edit.lines, lines.slice(edit.end, end))
    }
    return lines.slice(0, first.start).concat('<<<<<<< 本地草稿', section(change(local)), '======= 协作分界',
      section(change(remote)), '>>>>>>> 协作版本', lines.slice(end)).join('\n')
  }
  async function run(fn) {
    if (busy) return
    busy = true
    apply.disabled = true
    draft.readOnly = true
    try { await fn() } catch (err) { status.textContent = err.message }
    finally {
      busy = false
      draft.readOnly = false
      updateSubmit()
    }
  }
  function activity(before) {
    return run(async () => {
      if (before == null) {
        current = null
        review.hidden = true
        list.hidden = false
        list.replaceChildren()
        find('strong').textContent = '同步活动'
      }
      status.textContent = '正在读取协作历史…'
      const data = await request('/updates?min_count=20' + (before == null ? '' : '&before=' + encodeURIComponent(before)))
      list.querySelector('button.more')?.remove()
      for (const update of data.updates) {
        const row = document.createElement('article')
        const label = document.createElement('span')
        const info = update.meta
        const names = (info.users || []).map(u => [u?.first_name, u?.last_name].filter(Boolean).join(' ') || '未知用户')
        const source = info.origin?.kind || info.source
        const kind = source === 'ayaka-sync-merge' ? '合并' : source === 'ayaka-folder-sync' ? '本地同步' : '项目变更'
        label.textContent = [new Date(info.end_ts).toLocaleString(), [...new Set(names)].join('、') || '未知用户',
          kind, '版本 ' + update.fromV + ' → ' + update.toV].join('  ·  ')
        row.append(label)
        for (const path of update.pathnames || []) {
          const button = document.createElement('button')
          button.textContent = path
          button.onclick = () => compare(path, update)
          row.append(button)
        }
        for (const op of update.project_ops || []) {
          const note = document.createElement('span')
          note.textContent = op.add ? '新增 ' + op.add.pathname : op.remove ? '移除 ' + op.remove.pathname :
            op.rename ? op.rename.pathname + ' → ' + op.rename.newPathname : ''
          row.append(note)
        }
        list.append(row)
      }
      if (data.nextBeforeTimestamp != null && data.nextBeforeTimestamp !== before) {
        const more = document.createElement('button')
        more.textContent = '较早的活动'
        more.className = 'more'
        more.onclick = () => activity(data.nextBeforeTimestamp)
        list.append(more)
      }
      status.textContent = list.childElementCount ? '点击文本文件对照变更。仅显示已提交的项目历史，部分记录可能延迟出现。' : '暂无项目变更。'
    })
  }
  function compare(path, update, recheck = false) {
    return run(async () => {
      status.textContent = '正在核对最新协作版本…'
      const doc = await request('/ayaka-sync', { action: 'read', path, docId: recheck ? current.doc.docId : undefined })
      if (!recheck) {
        const query = new URLSearchParams({ from: update.fromV, to: update.toV, pathname: path })
        const { diff } = await request('/diff?' + query)
        if (!Array.isArray(diff)) throw Error('此文件不支持文本对照。')
        const previous = find('pre')
        previous.replaceChildren()
        for (const part of diff) {
          const el = document.createElement(part.i != null ? 'ins' : part.d != null ? 'del' : 'span')
          el.textContent = part.u ?? part.i ?? part.d ?? ''
          previous.append(el)
        }
      }
      const stored = recheck ? { text: draft.value, original: current.original, docId: current.doc.docId }
        : JSON.parse(sessionStorage.getItem(key(path)) || 'null')
      const changed = stored && (stored.docId !== doc.docId || stored.original !== doc.text)
      const stale = changed && unresolved(stored.text)
      draft.value = changed && !stale ? rebase(stored.original, stored.text, doc.text) : stored?.text ?? doc.text
      current = { path, update, doc, stale, original: stale ? stored.original : doc.text }
      live.value = doc.text
      list.hidden = true
      review.hidden = false
      find('strong').textContent = path + '  ·  文档版本 ' + doc.version
      status.textContent = stale ? '协作版本有更新。请先处理现有冲突标记，再重新对照。' :
        unresolved(draft.value) ? '协作版本与草稿有重叠。请核对内容，删除三个冲突标记后再提交。' :
        doc.writable ? '请将需要的改动编辑到草稿。提交前会再次检查协作版本。' : '只读权限，可对照并将草稿保存在当前标签页。'
    })
  }
  function persist() {
    if (!current) return
    const { path, doc, original } = current
    if (draft.value === doc.text) sessionStorage.removeItem(key(path))
    else sessionStorage.setItem(key(path), JSON.stringify({ docId: doc.docId, original, text: draft.value }))
  }
  save.onclick = () => {
    try { persist(); status.textContent = '草稿已保存在当前标签页，关闭标签页后清除。' }
    catch { status.textContent = '浏览器存储空间不足，请先复制草稿。' }
  }
  apply.onclick = () => {
    if (apply.disabled || !confirm('将完整草稿提交到协作项目？')) return
    run(async () => {
      const { path, doc } = current
      persist()
      current.stale = true
      const result = await request('/ayaka-sync', { action: 'merge', path, docId: doc.docId, version: doc.version, text: draft.value })
      if (!result.ok) throw Error('未收到提交确认，请重新对照。')
      sessionStorage.removeItem(key(path))
      current = null
      review.hidden = true
      list.hidden = false
      find('strong').textContent = '同步活动'
      status.textContent = '已提交合并。可稍后刷新查看项目历史。'
    })
  }
  reload.onclick = () => compare(current.path, current.update, true)
  function leave() {
    if (busy) return false
    try { persist(); return true } catch { status.textContent = '保存失败，请先复制草稿。'; return false }
  }
  back.onclick = refresh.onclick = () => { if (leave()) activity() }
  close.onclick = () => { if (leave()) dialog.close() }
  dialog.oncancel = event => { if (!leave()) event.preventDefault() }
  dialog.onkeydown = e => e.stopPropagation()
  entry.onclick = () => { dialog.showModal(); activity() }
  function mount() {
    if (!entry.isConnected)
      document.querySelector('.ide-redesign-toolbar-actions, .ide-react-toolbar .toolbar-right, #toolbar .toolbar-right')?.prepend(entry)
  }
  mount()
  new MutationObserver(mount).observe(document.body, { childList: true, subtree: true })
})()
