'use strict'
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const { AsyncLocalStorage } = require('node:async_hooks')
const { patchHistory, patchGuestLogin } = require('../../PCL.Core/Ayakaleaf/Assets/export-permissions.cjs')
const { guestLogin } = require('../../PCL.Core/Ayakaleaf/Assets/collab-packages.cjs')

const host = 'owner.11112222@ayaka.local'
const guest = 'student.1234@collab.ayaka.local'
const session = { getSessionUser: s => s }
const id = fs.readFileSync(__dirname + '/../../PCL.Core/Ayakaleaf/Agent/OverleafProjectContentService.cs', 'utf8')
  .match(/McpHistoryAuthor = "([a-f0-9]{24})"/)[1]
const sources = [
  'const data = await HistoryManager.promises.injectUserDetails(body)',
  'return {uploadFile: expressify(uploadFile),}',
  'return {updates,\n      userId,\n      version: projectVersion, lines: docLines,\n        source,\n        user_id: userId,}',
  'return {' + ['addDoc', 'addFolder', 'renameEntity', 'moveEntity', 'deleteDoc', 'deleteFile', 'deleteFolder']
    .map(name => name + ': expressify(' + name + '),').join('\n') + '}',
  'await transport.handleRequest(req, res, req.body)'
]
const patch = patchHistory(...sources)
const executable = text => text.replace(/^import .*\n/, '')

test('history and diff resolve only the MCP author, including mixed edits', async () => {
  assert.deepEqual(patchHistory(...Object.values(patch)), patch)
  const resolve = new Function('SessionManager', 'req', 'body', 'HistoryManager',
    'return (async () => {' + patch.history + '\nreturn data})()')
  for (const key of ['updates', 'diff']) {
    for (const [email, label] of [[host, 'MCP'], [guest, '房主'], [undefined, '房主']]) {
      const body = { [key]: [{ meta: { users: ['real', id, null] } }, { meta: { users: [] } },
        { meta: { users: [], origin: { kind: 'ayaka-mcp' } } },
        { meta: { users: [null], origin: { kind: 'git-bridge' } } }] }
      const data = await resolve(session, { session: { email } }, body,
        { promises: { injectUserDetails: x => x } })
      const [real, mcp, anon] = data[key][0].meta.users
      assert.equal(real, 'real')
      assert.equal(anon, null)
      assert.deepEqual(mcp, { id, first_name: label, last_name: '', email: '' })
      assert.deepEqual(data[key][1].meta.users, [])
      assert.deepEqual(data[key][2].meta.users, [mcp])
      assert.deepEqual(data[key][3].meta.users, [null])
    }
  }
})

test('upload context keeps guest and ordinary writes separate from MCP writes', async () => {
  const context = { storage: new AsyncLocalStorage() }
  const update = new Function('AyakaContext', 'userId',
    'const updates=[], projectVersion=1, docLines=[], source="test";' + executable(patch.updater))
  const upload = new Function('SessionManager', 'AyakaContext', 'uploadFile', 'expressify',
    executable(patch.uploads))(session, context, async req => {
    await new Promise(resolve => setImmediate(resolve))
    return update(context, req.session.email)
  }, x => x).uploadFile
  await Promise.all([[host, true, id], [host, false, host], [guest, true, guest]].map(async ([email, mcp, label]) => {
    const result = await upload({ session: { email }, get: () => mcp ? 'ayaka-mcp' : null })
    assert.equal(result.userId, label)
    assert.equal(result.user_id, label)
  }))
})

test('native MCP and filename writes preserve the caller identity outside history', async () => {
  const context = { storage: new AsyncLocalStorage() }
  const native = new Function('AyakaContext', 'req', 'res', 'transport',
    'return (async () => {' + executable(patch.native) + '})()')
  for (const email of [host, guest]) {
    await native(context, { oauth_user: { email } }, {}, {
      handleRequest(req) {
        assert.equal(req.oauth_user.email, email)
        assert.equal(context.storage.getStore().ayakaMcp, email === host)
      }
    })
    assert.equal(context.storage.getStore(), undefined)
  }
  assert.match(patch.editor, /renameEntity: ayakaWrite\(renameEntity\)/)
})

test('successful login publishes only guest email, through the private host bridge', () => {
  const patched = patchGuestLogin('UserSessionsManager.trackSession(user, req.sessionID, function () {})')
  assert.equal(patchGuestLogin(patched), patched)
  const events = []
  const send = async data => events.push(data)
  for (const email of [host, guest, 'x@example.com', 'a'.repeat(32) + '.abcd@collab.ayaka.local'])
    guestLogin({ email, password: 'ignored' }, send)
  assert.deepEqual(events, [guest, 'a'.repeat(32) + '.abcd@collab.ayaka.local']
    .map(email => ({ action: 'guest-login', email })))
})
