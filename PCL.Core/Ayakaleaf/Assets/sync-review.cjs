// 同一个登录会话用于启动器和浏览器。只接收项目内路径，每次写入重新检查成员身份。
'use strict'
function findDoc(folder, path) {
  if (!folder || typeof path !== 'string') return
  const parts = path.split('/')
  const name = parts.pop()
  for (const part of parts) folder = folder?.folders?.find(child => child.name === part)
  return folder?.docs?.find(doc => doc.name === name)?._id
}

// 用一次性的 CLSI 工作区进行试编译，绝不改项目正文、项目编译缓存或项目历史。
async function preview(project, member, path, docId, text, api, request, res) {
  const fs = require('node:fs/promises')
  await api.Updater.promises.flushProjectToMongo(project)
  const docs = await api.Entities.promises.getAllDocs(project)
  const files = await api.Entities.promises.getAllFiles(project)
  let rootResourcePath, found = false
  const resources = []
  for (const [name, doc] of Object.entries(docs)) {
    const relative = name.replace(/^\//, '')
    if (String(doc._id) === String(member.rootDoc_id)) rootResourcePath = relative
    const useDraft = relative === path && String(doc._id) === docId
    if (useDraft) found = true
    resources.push({ path: relative, content: useDraft ? text : doc.lines.join('\n') })
  }
  if (!found) return res.sendStatus(409)
  for (const [name, file] of Object.entries(files)) {
    resources.push({ path: name.replace(/^\//, ''),
      url: api.History.getFilestoreBlobURL(member.overleaf.history.id, file.hash), modified: file.created?.getTime() })
  }
  const job = require('node:crypto').randomBytes(12).toString('hex')
  const url = 'http://127.0.0.1:3013/project/' + job
  const output = '/var/lib/overleaf/data/output/' + job
  try {
    const result = await request(url + '/compile', {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ compile: {
        rootResourcePath: rootResourcePath || (docs['/main.tex'] ? 'main.tex' : path), resources,
        options: { compiler: member.compiler, imageName: member.imageName, timeout: 45, stopOnFirstError: true },
      } }),
    })
    if (!result.ok) return res.sendStatus(502)
    const { compile } = await result.json()
    const pdf = compile?.outputFiles?.find(file => file.path === 'output.pdf')
    if (compile?.status !== 'success' || !/^[a-f0-9]+-[a-f0-9]+$/.test(pdf?.build)) return res.sendStatus(422)
    const data = await fs.readFile(output + '/generated-files/' + pdf.build + '/output.pdf')
    return res.type('application/pdf').send(data)
  } finally {
    try { await request(url, { method: 'DELETE' }) }
    finally { await fs.rm(output, { recursive: true, force: true }) }
  }
}

module.exports = function route({ SessionManager, AuthorizationManager, Project, api }, request = fetch) {
  return async (req, res, next) => {
    try {
      res.set('Cache-Control', 'no-store')
      const user = String(SessionManager.getLoggedInUserId(req.session) || '')
      const project = req.params.Project_id
      const valid = value => typeof value === 'string' && /^[0-9a-f]{24}$/.test(value)
      if (!valid(user) || !valid(project)) return res.sendStatus(403)
      if (req.body?.expectedUser != null && req.body.expectedUser !== user) return res.sendStatus(403)
      const { path, action, docId, version, text } = req.body || {}
      if (!['read', 'merge', 'push', 'preview'].includes(action) || !path || typeof path !== 'string')
        return res.sendStatus(400)
      const member = await Project.findOne({
        _id: project, deletedByExternalDataSource: { $ne: true },
        $or: [{ owner_ref: user }, { collaberator_refs: user }, { readOnly_refs: user }, { reviewer_refs: user }],
      }, { rootFolder: 1, readOnly: 1, owner_ref: 1, collaberator_refs: 1,
        rootDoc_id: 1, compiler: 1, imageName: 1, 'overleaf.history.id': 1 }).lean()
      const auth = AuthorizationManager.promises
      if (!member || !await auth.canUserReadProject(user, project, null)) return res.sendStatus(403)
      const writable = !member.readOnly && (String(member.owner_ref) === user ||
        member.collaberator_refs?.some(id => String(id) === user)) &&
        await auth.canUserWriteProjectContent(user, project, null)
      if (action !== 'read' && !writable) return res.sendStatus(403)
      const id = String(findDoc(member.rootFolder?.[0], path))
      if (!valid(id) || (docId != null && docId !== id)) return res.sendStatus(409)
      const url = 'http://127.0.0.1:3003/project/' + project + '/doc/' + id
      if (action === 'read') {
        const response = await request(url)
        if (!response.ok) return res.sendStatus(response.status)
        const doc = await response.json()
        if (!Number.isSafeInteger(doc.version) || !Array.isArray(doc.lines)) return res.sendStatus(502)
        return res.json({ docId: id, version: doc.version, text: doc.lines.join('\n'), writable: !!writable })
      }
      if (docId !== id || !Number.isSafeInteger(version) || version < 0 || typeof text !== 'string')
        return res.sendStatus(400)
      if (action === 'merge' && /^(<<<<<<< 本地草稿|======= 协作分界|>>>>>>> 协作版本)$/m.test(text))
        return res.sendStatus(400)
      if (action === 'preview') {
        if (!/@ayaka\.local$/i.test(SessionManager.getSessionUser(req.session)?.email || '')) return res.sendStatus(403)
        return await preview(project, member, path, id, text, api, request, res)
      }
      // 独立路径，旧版 document-updater 没有此接口时绝不能回退到无条件写入。
      const result = await request(url + '/ayaka-sync/' + version, {
        method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Ayaka-Path': Buffer.from(path).toString('base64') },
        body: JSON.stringify({ lines: text.replaceAll('\r\n', '\n').split('\n'), user_id: user,
          source: action === 'merge' ? 'ayaka-sync-merge' : 'ayaka-folder-sync' }),
      })
      if (!result.ok) return res.sendStatus(result.status)
      return res.json({ ok: true })
    } catch (error) { next(error) }
  }
}

function insert(text, anchor, replacement) {
  if (text.includes(replacement)) return text
  if (text.split(anchor).length !== 2) throw Error('Unsupported sync hook: ' + anchor)
  return text.replace(anchor, () => replacement)
}
module.exports.patchRouter = router => {
  const anchor = '  EditorRouter.apply(webRouter, privateApiRouter)'
  const line = `import ayakaSync from './ayaka-sync.cjs'
import AyakaEntities from './Features/Project/ProjectEntityHandler.mjs'
import AyakaUpdater from './Features/DocumentUpdater/DocumentUpdaterHandler.mjs'
import AyakaHistory from './Features/History/HistoryManager.mjs'
`
  if (!router.includes(line)) router = line + router
  return insert(router, anchor, `  webRouter.post('/project/:Project_id/ayaka-sync',
    AuthenticationController.requireLogin(),
    ayakaSync({ SessionManager, AuthorizationManager: AyakaAuthorization, Project: AyakaProject,
      api: { Entities: AyakaEntities, Updater: AyakaUpdater, History: AyakaHistory } }))
` + anchor)
}

// setDocWithLock 已经持有文档更新锁，仅在锁内比较 version，复用原有 OT 和历史写入。
module.exports.patchUpdater = (app, controller, manager) => {
  const route = "app.post('/project/:project_id/doc/:doc_id', HttpController.setDoc)"
  app = insert(app, route, route + `
app.post('/project/:project_id/doc/:doc_id/ayaka-sync/:ayakaVersion', (req, res, next) => {
  req.ayakaVersion = Number(req.params.ayakaVersion)
  req.ayakaPath = Buffer.from(req.get('X-Ayaka-Path') || '', 'base64').toString()
  delete req.params.ayakaVersion
  return HttpController.setDoc(req, res, next)
})`)
  const call = 'const result = await DocumentManager.promises.setDocWithLock(\n    projectId,\n    docId,\n    lines,\n    source,'
  controller = insert(controller, call, call.replace('    source,',
    '    req.ayakaVersion == null ? source : { ayakaVersion: req.ayakaVersion, ayakaPath: req.ayakaPath, source },'))
  const end = "logger.debug({ projectId, docId }, 'set doc via http')"
  controller = insert(controller, end, "if (result?.ayakaConflict) return res.sendStatus(409)\n  " + end)
  manager = insert(manager, '      lines: oldLines,\n      version,\n      alreadyLoaded,',
    '      lines: oldLines,\n      version,\n      pathname: ayakaPath,\n      alreadyLoaded,')
  const before = "    logger.debug(\n      { docId, projectId, oldLines, newLines },"
  manager = insert(manager, before, `    if (originOrSource?.ayakaVersion !== undefined) {
      const relative = ayakaPath?.startsWith('/') ? ayakaPath.slice(1) : ayakaPath
      if (version !== originOrSource.ayakaVersion || relative !== originOrSource.ayakaPath) {
        if (!alreadyLoaded) await DocumentManager.flushAndDeleteDoc(projectId, docId, {})
        return { ayakaConflict: true }
      }
      originOrSource = originOrSource.source
    }

` + before)
  return { app, controller, manager }
}
