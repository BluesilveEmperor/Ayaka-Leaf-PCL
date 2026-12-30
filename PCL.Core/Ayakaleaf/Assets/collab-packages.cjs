'use strict'
// Web runs as www-data. Only the host launcher starts the other end of this
// private socket via wslc exec -i. No TCP listener or credentials go to guests.
const net = require('node:net')
const fs = require('node:fs')
const { randomUUID } = require('node:crypto')
const { createInterface } = require('node:readline')
const endpoint = '/run/ayaka-collab-packages.sock'
const unavailable = { ok: false, message: '房主未开启协作宏包管理，或连接已断开。' }

function forward(payload) {
  return new Promise(resolve => {
    const socket = net.connect(endpoint)
    let response = ''
    socket.setEncoding('utf8')
    socket.setTimeout(45000, () => socket.destroy())
    socket.once('connect', () => socket.write(JSON.stringify(payload) + '\n'))
    socket.on('data', chunk => {
      response += chunk
      if (response.length > 262144) return socket.destroy()
      if (response.includes('\n')) {
        try { resolve(JSON.parse(response)) } catch { resolve(unavailable) }
        socket.destroy()
      }
    })
    socket.once('error', () => resolve(unavailable))
    socket.once('close', () => resolve(unavailable))
  })
}

// No account, owner, project name or permission is accepted from the browser.
// Explicit editor membership excludes invitations, anonymous links and site admins.
function route({ SessionManager, AuthorizationManager, Project, User }, send = forward) {
  return async (req, res, next) => {
    try {
      res.set('Cache-Control', 'no-store')
      const userId = String(SessionManager.getLoggedInUserId(req.session) || '')
      const projectId = req.params.Project_id
      const valid = id => typeof id === 'string' && /^[0-9a-f]{24}$/.test(id)
      if (!valid(userId) || !valid(projectId)) return res.sendStatus(403)
      const user = await User.findOne({ _id: userId, suspended: { $ne: true } }, { email: 1 }).lean()
      if (!user || !/^[a-z0-9._-]{1,32}\.[0-9a-f]{4}@collab\.ayaka\.local$/.test(user.email))
        return res.sendStatus(403)
      const { action, name = '', scope = 'installed', query = '', page = 1 } = req.body || {}
      if (!['check', 'list', 'install', 'remove'].includes(action) ||
          !['installed', 'available', 'all'].includes(scope) ||
          typeof name !== 'string' || name.length > 128 ||
          typeof query !== 'string' || query.length > 100 ||
          !Number.isInteger(page) || page < 1 || page > 10000)
        return res.sendStatus(400)
      const project = await Project.findOne({
        _id: projectId, collaberator_refs: userId, owner_ref: { $ne: userId },
        deletedByExternalDataSource: { $ne: true },
      }, { name: 1, owner_ref: 1 }).lean()
      const editor = project && await AuthorizationManager.promises.canUserWriteProjectContent(userId, projectId, null)
      const owner = editor && await User.findOne({ _id: project.owner_ref }, { email: 1 }).lean()
      const allowed = !!owner?.email
      const write = action === 'install' || action === 'remove'
      if (!allowed && !write) return res.sendStatus(403)
      // Keep nginx's upstream connection alive during downloads. All changes
      // are synchronous from the caller's point of view, and never auto-replayed.
      res.type('application/json')
      const timer = setInterval(() => { if (!res.destroyed) res.write(' \n') }, 15000)
      try {
        const result = await send({ action, name, scope, query, page, userId, email: user.email,
          projectId, project: allowed ? project.name : '', owner: owner?.email || '', allowed })
        if (!allowed || result.denied) {
          if (!res.headersSent) res.status(403)
          return res.end(JSON.stringify({ ok: false, denied: true, message: '仅限房主项目的在线编辑成员。' }))
        }
        res.end(JSON.stringify(result))
      } finally { clearInterval(timer) }
    } catch (e) { next(e) }
  }
}
module.exports = route

// Notification only. No guest-supplied address, session cookie or password
// crosses the bridge, and an absent launcher must never delay login.
module.exports.guestLogin = function (user, send = forward) {
  if (!/^[a-z0-9._-]{1,32}\.[0-9a-f]{4}@collab\.ayaka\.local$/.test(user?.email)) return
  void send({ action: 'guest-login', email: user.email }).catch(() => {})
}

function bridge() {
  const clients = new Map()
  const server = net.createServer(socket => {
    const id = randomUUID()
    let buffer = '', sent = false
    socket.setEncoding('utf8')
    socket.setTimeout(5000, () => socket.destroy())
    socket.on('error', () => socket.destroy())
    socket.on('close', () => clients.delete(id))
    socket.on('data', chunk => {
      buffer += chunk
      if (sent || buffer.length > 8192 || clients.size >= 32) return socket.destroy()
      if (!buffer.includes('\n')) return
      let request
      try { request = JSON.parse(buffer) } catch { return socket.destroy() }
      sent = true
      socket.setTimeout(0)
      clients.set(id, socket)
      process.stdout.write(JSON.stringify({ id, request }) + '\n')
    })
  })
  const input = createInterface({ input: process.stdin })
  input.on('line', line => {
    try {
      const { id, result } = JSON.parse(line)
      const client = clients.get(id)
      if (client) client.end(JSON.stringify(result) + '\n')
    } catch { /* malformed frame */ }
  })
  input.on('close', () => process.exit(0))
  server.on('error', err => {
    if (err.code !== 'EADDRINUSE') throw err
    const probe = net.connect(endpoint)
    probe.once('connect', () => process.exit(2))
    probe.once('error', e => {
      if (e.code !== 'ECONNREFUSED') throw e
      fs.unlinkSync(endpoint)
      server.listen(endpoint)
    })
  })
  process.umask(0o077)
  server.once('listening', () => {
    fs.chownSync(endpoint, 0, 33) // www-data
    fs.chmodSync(endpoint, 0o660)
    process.stdout.write('ready\n')
    setInterval(() => {
      for (const socket of clients.values()) socket.write(' ')
    }, 15000).unref()
  })
  server.listen(endpoint)
}
if (require.main === module) bridge()
