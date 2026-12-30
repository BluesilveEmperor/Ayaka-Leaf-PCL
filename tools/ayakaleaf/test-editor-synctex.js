'use strict'
const assert = require('node:assert/strict')
const test = require('node:test')
const vm = require('node:vm')
const fs = require('node:fs')
const path = require('node:path')
const { execFileSync } = require('node:child_process')
const bridge = fs.readFileSync(path.join(__dirname, '../../Plain Craft Launcher 2/Resources/ayakaleaf/editor-synctex.js'), 'utf8')

async function select(text, from, to, getRects, gz, file = 'table.tex', second) {
  let response
  const requested = []
  const view = { state: { selection: { main: { from, to, head: from } },
    doc: { toString: () => text, lineAt: pos => ({ number: text.slice(0, pos).split('\n').length }) }
  }, dom: { contains: () => true } }
  const window = {
    overleaf: { unstable: { store: { get: () => view } } },
    setTimeout(fn, ms) { return setTimeout(fn, ms).unref() }, clearTimeout,
    getSelection: () => ({ anchorNode: {} }),
    dispatchEvent(e) {
      if (e.type === 'cursor:editor:syncToPdf') {
        response = window.fetch('/project/12345678/sync/code?file=' + file + '&line=1&column=0&buildId=test')
      }
    },
    async fetch(url) {
      if (url === '/synctex.gz') return new Response(gz)
      const line = Number(new URL(url, 'https://example.invalid').searchParams.get('line'))
      requested.push(line)
      return Response.json({ pdf: await getRects(line) })
    }
  }
  vm.runInNewContext(bridge, { window, Headers, Response, Blob, AbortController, Request, DecompressionStream, setTimeout, clearTimeout,
    location: { pathname: '/project/12345678' }, document: { addEventListener() {}, querySelector: () => true },
    CustomEvent: class { constructor(type) { this.type = type } }, MutationObserver: class {} })
  if (gz) {
    window.__ayakaNoteCompile(Response.json({ outputFiles: [{ path: 'output.synctex.gz', url: '/synctex.gz', build: 'test' }] }))
    await new Promise(resolve => setImmediate(resolve))
  }
  window.__ayakaSyncSelectionNow()
  if (second) {
    const first = response
    view.state.selection = { main: { ...second, head: second.from } }
    window.__ayakaSyncSelectionNow()
    return Promise.all([first, response].map(async r => (await (await r).json()).pdf))
  }
  return { requested, pdf: response ? (await (await response).json()).pdf : [] }
}

const source = ['\\begin{table*}', '\\caption{Title}', '\\begin{tabular}{cc}',
  'A & B \\\\', '$x$ & C \\\\', 'D & E \\\\', '\\end{tabular}', '\\end{table*}'].join('\n')
const row = (line, page = 1) => ({ page, h: 90, v: line * 20, height: 10, width: 150 })

test('whole table overrides nested math and combines rows, caption and tabular box', async () => {
  const { requested, pdf } = await select(source, 0, source.length, n => [row(n), row(n)])
  assert.deepEqual(requested.sort(), [2, 4, 5, 6, 7])
  assert.deepEqual(pdf, [{ page: 1, h: 90, v: 40, height: 110, width: 150 }])
  const pos = source.indexOf('$x$')
  const formula = await select(source, pos, pos + 3, n => [row(n)])
  assert.deepEqual(formula.requested, [5])
  const commented = '% ' + source.replaceAll('\n', '\n% ')
  assert.deepEqual((await select(commented, 0, commented.length, () => [])).requested, [])
})

test('a label beside the float does not reduce a table selection to its inline formula', async () => {
  const text = source + '\n\\label{tab:example}'
  const { pdf } = await select(text, 0, text.length, n => [row(n)])
  assert.deepEqual(pdf, [{ page: 1, h: 90, v: 40, height: 110, width: 150 }])
})

test('a slow earlier table cannot overwrite the next selection', async () => {
  const text = source + '\n' + source
  const [earlier, current] = await select(text, 0, source.length, async n => {
    if (n === 7) await new Promise(resolve => setTimeout(resolve, 50))
    return [row(n)]
  }, null, 'table.tex', { from: source.length + 1, to: text.length })
  assert.deepEqual(current, [{ page: 1, h: 90, v: 200, height: 110, width: 150 }])
  assert.deepEqual(earlier, current)
})

test('long tables include first and final rows, remain bounded, and split by page', async () => {
  const text = ['\\begin{longtable}{lr}', ...Array(500).fill('A & B \\\\'), '\\end{longtable}'].join('\n')
  const { requested, pdf } = await select(text, 0, text.length,
    n => [row(n % 250, n <= 251 ? 1 : 2)])
  assert.ok(requested.length <= 8 && requested.includes(2) && requested.includes(501))
  assert.deepEqual(pdf.map(r => r.page), [1, 2])
})

test('cached SyncTeX boxes cover intermediate pages without extra requests', async () => {
  const gz = require('node:zlib').gzipSync('Input:1:./table.tex\n{2\n(1,5:6553600,13107200:6553600,655360,65536\n')
  const { pdf } = await select(source, 0, source.length, n => [row(n, n < 5 ? 1 : 3)], gz)
  assert.deepEqual(pdf.map(r => r.page), [1, 2, 3])
  assert.ok(pdf[1].height > 10)
})

test('local TeX Live fixture', { skip: !process.env.AYAKA_TEST_TEXLIVE }, async t => {
  const dir = fs.mkdtempSync(path.join(require('node:os').tmpdir(), 'ayaka-table-'))
  t.after(() => {
    for (const ext of ['tex', 'aux', 'log', 'pdf', 'synctex.gz'])
      fs.rmSync(path.join(dir, 'table.' + ext), { force: true })
    fs.rmdirSync(dir)
  })
  const tex = path.join(dir, 'table.tex')
  const text = String.raw`\documentclass{article}
\usepackage{booktabs,longtable}
\begin{document}
Some text before.
\begin{table}[ht]
\centering
\caption{Three values}
\begin{tabular}{lcr}
\toprule
A & B & C \\
\midrule
left & $x^2$ & right \\
foo & bar & baz \\
\bottomrule
\end{tabular}
\end{table}
Some text after.
\end{document}`
  fs.writeFileSync(tex, text)
  execFileSync('pdflatex', ['-no-shell-escape', '-halt-on-error', '-synctex=1', tex], { cwd: dir })
  const from = text.indexOf('\\begin{table}')
  const to = text.indexOf('\\end{table}') + 11
  const gz = fs.readFileSync(tex.replace(/\.tex$/, '.synctex.gz'))
  const result = await select(text, from, to, n => {
    const out = execFileSync('synctex', ['view', '-i', n + ':1:' + tex, '-o', tex.replace(/\.tex$/, '.pdf')], { encoding: 'utf8' })
    return [...out.replaceAll('\r', '').matchAll(/Page:(\d+)\nx:.*\ny:.*\nh:(.*)\nv:(.*)\nW:(.*)\nH:(.*)/g)]
      .map(([, page, h, v, width, height]) => ({ page: +page, h: +h, v: +v, width: +width, height: +height }))
  }, gz)
  assert.equal(result.pdf.length, 1)
  const box = result.pdf[0]
  assert.ok(box.v - 10 <= 157 && box.v - 10 > 145 && box.v - 10 + box.height >= 211)
})
