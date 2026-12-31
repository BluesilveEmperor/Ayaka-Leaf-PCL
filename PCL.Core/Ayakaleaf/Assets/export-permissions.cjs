const fs = require('node:fs')
const path = require('node:path')
const { execFileSync, spawnSync } = require('node:child_process')
const { setTimeout: delay } = require('node:timers/promises')

async function restartService(service) {
  // WSLC reports the container running before runsv opens its control pipe.
  const deadline = Date.now() + 45000
  let detail
  do {
    const result = spawnSync('sv', ['-w', '8', 'restart', service], {
      encoding: 'utf8', timeout: 10000,
    })
    if (result.status === 0) return
    detail = result.error?.message || (result.stderr + result.stdout).trim()
    await delay(1000)
  } while (Date.now() < deadline)
  throw Error(service + ' 重启失败：' + detail)
}

function patchDownloads(router, auth) {
  // Match the handler as well as its guard. Preview and private API routes
  // share parts of these paths and must keep their existing authorization.
  const routes = [
    ['ClsiCacheController.downloadFromCache', 1],
    ['CompileController.downloadPdf', 1],
    ['CompileController.getOutputZipFromClsi', 2],
    ['ProjectDownloadsController.exportProjectConversion', 1],
    ['ProjectDownloadsController.downloadPreparedProjectExport', 1],
    ['ProjectDownloadsController.downloadProject', 1],
    ['ProjectDownloadsController.downloadMultipleProjects', 1],
  ]
  for (const [handler, expected] of routes) {
    const batch = handler.endsWith('.downloadMultipleProjects')
    const read = batch ? 'ensureUserCanReadMultipleProjects' : 'ensureUserCanReadProject'
    let write = 'ensureUserCanWriteProjectContent'
    if (batch) write = 'ensureUserCanExportProjects'
    if (handler === 'ClsiCacheController.downloadFromCache' || handler.endsWith('Conversion') ||
        handler.endsWith('PreparedProjectExport')) write = 'ensureUserCanExportFile'
    const pattern = new RegExp(
      'AuthorizationMiddleware\\.(?:' + read + '|' + write + ')(,\\s*' +
      handler.replace('.', '\\.') + '\\s*\\))', 'g'
    )
    if ((router.match(pattern) || []).length !== expected) {
      throw Error('Unexpected export route: ' + handler)
    }
    router = router.replace(pattern, 'AuthorizationMiddleware.' + write + '$1')
  }

  // Reuse the shipped query parser, session and per-project link tokens.
  // Keep the original read guard available for other consumers.
  const name = 'ensureUserCanExportProjects'
  const original = auth.match(/async function ensureUserCanReadMultipleProjects\([^]*?\n}/)?.[0]
  const registration = auth.match(/ensureUserCanReadMultipleProjects: expressify\(\s*ensureUserCanReadMultipleProjects\s*\),/)?.[0]
  if (!original || !registration || !original.includes('AuthorizationManager.promises.canUserReadProject(') ||
      !original.includes('return _redirectToRestricted(req, res, next)')) {
    throw Error('Unsupported batch authorization middleware')
  }
  const guard = original.replace('ensureUserCanReadMultipleProjects', name)
    .replace('AuthorizationManager.promises.canUserReadProject(', 'AuthorizationManager.promises.canUserWriteProjectContent(')
    .replaceAll('canRead', 'canWrite')
    .replace('return _redirectToRestricted(req, res, next)', 'return HttpErrorHandler.forbidden(req, res)')
  // Cached logs and DOCX conversions are outside the PDF/ZIP policy.
  const entry = `ensureUserCanExportProjects: expressify(ensureUserCanExportProjects),
  ensureUserCanExportFile(req, res, next) {
    const { filename, type } = req.params
    const needsWrite = filename ? /\\.(pdf|zip)$/i.test(filename) : ['html', 'markdown'].includes(type)
    const guard = needsWrite ? ensureUserCanWriteProjectContent : ensureUserCanReadProject
    return expressify(guard)(req, res, next)
  },`
  if (!auth.includes(name)) {
    auth = auth.replace(original, () => guard + '\n\n' + original)
      .replace(registration, () => entry + '\n  ' + registration)
  }
  if (!auth.includes(guard) || !auth.includes(entry)) throw Error('Invalid export guard')
  return { router, auth }
}

function patchPackageRoute(router) {
  const marker = '  EditorRouter.apply(webRouter, privateApiRouter)'
  const imports = `import ayakaPackages from './ayaka-packages.cjs'
import { Project as AyakaProject } from './models/Project.mjs'
import { User as AyakaUser } from './models/User.mjs'
import AyakaAuthorization from './Features/Authorization/AuthorizationManager.mjs'
`
  const registration = `  webRouter.post('/project/:Project_id/ayaka-packages',
    AuthenticationController.requireLogin(),
    ayakaPackages({ SessionManager, AuthorizationManager: AyakaAuthorization, Project: AyakaProject, User: AyakaUser }))
`
  if (router.includes(registration) && router.includes(imports)) return router
  if (!router.includes(marker) || router.includes('ayaka-packages')) throw Error('Unsupported package route')
  return imports + router.replace(marker, registration + marker)
}

function patchGuestLogin(controller) {
  const marker = 'UserSessionsManager.trackSession(user, req.sessionID, function () {})'
  const hook = 'ayakaCollab.guestLogin(user)'
  if (controller.includes(hook)) return controller
  if (controller.split(marker).length !== 2) throw Error('Unsupported login callback')
  return "import ayakaCollab from '../../ayaka-packages.cjs'\n" +
    controller.replace(marker, marker + '\n      ' + hook)
}

// Keep authorization, audit events and the real session untouched. Only tag
// document-updater history writes made within this authenticated MCP upload.
const mcpAuthor = '0000000000006179616b616d'
function patchHistory(history, uploads, updater, editor, native) {
  function replaceOnce(text, anchor, replacement) {
    if (text.includes(replacement)) return text
    if (text.split(anchor).length !== 2) throw Error('Unsupported history hook: ' + anchor)
    return text.replace(anchor, () => replacement)
  }
  const host = "/@ayaka\\.local$/i.test(SessionManager.getSessionUser(req.session)?.email || '')"
  const inject = 'const data = await HistoryManager.promises.injectUserDetails(body)'
  // Resolve only the reserved author. injectUserDetails preserves object entries.
  history = replaceOnce(history, inject, `const ayakaName = ${host} ? 'MCP' : '房主'
  for (const entry of body.diff ?? body.updates ?? []) {
    // Earlier launcher versions supplied the origin without an author.
    if (entry.meta?.origin?.kind === 'ayaka-mcp' &&
        (!entry.meta.users || (Array.isArray(entry.meta.users) && entry.meta.users.every(id => id == null)))) {
      entry.meta.users = ['${mcpAuthor}']
    }
    if (!Array.isArray(entry.meta?.users)) continue
    entry.meta.users = entry.meta.users.map(id => id === '${mcpAuthor}'
      ? { id, first_name: ayakaName, last_name: '', email: '' } : id)
  }
  ${inject}`)
  const storage = "import AyakaContext from '../../infrastructure/AsyncLocalStorage.mjs'\n"
  function wrapWrites(controller, handlers) {
    if (!controller.includes(storage)) controller = storage + controller
    const wrapper = `function ayakaWrite(handler) {
  return expressify(async (req, res, next) => {
    if (req.get('X-Ayaka-Source') !== 'ayaka-mcp' || !(${host})) return handler(req, res, next)
    const { storage } = AyakaContext
    return storage.run({ ...storage.getStore(), ayakaMcp: true }, () => handler(req, res, next))
  })
}`
    if (!controller.includes(wrapper)) controller += '\n' + wrapper + '\n'
    for (const name of handlers) {
      controller = replaceOnce(controller, name + ': expressify(' + name + '),', name + ': ayakaWrite(' + name + '),')
    }
    return controller
  }
  uploads = wrapWrites(uploads, ['uploadFile'])
  editor = wrapWrites(editor, ['addDoc', 'addFolder', 'renameEntity', 'moveEntity', 'deleteDoc', 'deleteFile', 'deleteFolder'])
  // Native MCP file tools use the same edit source as normal Git pushes.
  // Tag the authenticated MCP request itself, never the shared Git source.
  if (native) {
    const nativeStorage = storage.replace('../../infrastructure', '../../../../app/src/infrastructure')
    if (!native.includes(nativeStorage)) native = nativeStorage + native
    const handle = 'await transport.handleRequest(req, res, req.body)'
    native = replaceOnce(native, handle, `const { storage } = AyakaContext
  const ayakaMcp = /@ayaka\\.local$/i.test(req.oauth_user?.email || '')
  await storage.run({ ...storage.getStore(), ayakaMcp }, () => transport.handleRequest(req, res, req.body))`)
  }
  if (!updater.includes(storage)) updater = storage + updater
  const author = `AyakaContext.storage.getStore()?.ayakaMcp ? '${mcpAuthor}' : userId`
  updater = replaceOnce(updater, 'updates,\n      userId,\n      version: projectVersion,',
    `updates,\n      userId: ${author},\n      version: projectVersion,`)
  updater = replaceOnce(updater, 'lines: docLines,\n        source,\n        user_id: userId,',
    `lines: docLines,\n        source,\n        user_id: ${author},`)
  return { history, uploads, updater, editor, native }
}

if (require.main === module) {
  const root = '/overleaf/services/web/app/src'
  const authPath = path.join(root, 'Features/Authorization/AuthorizationMiddleware.mjs')
  const routerPath = path.join(root, 'router.mjs')
  const read = file => fs.readFileSync(file, 'utf8')
  const { router, auth } = patchDownloads(read(routerPath), read(authPath))
  const historyPath = path.join(root, 'Features/History/HistoryController.mjs')
  const loginPath = path.join(root, 'Features/Authentication/AuthenticationController.mjs')
  const uploadsPath = path.join(root, 'Features/Uploads/ProjectUploadController.mjs')
  const updaterPath = path.join(root, 'Features/DocumentUpdater/DocumentUpdaterHandler.mjs')
  const editorPath = path.join(root, 'Features/Editor/EditorHttpController.mjs')
  const nativePath = path.join(root, '../../modules/mcp-server/app/src/McpController.mjs')
  const { history, uploads, updater, editor, native } = patchHistory(read(historyPath), read(uploadsPath),
    read(updaterPath), read(editorPath), fs.existsSync(nativePath) ? read(nativePath) : null)
  // Install the new middleware before referencing it in the router.
  const syncFile = '/tmp/ayaka-sync-review.cjs'
  const sync = require(syncFile)
  const du = '/overleaf/services/document-updater/'
  const app = du + 'app.js', controller = du + 'app/js/HttpController.js', manager = du + 'app/js/DocumentManager.js'
  const updated = sync.patchUpdater(read(app), read(controller), read(manager))
  const duChanges = [[manager, updated.manager], [controller, updated.controller], [app, updated.app]]
    .filter(([file, content]) => read(file) !== content)
  const packages = read('/tmp/ayaka-collab-packages.cjs')
  const changes = [[path.join(root, 'ayaka-packages.cjs'), packages], [loginPath, patchGuestLogin(read(loginPath))],
    [historyPath, history], [uploadsPath, uploads], [updaterPath, updater], [editorPath, editor],
    ...(native ? [[nativePath, native]] : []), [authPath, auth],
    [path.join(root, 'ayaka-sync.cjs'), read(syncFile)], [routerPath, sync.patchRouter(patchPackageRoute(router))]].filter(([file, content]) => !fs.existsSync(file) || read(file) !== content)
  const services = []
  for (const [list, name, flag] of [
    [duChanges, 'document-updater-overleaf', '/tmp/ayaka-updater-restart'],
    [changes, 'web-overleaf', '/tmp/ayaka-export-restart'],
  ]) {
    if (list.length || fs.existsSync(flag)) {
      fs.writeFileSync(flag, '')
      services.push([name, flag])
    }
  }
  for (const [file, content] of [...duChanges, ...changes]) {
    const temp = file + '.ayaka' + path.extname(file)
    fs.writeFileSync(temp, content, { mode: 0o644 })
    execFileSync(process.execPath, ['--check', temp])
    fs.renameSync(temp, file)
  }
  async function restart() {
    for (const [name, flag] of services) {
      await restartService('/etc/service/' + name)
      fs.unlinkSync(flag)
    }
  }
  restart().catch(error => {
    console.error(error.message)
    process.exitCode = 1
  })
}
module.exports = patchDownloads
module.exports.patchPackageRoute = patchPackageRoute
module.exports.patchHistory = patchHistory
module.exports.patchGuestLogin = patchGuestLogin
