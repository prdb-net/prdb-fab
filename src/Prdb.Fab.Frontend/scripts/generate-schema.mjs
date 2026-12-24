// ADR 0040: the frontend's types come from the committed OpenAPI document. This
// writes the part of it the frontend compiles against, which is the schemas;
// requests are plain fetch, so nothing reads the paths.
//
// It knows the keywords ASP.NET Core writes for this API today and stops at any
// other, so that a type is never silently wrong. Teach it the new one then.
//
// Usage: node scripts/generate-schema.mjs <openapi.json> <schema.d.ts>
import { readFileSync, writeFileSync } from 'node:fs'

const [source, target] = process.argv.slice(2)
const { schemas } = JSON.parse(readFileSync(source, 'utf8')).components

const known = new Set([
  '$ref', 'type', 'enum', 'oneOf', 'properties', 'required', 'items', 'default',
  // Read past: TypeScript has no way to say these.
  'format', 'pattern', 'description',
])
const primitives = { string: 'string', integer: 'number', number: 'number', boolean: 'boolean', null: 'null' }
const reference = '#/components/schemas/'

const key = (name) => (/^[A-Za-z_$][\w$]*$/.test(name) ? name : JSON.stringify(name))
const union = (parts) => [...new Set(parts)].join(' | ')

function typeOf(schema, at, indent) {
  for (const word of Object.keys(schema)) {
    if (!known.has(word)) throw new Error(`${at}: this generator does not know "${word}".`)
  }

  if (schema.$ref) {
    const name = schema.$ref.slice(reference.length)
    if (!schema.$ref.startsWith(reference) || !(name in schemas)) {
      throw new Error(`${at}: ${schema.$ref} is not a schema in this document.`)
    }
    return `components["schemas"][${JSON.stringify(name)}]`
  }

  if (schema.enum) return union(schema.enum.map((value) => JSON.stringify(value)))
  if (schema.oneOf) return union(schema.oneOf.map((part) => typeOf(part, at, indent)))

  return union([schema.type].flat().map((kind) => {
    if (kind === 'object') return objectOf(schema, at, indent)
    if (kind === 'array') return arrayOf(schema, at, indent)
    if (Object.hasOwn(primitives, kind)) return primitives[kind]
    throw new Error(`${at}: this generator does not know the type ${JSON.stringify(kind)}.`)
  }))
}

function arrayOf(schema, at, indent) {
  if (!schema.items) throw new Error(`${at}: an array that does not say what it holds.`)
  const item = typeOf(schema.items, `${at}[]`, indent)
  return item.includes(' | ') ? `(${item})[]` : `${item}[]`
}

function objectOf(schema, at, indent) {
  if (!schema.properties) return 'Record<string, never>'

  const inner = `${indent}  `
  const lines = Object.entries(schema.properties).map(([name, property]) => {
    // A property with a default is always sent, listed as required or not.
    const present = schema.required?.includes(name) || 'default' in property
    return `${inner}${key(name)}${present ? '' : '?'}: ${typeOf(property, `${at}.${name}`, inner)}\n`
  })
  return `{\n${lines.join('')}${indent}}`
}

const body = Object.entries(schemas)
  .map(([name, schema]) => `    ${key(name)}: ${typeOf(schema, name, '    ')}\n`)
  .join('')

writeFileSync(target, `// Generated from openapi.json by \`npm run generate:api\`. Do not edit.

export interface components {
  schemas: {
${body}  }
}
`)
