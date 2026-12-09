// Writes the demo product photos out of the base64 modules in src/demo into public/photos,
// and prints the map that src/demo/photos.ts holds.
//
// The demo used to import every photo as a base64 string, which put roughly 500 KB on the
// critical path of the first load. The photos are real files now; run this only when the
// base64 modules change.
//
//   node scripts/extract-photos.mjs
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { dirname, join } from 'node:path'

const here = dirname(fileURLToPath(import.meta.url))
const root = join(here, '..')
const sources = ['photosBase.ts', 'photosMore1.ts', 'photosMore2.ts', 'photosMore3.ts']
const outDir = join(root, 'public', 'photos')
mkdirSync(outDir, { recursive: true })

const photos = new Map()
for (const file of sources) {
  const text = readFileSync(join(root, 'src', 'demo', file), 'utf8')
  const entries = text.matchAll(/'([^']+)':\s*(\[[^\]]*\]|'data:image[^']*')/g)
  for (const [, name, value] of entries) {
    const uris = [...value.matchAll(/data:image\/jpeg;base64,([A-Za-z0-9+/=]+)/g)].map((m) => m[1])
    if (!uris.length) continue
    if (!photos.has(name)) photos.set(name, [])
    photos.get(name).push(...uris)
  }
}

const slug = (name) => name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '')
let bytes = 0
const lines = []
for (const [name, uris] of photos) {
  const urls = uris.map((b64, i) => {
    const file = `${slug(name)}-${i + 1}.jpg`
    const data = Buffer.from(b64, 'base64')
    writeFileSync(join(outDir, file), data)
    bytes += data.length
    return `\`\${base}photos/${file}\``
  })
  lines.push(`  '${name}': [${urls.join(', ')}],`)
}

console.log(`wrote ${[...photos.values()].flat().length} photos, ${(bytes / 1024).toFixed(0)} KB, into public/photos`)
console.log('\nUpdate src/demo/photos.ts to:\n')
console.log(lines.join('\n'))
