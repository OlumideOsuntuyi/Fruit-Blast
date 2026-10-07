import { createRequire } from 'node:module'
import { readFileSync, writeFileSync } from 'node:fs'
import { decodeShareCode, encodeShareCode, normalizeDNA, renderSVG, dnaHash } from 'file:///C:/Dev/Ark Play/packages/avatar-engine/src/index.ts'
const { Resvg } = createRequire('C:/Dev/Ark Play/packages/avatar-engine/package.json')('@resvg/resvg-js')

const src = readFileSync('C:/Unity/Fruit Blast/Assets/Scripts/Characters/FarmCharacters.cs', 'utf8')
const re = /new FarmCharacter\("([a-z-]+)",[^\n]*\n\s*"([A-Za-z0-9_-]+)"/g
const out: any[] = []
const png = (svg: string, w: number) => new Resvg(svg, { font: { loadSystemFonts: false }, fitTo: { mode: 'width', value: w } }).render().asPng()
for (const m of src.matchAll(re)) {
  const [, id, code] = m
  let dna: any = decodeShareCode(code)
  const before = { ...dna.sections.style }
  dna = normalizeDNA({ ...dna, sections: { ...dna.sections, style: { ...dna.sections.style, outline: 0, shading: 'cel', detail: 'medium' } } })
  const next = encodeShareCode(dna)
  if (dnaHash(decodeShareCode(next)) !== dnaHash(dna)) throw new Error('roundtrip ' + id)
  writeFileSync(`png/${id}_full.png`, png(renderSVG(dna, { crop: 'full', view: 'side', size: 384, background: false }), 384))
  writeFileSync(`png/${id}_portrait.png`, png(renderSVG(dna, { crop: 'portrait', size: 256 }), 256))
  // the old look too, for a side-by-side check
  const old: any = decodeShareCode(code)
  writeFileSync(`png/${id}_old_full.png`, png(renderSVG(old, { crop: 'full', view: 'side', size: 384, background: false }), 384))
  out.push({ id, old: code, code: next, styleBefore: before, styleAfter: dna.sections.style })
}
writeFileSync('codes.json', JSON.stringify(out, null, 2))
console.log(out.map(o => `${o.id}: ${JSON.stringify(o.styleBefore)} -> ${o.code.length} chars`).join('\n'))
