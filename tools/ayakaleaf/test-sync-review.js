'use strict'
const test = require('node:test')
const assert = require('node:assert/strict')
const review = require('../../PCL.Core/Ayakaleaf/Assets/sync-review.cjs')
const { patchPackageRoute } = require('../../PCL.Core/Ayakaleaf/Assets/export-permissions.cjs')
const project = 'a'.repeat(24), user = 'b'.repeat(24), docId = 'c'.repeat(24)
const write = { action: 'merge', path: 'src/main.tex', docId, version: 5, text: 'edited\r\ntext' }

function setup() {
  const state = { member: true, write: true, status: 200, requests: [] }
  const names = { folders: [{ name: 'src', docs: [{ name: 'main.tex', _id: docId }] }] }
  const handler = review({
    SessionManager: { getLoggedInUserId: () => user, getSessionUser: () => ({ email: 'u@collab.ayaka.local' }) },
    AuthorizationManager: { promises: { canUserReadProject: () => true, canUserWriteProjectContent: () => state.write } },
    Project: { findOne(filter) {
      assert.equal(filter._id, project)
      assert.ok(filter.$or.some(x => x.readOnly_refs === user))
      return { lean: () => state.member ? { collaberator_refs: [user], rootFolder: [names] } : null }
    } },
  }, async (url, options) => {
    state.requests.push({ url, options })
    return { ok: state.status === 200, status: state.status, json: () => ({ lines: ['a', 'b'], version: 5 }) }
  })
  state.call = body => handler({ session: {}, params: { Project_id: project }, body }, {
    set() {}, sendStatus: status => status, json: value => value,
  }, error => { throw error })
  return state
}

test('only an authenticated route is installed, including on an already patched image', () => {
  const original = patchPackageRoute('  EditorRouter.apply(webRouter, privateApiRouter)')
  const router = review.patchRouter(original)
  assert.equal(review.patchRouter(patchPackageRoute(router)), router)
  assert.match(router, /ayaka-sync',\s*AuthenticationController.requireLogin\(\)/)
})

test('read-only can compare but cannot push, publish or fetch a draft PDF', async () => {
  const s = setup()
  s.write = false
  assert.deepEqual(await s.call({ ...write, action: 'read' }), { writable: false, version: 5, docId, text: 'a\nb' })
  for (const action of ['merge', 'push', 'preview']) assert.equal(await s.call({ ...write, action, writable: true }), 403)
  s.member = false
  assert.equal(await s.call({ ...write, action: 'read' }), 403)
  assert.equal(s.requests.length, 1)
})

test('write is scoped to the project tree, real user and compared version', async () => {
  const s = setup()
  assert.equal(await s.call({ ...write, expectedUser: project }), 403)
  assert.equal(await s.call({ ...write, text: '<<<<<<< 本地草稿' }), 400)
  assert.equal(await s.call({ ...write, docId: project }), 409)
  assert.equal(await s.call({ ...write, path: 'old-name.tex' }), 409)
  assert.equal(await s.call({ ...write, version: null }), 400)
  assert.equal(await s.call({ ...write, action: 'preview' }), 403)
  assert.equal(s.requests.length, 0)
  assert.deepEqual(await s.call({ ...write, user_id: project }), { ok: true })
  const { url, options } = s.requests[0]
  assert.equal(url, 'http://127.0.0.1:3003/project/' + project + '/doc/' + docId + '/ayaka-sync/5')
  assert.deepEqual(JSON.parse(options.body), { lines: ['edited', 'text'], user_id: user, source: 'ayaka-sync-merge' })
  s.status = 409
  assert.equal(await s.call({ ...write, action: 'push' }), 409)
  assert.equal(s.requests.length, 2)
  s.write = false
  assert.equal(await s.call(write), 403)
})

test('updater checks inside setDoc before diffing and leaves normal writes intact', async () => {
  const app = "app.post('/project/:project_id/doc/:doc_id', HttpController.setDoc)"
  const controller = "const result = await DocumentManager.promises.setDocWithLock(\n    projectId,\n    docId,\n    lines,\n    source,\n    userId)\nlogger.debug({ projectId, docId }, 'set doc via http')"
  const manager = "const {\n      lines: oldLines,\n      version,\n      alreadyLoaded,\n    } = snapshot\n    logger.debug(\n      { docId, projectId, oldLines, newLines }, 'write')"
  const patched = review.patchUpdater(app, controller, manager)
  assert.deepEqual(review.patchUpdater(...Object.values(patched)), patched)
  const writeDoc = new Function('originOrSource', 'snapshot', 'logger',
    'return (async()=>{const projectId=1,docId=2,newLines=[];\n' +
    patched.manager + '\nreturn originOrSource})()')
  let writes = 0
  const logger = { debug() { writes++ } }
  const snapshot = { version: 5, pathname: '/src/main.tex', alreadyLoaded: true }
  const payload = { ayakaVersion: 5, ayakaPath: 'src/main.tex', source: 'ayaka-sync-merge' }
  assert.deepEqual(await writeDoc(payload, { ...snapshot, version: 6 }, logger), { ayakaConflict: true })
  assert.deepEqual(await writeDoc(payload, { ...snapshot, pathname: 'renamed.tex' }, logger), { ayakaConflict: true })
  assert.equal(writes, 0)
  assert.equal(await writeDoc(payload, snapshot, logger), payload.source)
  assert.equal(await writeDoc('editor', snapshot, logger), 'editor')
  assert.equal(writes, 2)
})
