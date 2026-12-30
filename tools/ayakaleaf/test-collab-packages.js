'use strict'
const test = require('node:test')
const assert = require('node:assert/strict')
const route = require('../../PCL.Core/Ayakaleaf/Assets/collab-packages.cjs')
const { patchPackageRoute } = require('../../PCL.Core/Ayakaleaf/Assets/export-permissions.cjs')

test('package route is authenticated and installed exactly once', () => {
  const patched = patchPackageRoute('  EditorRouter.apply(webRouter, privateApiRouter)')
  assert.match(patched, /ayaka-packages',\s*AuthenticationController.requireLogin\(\)/)
  assert.equal(patchPackageRoute(patched), patched)
})

test('trust session and current editor membership only, including after revocation', async () => {
  const userId = '1'.repeat(24), projectId = '2'.repeat(24), owner = '3'.repeat(24)
  const email = 'guest.1234@collab.ayaka.local'
  let member = true, editor = true
  const sent = []
  const model = lookup => ({ findOne: query => ({ lean: async () => lookup(query) }) })
  const handler = route({
    SessionManager: { getLoggedInUserId: session => session.id },
    User: model(q => q._id === userId ? { email } : { email: 'host@example.com' }),
    Project: model(q => {
      assert.equal(q._id, projectId)
      assert.equal(q.collaberator_refs, userId)
      assert.equal(q.owner_ref.$ne, userId)
      return member ? { owner_ref: owner, name: 'host project' } : null
    }),
    AuthorizationManager: { promises: { canUserWriteProjectContent: async (...args) => {
      assert.deepEqual(args, [userId, projectId, null])
      return editor
    } } }
  }, async payload => { sent.push(payload); return { ok: payload.allowed } })
  async function call(action, id = userId) {
    let status = 200
    const req = { session: { id }, params: { Project_id: projectId }, body: {
      action, owner: 'fake', email: 'fake', userId: owner, projectId: owner, allowed: true, name: 'demo'
    } }
    await handler(req, { set() {}, type() {}, end() {}, sendStatus(n) { status = n },
      status(n) { status = n } }, err => { throw err })
    return status
  }
  assert.equal(await call('install', ''), 403)
  assert.equal(await call('install', owner), 403)
  assert.equal(await call('exec'), 400)
  assert.equal(sent.length, 0)
  assert.equal(await call('install'), 200)
  assert.deepEqual(sent[0], { action: 'install', owner: 'host@example.com', email, userId, projectId,
    project: 'host project', allowed: true, name: 'demo', scope: 'installed', query: '', page: 1 })
  editor = false
  assert.equal(await call('remove'), 403)
  assert.equal(sent[1].allowed, false)
  member = false
  editor = true
  assert.equal(await call('check'), 403)
  assert.equal(await call('install'), 403)
  assert.equal(sent[2].allowed, false)
})
