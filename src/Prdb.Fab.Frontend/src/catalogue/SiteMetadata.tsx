import { useId, useState } from 'react'
import { InfoHelp } from '../ui/InfoHelp.tsx'
import styles from './SiteMetadata.module.css'
import type { VideoPreview } from '../api/client.ts'

/** Optional upstream facts: platform and studio Network are separate relationships. */
export function SiteMetadataView({ metadata }: { metadata?: VideoPreview['siteMetadata'] }) {
  if (!metadata) return null
  const links = [...(metadata.url ? [{ label: 'Site website', url: metadata.url }] : []), ...(metadata.links ?? [])]
  if (!metadata.network && !metadata.platformTitle && !metadata.accountHandle && links.length === 0) return null
  return (
    <InfoHelp label="Site details">
      {(metadata.network || metadata.platformTitle || metadata.accountHandle) && (
        <dl className={styles.facts}>
          {metadata.network && <><dt>Network</dt><dd>{metadata.network}</dd></>}
          {metadata.platformTitle && <><dt>Platform</dt><dd>{metadata.platformTitle}</dd></>}
          {metadata.accountHandle && <><dt>Account</dt><dd>{metadata.accountHandle}</dd></>}
        </dl>
      )}
      {links.length > 0 && (
        <nav aria-label="Site links">
          {links.map((link, index) => link.url && (
            <p key={`${link.url}-${index}`}>
              <a href={link.url} rel="noopener noreferrer" target="_blank">{link.label || 'Website'}</a>
            </p>
          ))}
        </nav>
      )}
    </InfoHelp>
  )
}

/** Descriptions are text, including when upstream supplies markup. */
export function VideoDescription({ description }: { description?: string | null }) {
  const [expanded, setExpanded] = useState(false)
  const id = useId()
  const text = description?.trim()
  if (!text) return null
  const summary = text.replace(/\s+/g, ' ')
  const long = text.length > 240 || text.split('\n').length > 4
  return (
    <section aria-label="Video description">
      <p className={styles.description} id={id}>
        {long && !expanded ? summary.length > 240 ? summary.slice(0, 237).trimEnd() + '…' : summary : text}
      </p>
      {long && (
        <button aria-controls={id} aria-expanded={expanded} className={styles.expand} onClick={() => setExpanded(!expanded)} type="button">
          {expanded ? 'Show less' : 'Read full description'}
        </button>
      )}
    </section>
  )
}
