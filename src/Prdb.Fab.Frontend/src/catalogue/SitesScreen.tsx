import { useQuery } from '@tanstack/react-query'
import { useLocation, useParams } from 'react-router'

import { listSites, readSite, setFavouriteSite } from '../api/client.ts'
import { releasePath } from '../release/routes.ts'
import { PageLoading } from '../shell/LoadingScreen.tsx'
import { Icon } from '../ui/Icon.tsx'
import list from '../ui/List.module.css'
import { ListPage, ListResults } from '../ui/ListPage.tsx'
import { useListAddress } from '../ui/paging.ts'
import { SearchField } from '../ui/SearchField.tsx'
import { ContextPage, DirectoryCard, DirectoryEmpty, ScopeControl, VideoGrid, VideoPreview } from './ContextBrowse.tsx'
import styles from './ContextBrowse.module.css'
import { CardGrid, CardGridLoading } from './Grid.tsx'
import { PreferenceButton } from './PreferenceButton.tsx'
import { SiteMetadataView } from './SiteMetadata.tsx'
import { siteKey, sitesKey } from './state.ts'
import { SyncControl } from './SyncControl.tsx'

export function SitesScreen() {
  const { id } = useParams()
  return id ? <SiteScreen id={id} key={id} /> : <SiteDirectory />
}

function SiteDirectory() {
  const location = useLocation()
  const { parameters, page, change, goTo } = useListAddress()
  const search = parameters.get('search') ?? ''
  const scope = parameters.get('scope') === 'all' ? 'All' : 'Favourites'
  const heldOnly = parameters.get('held') === 'true'
  const sites = useQuery({
    queryKey: sitesKey(search, page, scope, heldOnly),
    queryFn: () => listSites(search, page, scope, heldOnly),
    placeholderData: (held) => held,
  })
  const total = Number(sites.data?.total ?? 0)

  return (
    <ListPage
      aside={<SyncControl surface="sites" />}
      busy={sites.isFetching}
      count={sites.data && total.toLocaleString('en')}
      title="Sites"
    >
      <div className={list.controls}>
        <SearchField apply={(value) => change({ search: value })} label="Search Sites" value={search} />
        <ScopeControl choose={(value) => change({ scope: value === 'All' ? 'all' : null })} of="Sites" scope={scope} />
        <button
          aria-pressed={heldOnly}
          className={list.chip}
          onClick={() => change({ held: heldOnly ? null : 'true' })}
          title="Show only Sites with videos in the Library"
          type="button"
        >
          <Icon name="library" />
          In Library
        </button>
      </div>
      <ListResults
        empty={<DirectoryEmpty noun="Site" scope={scope} showAll={() => change({ scope: 'all' })} />}
        goTo={goTo}
        loading={<CardGridLoading />}
        of="the Sites"
        page={page}
        paged={(data) => data}
        query={sites}
      >
        {(data) => (
          <CardGrid>
            {data.sites.map((site) => (
              <DirectoryCard
                artworkPath={site.representativeVideoId ? `/api/artwork/${site.representativeVideoId}` : null}
                facts={[
                  `${Number(site.videoCount).toLocaleString('en')} ${Number(site.videoCount) === 1 ? 'video' : 'videos'}`,
                  Number(site.heldVideoCount) > 0 && `${Number(site.heldVideoCount).toLocaleString('en')} in Library`,
                  site.network,
                ].filter(Boolean).join(' · ')}
                favourite={site.favourite}
                key={site.prdbId}
                note={site.ignored ? 'Ignored in prdb' : undefined}
                releasesTo={releasePath({ site: site.prdbId }, location.pathname + location.search)}
                title={site.title}
                to={`/sites/${site.prdbId}`}
                writeFavourite={(desired) => setFavouriteSite(site.prdbId, desired)}
              />
            ))}
          </CardGrid>
        )}
      </ListResults>
    </ListPage>
  )
}

function SiteScreen({ id }: { id: string }) {
  const location = useLocation()
  const { parameters, page, change, goTo } = useListAddress()
  const search = parameters.get('search') ?? ''
  const answer = useQuery({
    queryKey: siteKey(id, search, page),
    queryFn: () => readSite(id, search, page),
    placeholderData: (held) => held,
  })

  if (answer.isPending) return <PageLoading label="Loading this Site" />

  const site = answer.data?.site
  return (
    <ContextPage
      back={{ to: '/sites', label: 'All Sites' }}
      busy={answer.isFetching}
      detail={site && <>
        {site.ignored && (
          <p className={styles.ignored}>Ignored in prdb. Unignore there to add new Favourites or Wanted Videos.</p>
        )}
        <SiteMetadataView metadata={site.metadata} />
      </>}
      favourite={site && (
        <PreferenceButton active={site.favourite} write={(desired) => setFavouriteSite(site.prdbId, desired)} />
      )}
      releasesTo={releasePath({ site: id }, location.pathname + location.search)}
      search={search}
      setSearch={(value) => change({ search: value })}
      title={site?.title ?? 'Site'}
      total={Number(answer.data?.videos.total ?? 0)}
    >
      <ListResults
        empty={<strong>{search ? 'No videos match this search.' : 'No videos of this Site are known here yet.'}</strong>}
        goTo={goTo}
        loading={<CardGridLoading />}
        of="this Site"
        page={page}
        paged={(data) => data.videos}
        query={answer}
      >
        {(data) => <VideoGrid page={data.videos} />}
      </ListResults>
      <VideoPreview page={answer.data?.videos} />
    </ContextPage>
  )
}
