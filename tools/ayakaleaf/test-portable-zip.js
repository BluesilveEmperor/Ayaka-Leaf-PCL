// node tools/ayakaleaf/test-portable-zip.js
'use strict'
const assert = require('node:assert/strict')
const JSZip = require('../../PCL.Core/Ayakaleaf/Assets/jszip.min.js')
const { convert, shortName } = require('../../PCL.Core/Ayakaleaf/Assets/portable-zip.js')

async function test() {
  const raw = new JSZip()
  raw.file('main.tex', String.raw`\documentclass{article}
\newcommand{\figcell}[1]{\includegraphics[width=\linewidth]{#1}}
\input{chapters/intro}
\figcell{"Figs/Color Balance/001"}
\includegraphics{Figs/photo}
\includegraphics{Figs/mixed}
% \includegraphics{Figs/photo}
\begin{verbatim}\includegraphics{Figs/photo}\end{verbatim}
`)
  raw.file('chapters/intro.tex', '\\includegraphics{图表/图片}')
  raw.file('图表/图片.png', 'png')
  raw.file('Figs/Color Balance/001.png', 'space')
  raw.file('Figs/photo.jpeg', 'photo')
  raw.file('Figs/mixed.jpg', 'jpeg')
  raw.file('Figs/mixed.pdf', 'pdf')
  raw.file('ayaka-img-1.png', 'existing')
  const read = z => z.generateAsync({ type: 'uint8array', compression: 'DEFLATE' })
    .then(bytes => JSZip.loadAsync(bytes, { checkCRC32: true }))
  const zip = await read(raw)
  const result = await convert(zip)
  assert.equal(result.main, 'main.tex')
  assert.equal(result.aliases.size, 2)
  assert.equal(result.warnings.size, 0)
  const output = await read(zip)
  const text = name => output.file(name).async('string')
  const main = await text('main.tex')
  assert.match(main, /\\input\{chapters\/intro\.tex\}/)
  assert.match(main, /\\includegraphics\{Figs\/photo\.jpeg\}/)
  assert.match(main, /\\includegraphics\{Figs\/mixed\}/)
  assert.match(main, /% \\includegraphics\{Figs\/photo\}/)
  assert.match(main, /\\begin\{verbatim\}\\includegraphics\{Figs\/photo\}/)
  assert.equal(await text('ayaka-img-1.png'), 'existing')
  for (const [original, alias] of result.aliases) {
    assert.equal(await text(original), await text(alias))
    assert.ok((main + await text('chapters/intro.tex')).includes('{' + alias + '}'))
  }
  assert.ok(shortName('project'.repeat(30) + '.zip', '1234567890').length < 64)
  const bad = new JSZip()
  bad.file('../outside.tex', 'hidden')
  await assert.rejects(async () => convert(await read(bad)), /路径不安全/)
  console.log('PASS portable ZIP: UTF-8, nested inputs, aliases, untouched originals, ambiguity, unsafe paths')
}
test().catch(err => { console.error(err); process.exitCode = 1 })
