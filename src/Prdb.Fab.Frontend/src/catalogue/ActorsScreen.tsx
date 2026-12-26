import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useLocation, useParams } from 'react-router'

import {
  listActors,
  loadLatestActorVideos,
  readActor,
  setFavouriteActor,
  type ActorVideos,
} from '../api/client.ts'
import { useGridQuery } from '../ui/gridQuery.ts'
import { returnPage, withReturn } from '../ui/navigation.tsx'
import { releasePath } from '../release/routes.ts'
import { PageLoading } from '../shell/LoadingScreen.tsx'
import { InfoHelp } from '../ui/InfoHelp.tsx'
import list from '../ui/List.module.css'
import { ListPage, ListResults } from '../ui/ListPage.tsx'
import { useListAddress } from '../ui/paging.ts'
import { SearchField } from '../ui/SearchField.tsx'
import { ContextPage, DirectoryCard, DirectoryEmpty, ScopeControl, VideoResults } from './ContextBrowse.tsx'
import styles from './ContextBrowse.module.css'
import { CachedArtwork, CardGrid, CardGridLoading } from './Grid.tsx'
import { PreferenceButton } from './PreferenceButton.tsx'
import { actorKey, actorsKey } from './state.ts'
import { SyncControl } from './SyncControl.tsx'
import { filteredPath, gridFilter } from './videoChoices.ts'
import { VideoFilters } from './VideoFilters.tsx'

export function ActorsScreen() {
  const { id } = useParams()
  return id ? <ActorScreen id={id} key={id} /> : <ActorDirectory />
}

function ActorDirectory() {
  const location = useLocation()
  const { parameters, change } = useListAddress()
  const search = parameters.get('search') ?? ''
  const scope = parameters.get('scope') === 'all' ? 'All' : 'Favourites'
  const filter = gridFilter(parameters)
  const actors = useGridQuery({
    queryKey: actorsKey(search, scope, filter),
    read: (page, signal) => listActors(search, page, scope, filter, signal),
    rows: (data) => data.actors,
  })
  const total = Number(actors.data?.total ?? 0)

  return (
    <ListPage
      aside={<SyncControl surface="actors" />}
      busy={actors.isFetching}
      count={actors.data && total.toLocaleString('en')}
      title="Actors"
    >
      <div className={list.controls}>
        <SearchField apply={(value) => change({ search: value })} label="Search Actors" value={search} />
        <ScopeControl choose={(value) => change({ scope: value === 'All' ? 'all' : null })} of="Actors" scope={scope} scopes={['Favourites', 'All']} />
        <VideoFilters filter={filter} />
      </div>
      <ListResults
        empty={<DirectoryEmpty noun="Actor" scope={scope} showAll={() => change({ scope: 'all' })} />}
        loading={<CardGridLoading portraits />}
        of="the Actors"
        query={actors}
      >
        {(items) => (
          <CardGrid portraits>
            {items.map((actor) => (
              <DirectoryCard
                artworkPath={`/api/artwork/actors/${actor.prdbId}`}
                facts={countVideos(actor.videoCount)}
                favourite={actor.favourite}
                key={actor.prdbId}
                releasesTo={releasePath({ actor: actor.prdbId }, location.pathname + location.search)}
                title={actor.name}
                to={withReturn(filteredPath(`/actors/${actor.prdbId}`, filter), location.pathname + location.search)}
                writeFavourite={(desired) => setFavouriteActor(actor.prdbId, desired)}
              />
            ))}
          </CardGrid>
        )}
      </ListResults>
    </ListPage>
  )
}

function ActorScreen({ id }: { id: string }) {
  const location = useLocation()
  const { parameters, change } = useListAddress()
  const search = parameters.get('search') ?? ''
  const filter = gridFilter(parameters)
  const answer = useGridQuery({
    queryKey: actorKey(id, search, filter),
    read: async (page, signal) => {
      const { actor, videos } = await readActor(id, search, page, filter, signal)
      return { actor, ...videos }
    },
    rows: (data) => data.videos,
    refresh: (data) => data.actor.videoLoad?.active ? 1500 : false,
  })

  if (answer.isPending) return <PageLoading label="Loading this Actor" />

  const actor = answer.data?.first.actor
  return (
    <ContextPage
      back={returnPage(parameters.get('from')) ?? { to: '/actors', label: 'Actors' }}
      busy={answer.isFetching}
      detail={actor && <ActorProfileDetails actor={actor} />}
      favourite={actor && (
        <PreferenceButton active={actor.favourite} write={(desired) => setFavouriteActor(actor.prdbId, desired)} />
      )}
      releasesTo={releasePath({ actor: id }, location.pathname + location.search)}
      filter={filter}
      search={search}
      setSearch={(value) => change({ search: value })}
      title={actor?.title ?? 'Actor'}
      total={answer.data?.total ?? 0}
    >
      <VideoResults includeSite
        keepCard={filter === 'Available'}
        empty={<strong>{search || filter !== 'All' ? 'No videos match these filters.' : 'No videos of this Actor are known here yet.'}</strong>}
        of="this Actor"
        query={answer}
      />
    </ContextPage>
  )
}

function countVideos(count: number | string): string {
  return `${Number(count).toLocaleString('en')} ${Number(count) === 1 ? 'video' : 'videos'}`
}

function ActorProfileDetails({ actor }: { actor: ActorVideos['actor'] }) {
  const queries = useQueryClient()
  const load = useMutation({
    mutationFn: () => loadLatestActorVideos(actor.prdbId),
    onSuccess: () => queries.invalidateQueries({ queryKey: ['catalogue', 'actors', actor.prdbId] }),
  })
  const aliases = actor.aliases?.map((alias) => alias.name).join(', ')
  const facts = [
    ['Also known as', aliases],
    ['Gender', actor.gender],
    ['Born', describeBirthday(actor.birthday, actor.birthdayType, actor.birthplace)],
    ['Died', actor.deathday],
    ['Nationality', actor.nationality],
    ['Ethnicity', actor.ethnicity],
    ['Career', describeCareer(actor.careerStart, actor.careerEnd)],
    ['Hair', actor.haircolor],
    ['Eyes', actor.eyecolor],
    ['Height', actor.heightCm == null ? null : `${actor.heightCm} cm`],
    ['Bra size', actor.braSize],
    ['Measurements', describeMeasurements(actor.waistSizeCm, actor.hipSizeCm)],
    ['Breast type', actor.breastType],
    ['Tattoos', actor.tattoos],
    ['Piercings', actor.piercings],
  ].filter((entry): entry is [string, string] => Boolean(entry[1]))
  const videoLoad = actor.videoLoad

  return (
    <section className={styles.actorProfile}>
      <CachedArtwork
        path={`/api/artwork/actors/${actor.prdbId}`}
        title={actor.title}
        frameClassName={styles.actorPortrait}
        imageClassName={styles.actorPortraitImage}
      />
      <div className={styles.actorProfileBody}>
        <p className={styles.actorSummary}>{[actor.nationality, describeCareer(actor.careerStart, actor.careerEnd)].filter(Boolean).join(' · ')}</p>
        {actor.links && actor.links.length > 0 && (
          <nav className={styles.actorLinks} aria-label="Actor links">
            {actor.links.map((link) => (
              <a href={link.url} key={`${link.site}:${link.url}`} rel="noreferrer" target="_blank">{link.site}</a>
            ))}
          </nav>
        )}
        <div className={styles.actorLoad}>
          <button disabled={load.isPending || videoLoad?.active} onClick={() => load.mutate()} type="button">
            {videoLoad?.active ? 'Loading latest Videos…' : load.isPending ? 'Starting…' : 'Load latest 500 Videos'}
          </button>
          {videoLoad?.active && <span>{Number(videoLoad.videosSeen)} of up to 500 read</span>}
          {!videoLoad?.active && videoLoad?.completedAt && (
            <span>Last loaded {new Date(videoLoad.completedAt).toLocaleString()} · {Number(videoLoad.videosSeen)} Videos</span>
          )}
          {load.isError && <span role="alert">{load.error.message}</span>}
        </div>
      </div>
      {(facts.length > 0 || Boolean(actor.bios?.length)) && <div className={styles.actorDetails}>
        <InfoHelp label="About this Actor">
        {facts.length > 0 && (
          <dl className={styles.actorFacts}>
            {facts.map(([label, value]) => <div key={label}><dt>{label}</dt><dd>{value}</dd></div>)}
          </dl>
        )}
        {actor.bios?.map((bio) => <p className={styles.actorBio} key={bio.prdbId}>{bio.text}</p>)}
        </InfoHelp>
      </div>}
    </section>
  )
}

function describeBirthday(date: string | null, precision: string | null, place: string | null) {
  return [date && precision ? `${date} (${precision})` : date, place].filter(Boolean).join(' · ') || null
}

function describeCareer(start: number | string | null, end: number | string | null) {
  if (start == null && end == null) return null
  return `${start ?? '?'}–${end ?? 'present'}`
}

function describeMeasurements(waist: number | string | null, hips: number | string | null) {
  if (waist == null && hips == null) return null
  return [`Waist ${waist == null ? '?' : `${waist} cm`}`, `Hips ${hips == null ? '?' : `${hips} cm`}`].join(' · ')
}
