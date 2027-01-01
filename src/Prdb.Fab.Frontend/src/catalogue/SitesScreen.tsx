import { Link, useLocation, useParams } from 'react-router'

import { listSites, readSite, setFavouriteSite } from '../api/client.ts'
import { useGridQuery } from '../ui/gridQuery.ts'
import { returnPage, withReturn } from '../ui/navigation.tsx'
import { releasePath } from '../release/routes.ts'
import { PageLoading } from '../shell/LoadingScreen.tsx'
import list from '../ui/List.module.css'
import { ListPage, ListResults } from '../ui/ListPage.tsx'
import { useListAddress } from '../ui/paging.ts'
import { SearchField } from '../ui/SearchField.tsx'
import { CatalogueFill, ContextPage, DirectoryCard, DirectoryEmpty, ScopeControl, VideoResults } from './ContextBrowse.tsx'
import styles from './ContextBrowse.module.css'
import { CardGrid, CardGridLoading } from './Grid.tsx'
import { IgnoreSiteButton } from './IgnoreSite.tsx'
import { PreferenceButton } from './PreferenceButton.tsx'
import { SiteMetadataView } from './SiteMetadata.tsx'
import { siteKey, sitesKey } from './state.ts'
import { SyncControl } from './SyncControl.tsx'
import { contextSelection, filteredPath, gridFilter } from './videoChoices.ts'
import { VideoFilters } from './VideoFilters.tsx'

export function SitesScreen() {
  const { id } = useParams()
  return id ? <SiteScreen id={id} key={id} /> : <SiteDirectory />
}

function SiteDirectory() {
  const location = useLocation()
  const { parameters, change } = useListAddress()
  const search = parameters.get('search') ?? ''
  const asked = parameters.get('scope')
  const scope = asked === 'all' ? 'All' : asked === 'ignored' ? 'Ignored' : 'Favourites'
  const filter = gridFilter(parameters)
  const sites = useGridQuery({
    queryKey: sitesKey(search, scope, filter),
    read: (page, signal) => listSites(search, page, scope, filter, signal),
    rows: (data) => data.sites,
  })
  const total = Number(sites.data?.total ?? 0)

  return (
    <ListPage
      aside={<><Link to="/?view=sites">Active Sites</Link><SyncControl surface="sites" /></>}
      busy={sites.isFetching}
      count={sites.data && total.toLocaleString('en')}
      title="Sites"
    >
      <div className={list.controls}>
        <SearchField apply={(value) => change({ search: value })} label="Search Sites" value={search} />
        <ScopeControl
          choose={(value) => change({ scope: value === 'Favourites' ? null : value.toLowerCase() })}
          of="Sites"
          scope={scope}
          scopes={['Favourites', 'All', 'Ignored']}
        />
      </div>
      <VideoFilters filter={filter} />
      <ListResults
        empty={(
          <DirectoryEmpty
            filtered={Boolean(search) || filter !== 'All'}
            noun="Site"
            scope={scope}
            showAll={() => change({ scope: 'all' })}
          />
        )}
        loading={<CardGridLoading />}
        of="the Sites"
        query={sites}
      >
        {(items) => (
          <CardGrid>
            {items.map((site) => (
              <DirectoryCard
                artworkPath={site.representativeVideoId ? `/api/artwork/${site.representativeVideoId}` : null}
                facts={[
                  `${Number(site.videoCount).toLocaleString('en')} ${Number(site.videoCount) === 1 ? 'video' : 'videos'}`,
                  filter !== 'Held' && Number(site.heldVideoCount) > 0 && `${Number(site.heldVideoCount).toLocaleString('en')} in Library`,
                  site.network,
                ].filter(Boolean).join(' · ')}
                favourite={site.favourite}
                key={site.prdbId}
                note={site.ignored && scope !== 'Ignored' ? 'Ignored' : undefined}
                releasesTo={releasePath({ site: site.prdbId }, location.pathname + location.search)}
                title={site.title}
                to={withReturn(filteredPath(`/sites/${site.prdbId}`, filter), location.pathname + location.search)}
                unignore={site.ignored && <IgnoreSiteButton ignored site={site} />}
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
  const { parameters } = useListAddress()
  const search = parameters.get('search') ?? ''
  const selection = contextSelection(parameters)
  const { filter, platform, days } = selection
  const answer = useGridQuery({
    queryKey: siteKey(id, search, selection),
    read: async (page, signal) => {
      const { site, videos } = await readSite(id, search, page, selection, signal)
      return { site, ...videos }
    },
    rows: (data) => data.videos,
    refresh: (data) => data.site.videoLoad?.active ? 1500 : false,
  })

  if (answer.isPending) return <PageLoading label="Loading this Site" />

  const site = answer.data?.first.site
  return (
    <ContextPage
      back={returnPage(parameters.get('from')) ?? { to: '/sites', label: 'Sites' }}
      busy={answer.isFetching}
      detail={site && <>
        {site.ignored && (
          <p className={styles.ignored}>You ignore this Site. Its Videos are offered nowhere else, and none of them is downloaded automatically.</p>
        )}
        <SiteMetadataView metadata={site.metadata} />
        <div className={styles.siteFill}>
          <CatalogueFill directory="sites" id={site.prdbId} progress={site.videoLoad} />
        </div>
      </>}
      favourite={site && <>
        {!site.ignored && (
          <PreferenceButton active={site.favourite} write={(desired) => setFavouriteSite(site.prdbId, desired)} />
        )}
        <IgnoreSiteButton ignored={site.ignored} site={site} />
      </>}
      releasesTo={releasePath({ site: id }, location.pathname + location.search)}
      selection={selection}
      search={search}
      title={site?.title ?? 'Site'}
      total={answer.data?.total ?? 0}
    >
      <VideoResults
        keepCard={filter === 'Available' || filter === 'DownloadReady'}
        empty={<strong>{search || days || platform !== 'All' || filter !== 'All' ? 'No videos match these filters.' : 'No videos of this Site are known here yet.'}</strong>}
        of="this Site"
        query={answer}
      />
    </ContextPage>
  )
}
