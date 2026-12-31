'use strict'
// node --test tools/ayakaleaf/test-gallery-download.js
// AYAKA_GALLERY_REPO points to a local collection clone for the optional full test.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { execFileSync } = require('node:child_process')
const { createHash } = require('node:crypto')
const JSZip = require('../../PCL.Core/Ayakaleaf/Assets/jszip.min.js')
const dir = path.resolve(__dirname, '../../Plain Craft Launcher 2/Resources/ayakaleaf/gallery')
const script = fs.readFileSync(path.join(dir, 'gallery.js'), 'utf8')
const catalog = fs.readFileSync(path.join(dir, 'catalog.js'), 'utf8')
const options = JSON.parse(catalog.slice(catalog.indexOf('['), catalog.lastIndexOf(']') + 1))
  .flatMap(row => Object.values(row.options)).filter(o => o.files)

function browser(download) {
  const stored = new Map()
  const caches = { open: async () => ({
    match: url => stored.get(url)?.clone(),
    put: (url, res) => stored.set(url, res)
  }) }
  const source = script.slice(script.indexOf('class TemplateError'), script.indexOf('async function action('))
  const collect = new Function('fetch', 'caches', 'JSZip', source + '\nreturn collectProject')(download, caches, JSZip)
  return { stored, collect }
}

test('browser fetches only on demand, caches verified sources and rejects corrupt bytes', async () => {
  const bytes = Buffer.from('fontset=windows')
  const file = { path: 'test/main.tex', size: bytes.length,
    sha256: createHash('sha256').update(bytes).digest('hex'), replace: [['windows', 'fandol']] }
  const opt = { revision: 'a'.repeat(40), files: { 'main.tex': file } }
  let calls = 0, payload = bytes
  const { collect, stored } = browser(async (url, init) => {
    calls++
    assert.equal(init.credentials, 'omit')
    assert.ok(url.endsWith('/' + opt.revision + '/test/main.tex'))
    return new Response(payload)
  })
  assert.equal(calls, 0)
  const zip = await JSZip.loadAsync(await (await collect(opt)).arrayBuffer())
  assert.equal(await zip.file('main.tex').async('string'), 'fontset=fandol')
  await collect(opt)
  assert.equal(calls, 1)
  stored.set([...stored.keys()][0], new Response(Buffer.alloc(bytes.length)))
  await collect(opt)
  assert.equal(calls, 2)
  stored.clear()
  payload = Buffer.alloc(bytes.length)
  await assert.rejects(collect(opt), /校验失败/)
  assert.equal(stored.size, 0)
  payload = bytes
  await collect(opt)
  assert.equal(stored.size, 1)
})

test('pinned source files produce complete uploadable archives', {skip: !process.env.AYAKA_GALLERY_REPO}, async () => {
  assert.equal(options.length, 3)
  for (const option of options) {
    const { collect } = browser(url => {
      const source = decodeURIComponent(url.split('/' + option.revision + '/')[1])
      return new Response(execFileSync('git', ['-C', process.env.AYAKA_GALLERY_REPO,
        'show', option.revision + ':' + source], {maxBuffer: 8388608}))
    })
    const zip = await JSZip.loadAsync(await (await collect(option)).arrayBuffer(), {checkCRC32:true})
    assert.ok(zip.file('main.tex'))
    assert.deepEqual(Object.keys(zip.files).filter(n => !n.endsWith('/')).sort(), Object.keys(option.files).sort())
    if (option.id === 'lsu-bachelor') assert.match(await zip.file('lsu-thesis.cls').async('string'), /fontset=fandol/)
    if (option.id === 'xjnu-master') assert.ok(zip.file('academic/cover.jpg'))
  }
})
