// node tools/ayakaleaf/test-download-shield.js
'use strict'
const assert = require('node:assert/strict')
const fs = require('node:fs')
const vm = require('node:vm')
const test = require('node:test')

const script = fs.readFileSync(require.resolve('../../PCL.Core/Ayakaleaf/Assets/download-shield-browser.js'), 'utf8')
const project = '0123456789abcdef01234567'
const build = '1a2b5bfcfe2-b9a9e29deb69b95d'
const query = '?compileGroup=standard&popupDownload=true&editorId=1234'
const pdf = '/download/project/' + project + '/build/' + build + '/output/output.pdf'
const zip = '/project/' + project + '/download/zip'

function browser(response) {
  const requests = []
  const window = {
    location: new URL('http://127.0.0.1:35866/project/' + project),
    addEventListener() {},
    fetch(url) {
      requests.push(String(url))
      return Promise.resolve(response())
    },
  }
  vm.runInNewContext(script, { window, URL, Response, Headers, console })
  const download = path => window.__ayakaDownloadShield.fetchAttachment(new URL(path, window.location))
  return { window, requests, download }
}

test('编译预览和带登录态的 PDF 下载走各自的接口，保留编译参数和文件名', async () => {
  const { window, requests, download } = browser(() => new Response('%PDF-1.7', {
    headers: { 'X-Ayaka-Disposition': 'attachment; filename="test.pdf"' },
  }))
  const preview = '/project/' + project + '/user/abc/build/' + build + '/output/output.pdf'
  await window.fetch(preview)
  const file = await download(pdf + query)
  await download(pdf.replace('/output/output', '/output/cached/output'))
  assert.deepEqual(requests, [
    '/ayaka-view' + preview.slice(0, -4),
    '/ayaka-export/pdf/' + project + '/' + build + '/output' + query,
    '/ayaka-export/pdf/' + project + '/' + build + '/cached/output',
  ])
  assert.equal(file.headers.get('Content-Disposition'), 'attachment; filename="test.pdf"')
  assert.equal(file.headers.get('Content-Type'), 'application/pdf')
  assert.equal(await file.text(), '%PDF-1.7')
})

test('原始 ZIP、便携 ZIP 和批量 ZIP 保留项目选择', async () => {
  const { requests, download } = browser(() => new Response('PK\x03\x04'))
  const file = await download(zip)
  await download(zip + '?ayaka-original=1')
  await download('/project/download/zip?project_ids=' + project)
  assert.deepEqual(requests, [
    '/ayaka-export/source/' + project,
    '/ayaka-export/source/' + project + '?ayaka-original=1',
    '/ayaka-export/sources?project_ids=' + project,
  ])
  assert.equal(file.headers.get('Content-Type'), 'application/zip')
  assert.equal(await file.text(), 'PK\x03\x04')
})

test('只读用户的 PDF 和 ZIP 下载被拒绝时保留权限错误', async () => {
  for (const path of [pdf, zip, '/project/download/zip?project_ids=' + project]) {
    const { download } = browser(() => new Response(null, { status: 403 }))
    await assert.rejects(download(path), { status: 403 })
  }
})

test('空响应、登录页和错误内容不能当作项目文件保存', async () => {
  for (const path of [pdf + query, zip]) {
    await assert.rejects(browser(() => new Response(null, { status: 204 })).download(path))
    await assert.rejects(browser(() => new Response('404', { status: 404 })).download(path))
    await assert.rejects(browser(() => new Response('<html>login</html>')).download(path))
  }
})
