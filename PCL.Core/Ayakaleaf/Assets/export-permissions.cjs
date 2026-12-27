const fs = require('node:fs')
const path = require('node:path')
const { execFileSync, spawnSync } = require('node:child_process')
const { setTimeout: delay } = require('node:timers/promises')

async function restartWeb() {
  // WSLC reports the container running before runsv opens its control pipe.
  const service = '/etc/service/web-overleaf'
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
  throw Error('Web 服务重启失败：' + detail)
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

if (require.main === module) {
  const root = '/overleaf/services/web/app/src'
  const authPath = path.join(root, 'Features/Authorization/AuthorizationMiddleware.mjs')
  const routerPath = path.join(root, 'router.mjs')
  const read = file => fs.readFileSync(file, 'utf8')
  const { router, auth } = patchDownloads(read(routerPath), read(authPath))
  // Install the new middleware before referencing it in the router.
  const changes = [[authPath, auth], [routerPath, router]].filter(([file, content]) => read(file) !== content)
  for (const [file, content] of changes) {
    const temp = file + '.ayaka.mjs'
    fs.writeFileSync(temp, content, { mode: 0o644 })
    execFileSync(process.execPath, ['--check', temp])
    fs.renameSync(temp, file)
  }
  if (changes.length || fs.existsSync('/tmp/ayaka-export-restart')) {
    fs.writeFileSync('/tmp/ayaka-export-restart', '')
    restartWeb().then(() => fs.unlinkSync('/tmp/ayaka-export-restart')).catch(error => {
      console.error(error.message)
      process.exitCode = 1
    })
  }
}
module.exports = patchDownloads
