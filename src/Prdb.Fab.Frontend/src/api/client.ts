import type { components } from './schema.d.ts'

// ADR 0036 and ADR 0040: plain fetch against types generated from the committed
// OpenAPI document. No client library — the contract is the document, and a
// response shape that changed without the types being regenerated is a red
// build here and a red build in CI rather than an empty column in the UI.

type Schema = components['schemas']

export type AccessState = Schema['AccessState']
export type RestoreVerdict = Schema['RestoreVerdict']
export type RestoreOutcome = Schema['RestoreOutcome']
export type BackupSummary = Schema['BackupSummary']
export type OnboardingStep = Schema['OnboardingStep']
export type ChangePasswordVerdict = Schema['ChangePasswordVerdict']
export type SetPasswordVerdict = Schema['SetPasswordVerdict']
export type SignInVerdict = Schema['SignInVerdict']

export type OnboardingOutcome = Schema['OnboardingOutcome']
export type OnboardingVerdict = Schema['OnboardingVerdict']

export type ConnectionsState = Schema['ConnectionsState']
export type PrdbConnectionVerdict = Schema['PrdbConnectionVerdict']
export type SabnzbdCategory = Schema['SabnzbdCategory']
export type SabnzbdCategoriesVerdict = Schema['SabnzbdCategoriesVerdict']
export type SabnzbdConnectionVerdict = Schema['SabnzbdConnectionVerdict']
export type ConfiguredIndexer = Schema['ConfiguredIndexer']
export type IndexerSettingsVerdict = Schema['IndexerSettingsVerdict']
export type IndexerMoveVerdict = Schema['IndexerMoveVerdict']
export type IndexerDeletePreview = Schema['IndexerDeletePreview']
export type IndexerDeleteVerdict = Schema['IndexerDeleteVerdict']
export type IndexerConnectionVerdict = Schema['IndexerConnectionVerdict']
export type LibraryRootVerdict = Schema['LibraryRootVerdict']
export type BeforeDownloadGateChoice = Schema['BeforeDownloadGateChoice']
export type AfterDownloadGateChoice = Schema['AfterDownloadGateChoice']
export type IdentificationSettingsState = Schema['IdentificationGateChoices']
export type IdentificationSettingsVerdict = Schema['IdentificationSettingsVerdict']
export type AutomationSettingsState = Schema['AutomationSettingsState']
export type AutomationRuleView = Schema['AutomationRuleView']
export type AutomationRuleVerdict = Schema['AutomationRuleVerdict']
export type AutomationRuleDeletePreview = Schema['AutomationRuleDeletePreview']
export type AutomationRuleDeleteVerdict = Schema['AutomationRuleDeleteVerdict']
export type AutomationCapVerdict = Schema['AutomationCapVerdict']
export type AutomationRetryBudgetVerdict = Schema['AutomationRetryBudgetVerdict']
export type CatalogueSyncState = Schema['CatalogueSyncState']
export type StatusState = Schema['StatusState']
export type DashboardState = Schema['DashboardState']
export type StatusCondition = Schema['StatusCondition']
export type RunNowVerdict = Schema['RunNowVerdict']

export type VideoCard = Schema['VideoCard']
export type VideoActivity = Schema['VideoActivity']
export type PreferredDownloadQuality = Schema['PreferredDownloadQuality']
export type DownloadSettingsState = Schema['DownloadSettingsState']
export type VideoPage = Schema['VideoPage']
export type VideoPreview = Schema['VideoPreview']
export type PreviewActor = Schema['PreviewActor']
export type PreviewImage = Schema['PreviewImage']
export type PreviewPictureAsk = Schema['PreviewPictureAsk']
export type UserPreviewCard = Schema['UserPreviewCard']
export type UserPreviewAsk = Schema['UserPreviewAsk']
export type SpriteTiles = Schema['SpriteTiles']
export type SpriteTileView = Schema['SpriteTileView']
export type CatalogueVideoFilter = Schema['CatalogueVideoFilter']
export type CatalogueVideoSort = Schema['CatalogueVideoSort']
export type LibraryEntrySort = Schema['LibraryEntrySort']
export type WantedVideoSort = Schema['WantedVideoSort']
export type WhatsNewArrivals = Schema['WhatsNewArrivals']
export type WhatsNewPage = Schema['WhatsNewPage']
export type AccountPreferenceVerdict = Schema['AccountPreferenceVerdict']
export type WantedList = Schema['WantedList']
export type SitePage = Schema['SitePage']
export type SiteVideos = Schema['SiteVideos']
export type ActorPage = Schema['ActorPage']
export type ActorVideos = Schema['ActorVideos']
export type ActorVideoLoadStart = Schema['ActorVideoLoadStart']
export type ReleasePage = Schema['ReleasePage']
export type IdentificationState = Schema['IdentificationState']
export type ReleaseDiscoveryRoutine = Schema['ReleaseDiscoveryRoutine']
export type ReleaseDiscoveryRoutineKind = Schema['ReleaseDiscoveryRoutineKind']
export type ReleaseDiscoveryRunNowVerdict = Schema['ReleaseDiscoveryRunNowVerdict']
export type ManualSearchView = Schema['ManualSearchView']
export type ManualSearchStartVerdict = Schema['ManualSearchStartVerdict']
export type ManualSearchRetryVerdict = Schema['ManualSearchRetryVerdict']
export type DownloadPreview = Schema['DownloadPreview']
export type DownloadVerdict = Schema['DownloadVerdict']
export type DownloadPage = Schema['DownloadPage']
export type DownloadState = Schema['DownloadState']
export type DownloadOriginView = Schema['DownloadOriginView']
export type DownloadSelectionPreview = Schema['DownloadSelectionPreview']
export type DownloadSelectionVerdict = Schema['DownloadSelectionVerdict']
export type DownloadResetPreview = Schema['DownloadResetPreview']
export type DownloadResetVerdict = Schema['DownloadResetVerdict']
export type ArrivingFileReason = Schema['ArrivingFileReason']
export type ReviewQueuePage = Schema['ReviewQueuePage']
export type ReviewQueueEntry = Schema['ReviewQueueEntry']
export type ReviewQueueGroup = Schema['ReviewQueueGroup']
export type ReviewProposal = Schema['ReviewProposal']
export type ReviewConfirmVerdict = Schema['ReviewConfirmVerdict']
export type ReviewQueueCount = Schema['ReviewQueueCount']
export type ReviewVideo = Schema['ReviewVideo']
export type ReviewVideoSearchPage = Schema['ReviewVideoSearchPage']
export type ReviewSelectionPreview = Schema['ReviewSelectionPreview']
export type ReviewSelectionVerdict = Schema['ReviewSelectionVerdict']
export type ReviewDecisionVerdict = Schema['ReviewDecisionVerdict']
export type LibraryPage = Schema['LibraryPage']
export type LibraryEntry = Schema['LibraryEntry']
export type LibraryEntryDeletePreview = Schema['LibraryEntryDeletePreview']
export type LibraryEntryDeleteVerdict = Schema['LibraryEntryDeleteVerdict']
export type LibrarySettingsState = Schema['LibrarySettingsState']
export type OperationLogPage = Schema['OperationLogPage']
export type ReportingSettingsState = Schema['ReportingSettingsState']
export type PublicationProgressState = Schema['PublicationProgressState']
export type PublicationTally = Schema['PublicationTally']
export type PublicationRequest = Schema['PublicationRequest']
export type UncertainPublication = Schema['UncertainPublication']
export type PreviewBackfillOffer = Schema['PreviewBackfillOffer']
export type PreviewBackfillVerdict = Schema['PreviewBackfillVerdict']

/**
 * ADR 0010: an unauthenticated request gets 401 and never a redirect, so this
 * is what the end of a session looks like from here. Its own type, because the
 * one page has to tell it apart from a request that genuinely failed: one sends
 * the viewer back to the sign-in form, the other is an error to show.
 */
export class NotSignedIn extends Error {
  constructor() {
    super('Not signed in.')
    this.name = 'NotSignedIn'
  }
}

async function json<T>(response: Response): Promise<T> {
  if (response.status === 401) {
    throw new NotSignedIn()
  }

  if (!response.ok) {
    // ADR 0040 makes a verdict a 200, so anything else is genuinely a failed
    // request rather than an answer the caller did not like.
    throw new Error(`${response.status} ${response.statusText}`)
  }

  return (await response.json()) as T
}

async function post<T>(path: string, body?: unknown): Promise<T> {
  return json<T>(
    await fetch(path, {
      method: 'POST',
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    }),
  )
}

export async function readAccessState(): Promise<AccessState> {
  return json<AccessState>(await fetch('/api/access/state'))
}

export async function setPassword(password: string): Promise<SetPasswordVerdict> {
  return post<SetPasswordVerdict>('/api/access/password', { password })
}

export async function signIn(password: string): Promise<SignInVerdict> {
  return post<SignInVerdict>('/api/access/sign-in', { password })
}

/**
 * ADR 0010: the current password is asked for again, and every other session
 * ends. ADR 0020 puts the act on the Account route.
 */
export async function changePassword(
  current: string,
  next: string,
): Promise<ChangePasswordVerdict> {
  return post<ChangePasswordVerdict>('/api/access/change-password', { current, next })
}

export async function signOut(): Promise<void> {
  const response = await fetch('/api/access/sign-out', { method: 'POST' })

  if (!response.ok && response.status !== 401) {
    throw new Error(`${response.status} ${response.statusText}`)
  }
}

/**
 * ADR 0010's path: the step is answered, so the marker moves past it. What
 * keeps the two mandatory steps mandatory is the backend reading what is
 * stored, not this call being withheld.
 */
export async function takeOnboardingStep(step: OnboardingStep): Promise<OnboardingVerdict> {
  return post<OnboardingVerdict>('/api/onboarding/take', { step })
}

/** The step is passed by deliberately, and what is left behind is a Gap. */
export async function skipOnboardingStep(step: OnboardingStep): Promise<OnboardingVerdict> {
  return post<OnboardingVerdict>('/api/onboarding/skip', { step })
}

export async function readConnections(): Promise<ConnectionsState> {
  return json<ConnectionsState>(await fetch('/api/connections'))
}

export async function savePrdbKey(
  apiKey: string,
  confirmAnotherAccount: boolean,
): Promise<PrdbConnectionVerdict> {
  return post<PrdbConnectionVerdict>('/api/connections/prdb', { apiKey, confirmAnotherAccount })
}

/**
 * A read that carries a credential, which is why it is a POST: a key has no
 * business in an address bar or in anybody's access log.
 */
export async function readSabnzbdCategories(
  url: string,
  apiKey: string,
): Promise<SabnzbdCategoriesVerdict> {
  return post<SabnzbdCategoriesVerdict>('/api/connections/sabnzbd/categories', { url, apiKey })
}

export async function saveSabnzbd(connection: {
  url: string
  apiKey: string
  category: string
  downloadDirectory: string
}): Promise<SabnzbdConnectionVerdict> {
  return post<SabnzbdConnectionVerdict>('/api/connections/sabnzbd', connection)
}

export async function listIndexers(): Promise<ConfiguredIndexer[]> {
  return json<ConfiguredIndexer[]>(await fetch('/api/connections/indexers'))
}

export async function addIndexer(indexer: {
  name: string
  url: string
  apiKey: string
}): Promise<IndexerConnectionVerdict> {
  return post<IndexerConnectionVerdict>('/api/connections/indexers', indexer)
}

/** ADR 0020's indexer route: the same check, run again over a row that is there. */
export async function editIndexer(
  id: string,
  indexer: { name: string; url: string; apiKey: string },
): Promise<IndexerConnectionVerdict> {
  return post<IndexerConnectionVerdict>(`/api/connections/indexers/${segment(id)}`, indexer)
}

/**
 * ADR 0020's three row settings, which are not the connection: changing them
 * spends no query at the indexer, so they are an act of their own rather than
 * fields on the check.
 */
export async function saveIndexerSettings(
  id: string,
  settings: { enabled: boolean; dailyQueryBudget: number | null },
): Promise<IndexerSettingsVerdict> {
  return post<IndexerSettingsVerdict>(`/api/connections/indexers/${segment(id)}/settings`, settings)
}

/** The rank is the list position, so the act is a move (ADR 0020). */
export async function moveIndexer(id: string, up: boolean): Promise<IndexerMoveVerdict> {
  return post<IndexerMoveVerdict>(`/api/connections/indexers/${segment(id)}/move`, { up })
}

export async function previewDeleteIndexer(id: string): Promise<IndexerDeletePreview> {
  return post<IndexerDeletePreview>(`/api/connections/indexers/${segment(id)}/delete/preview`)
}

export async function deleteIndexer(id: string): Promise<IndexerDeleteVerdict> {
  return post<IndexerDeleteVerdict>(`/api/connections/indexers/${segment(id)}/delete`)
}

export async function saveLibraryRoot(path: string): Promise<LibraryRootVerdict> {
  return post<LibraryRootVerdict>('/api/connections/library-root', { path })
}

export async function readIdentificationSettings(): Promise<IdentificationSettingsState> {
  return json<IdentificationSettingsState>(await fetch('/api/settings/identification'))
}

export async function saveIdentificationSettings(
  beforeDownload: BeforeDownloadGateChoice,
  afterDownload: AfterDownloadGateChoice,
): Promise<IdentificationSettingsVerdict> {
  return post<IdentificationSettingsVerdict>('/api/settings/identification', {
    beforeDownload,
    afterDownload,
  })
}

export async function readAutomationSettings(): Promise<AutomationSettingsState> {
  return json<AutomationSettingsState>(await fetch('/api/settings/automation'))
}

export async function readAutomationRule(id: string): Promise<AutomationRuleView> {
  return json<AutomationRuleView>(
    await fetch(`/api/settings/automation/rules/${segment(id)}`),
  )
}

export async function saveAutomaticDownloadCap(
  automaticDownloadCap: number,
): Promise<AutomationCapVerdict> {
  return post<AutomationCapVerdict>('/api/settings/automation/cap', { automaticDownloadCap })
}

/**
 * ADR 0020's third Automation control. Raising it reconsiders, the way the cap
 * does, so a Video that stopped because its budget was spent has work again.
 */
export async function saveRetryBudget(retryBudget: number): Promise<AutomationRetryBudgetVerdict> {
  return post<AutomationRetryBudgetVerdict>('/api/settings/automation/retry-budget', { retryBudget })
}

export async function saveAutomationRule(
  id: string | null,
  rule: {
    name: string
    enabled: boolean
    minimumSize: number | null
    maximumSize: number | null
    allowedIndexerIds: string[]
  },
): Promise<AutomationRuleVerdict> {
  const path = id
    ? `/api/settings/automation/rules/${segment(id)}`
    : '/api/settings/automation/rules'
  return post<AutomationRuleVerdict>(path, rule)
}

export async function previewDeleteAutomationRule(
  id: string,
): Promise<AutomationRuleDeletePreview> {
  return post<AutomationRuleDeletePreview>(
    `/api/settings/automation/rules/${segment(id)}/delete/preview`,
  )
}

export async function deleteAutomationRule(id: string): Promise<AutomationRuleDeleteVerdict> {
  return post<AutomationRuleDeleteVerdict>(
    `/api/settings/automation/rules/${segment(id)}/delete`,
  )
}

export async function readCatalogueSync(): Promise<CatalogueSyncState[]> {
  return json<CatalogueSyncState[]>(await fetch('/api/catalogue/sync'))
}

export async function syncCatalogue(surface: 'wanted' | 'actors' | 'sites'): Promise<RunNowVerdict[]> {
  return post<RunNowVerdict[]>(`/api/catalogue/${surface}/sync`, {})
}

export async function readDashboard(): Promise<DashboardState> {
  return json<DashboardState>(await fetch('/api/dashboard'))
}

export async function readStatus(): Promise<StatusState> {
  return json<StatusState>(await fetch('/api/status'))
}

export async function runRoutineNow(name: string, target: string | null): Promise<RunNowVerdict> {
  return post<RunNowVerdict>('/api/status/run-now', { name, target })
}

export async function readReportingSettings(): Promise<ReportingSettingsState> {
  return json<ReportingSettingsState>(await fetch('/api/settings/reporting'))
}

export async function saveReportingSettings(
  reportFulfilments: boolean,
  reportConfirmedAssignments: boolean,
  publishGeneratedPreviews: boolean,
): Promise<ReportingSettingsState> {
  return post<ReportingSettingsState>('/api/settings/reporting', {
    reportFulfilments,
    reportConfirmedAssignments,
    publishGeneratedPreviews,
  })
}

/**
 * ADR 0064's publishing side: where every generated preview stands, and the
 * acts a person may take on it.
 *
 * Every act answers with the whole state rather than with an acknowledgement,
 * so the page after a click is the page the server has rather than the page the
 * browser guessed. They are separate functions rather than one taking a verb
 * because they are separate endpoints, which is ADR 0040's rule and the reason
 * the operation log can name which one happened.
 */
export async function readPublications(): Promise<PublicationProgressState> {
  return json<PublicationProgressState>(await fetch('/api/publications'))
}

export async function askForLibraryPreviews(): Promise<PreviewBackfillVerdict> {
  return post<PreviewBackfillVerdict>('/api/publications/backfill')
}

export async function pauseLibraryPreviews(id: string): Promise<PublicationProgressState> {
  return post<PublicationProgressState>(`/api/publications/backfill/${id}/pause`)
}

export async function resumeLibraryPreviews(id: string): Promise<PublicationProgressState> {
  return post<PublicationProgressState>(`/api/publications/backfill/${id}/resume`)
}

export async function cancelLibraryPreviews(id: string): Promise<PublicationProgressState> {
  return post<PublicationProgressState>(`/api/publications/backfill/${id}/cancel`)
}

export async function sendPublicationAgain(id: string): Promise<PublicationProgressState> {
  return post<PublicationProgressState>(`/api/publications/${id}/send-again`)
}

export async function leavePublication(id: string): Promise<PublicationProgressState> {
  return post<PublicationProgressState>(`/api/publications/${id}/leave`)
}

/**
 * ADR 0013's What's New, read out of the catalogue. Nothing here reaches prdb:
 * the page is a query over what the sync routines have already written, which
 * is why a reload spends no request (ADR 0018).
 */
export async function listWhatsNew(page: number, signal?: AbortSignal): Promise<WhatsNewPage> {
  return json<WhatsNewPage>(await fetch(`/api/catalogue/whats-new?page=${page}`, { signal }))
}

/** How much is new since What's New was last read whole. */
export async function readWhatsNewArrivals(): Promise<WhatsNewArrivals> {
  return json<WhatsNewArrivals>(await fetch('/api/catalogue/whats-new/arrivals'))
}

export async function observeWhatsNew(videoId: number | string, createdAt: string): Promise<void> {
  await post<unknown>('/api/catalogue/whats-new/observed', { videoId, createdAt })
}

/**
 * The connected account's Wanted state, projected locally.
 */
export async function listWanted(
  page: number,
  search: string,
  filter: CatalogueVideoFilter,
  sort: WantedVideoSort,
  signal?: AbortSignal,
): Promise<WantedList> {
  return json<WantedList>(
    await fetch(`/api/catalogue/wanted?${parameters({ page: String(page), search, filter, sort })}`, { signal }),
  )
}

export async function listVideos(
  search: string,
  page: number,
  filter: CatalogueVideoFilter,
  sort: CatalogueVideoSort,
  favouritesOnly = false,
  signal?: AbortSignal,
): Promise<VideoPage> {
  return json<VideoPage>(
    await fetch(`/api/catalogue/videos?${parameters({ search, page: String(page), filter, sort, favouritesOnly: favouritesOnly ? 'true' : undefined })}`, { signal }),
  )
}

export async function readVideoActivity(ids: string[], signal: AbortSignal): Promise<VideoActivity[]> {
  const query = new URLSearchParams()
  for (const id of ids) query.append('id', id)
  return json<VideoActivity[]>(await fetch(`/api/catalogue/videos/activity?${query}`, { signal }))
}

/**
 * One Video for a Preview (ADR 0060): the card it was drawn from, what the card
 * has no room for, and the identity of every picture prdb publishes for it. All
 * local rows — opening a Preview spends no prdb request.
 */
export async function readVideoPreview(prdbId: string): Promise<VideoPreview> {
  return json<VideoPreview>(await fetch(`/api/catalogue/videos/${prdbId}`))
}

/**
 * ADR 0060's one request: a detail read for a Video the Catalogue holds no
 * picture of. Refused rather than repeated where the Catalogue already has
 * pictures, or read recently enough that having none is prdb's answer.
 */
export async function askForPictures(prdbId: string): Promise<PreviewPictureAsk> {
  return post<PreviewPictureAsk>(`/api/catalogue/videos/${prdbId}/pictures`)
}

/**
 * ADR 0061's demand: a person opened a Preview, so this installation now has a
 * reason to hold that Video's user previews. Deduplicated behind the routine
 * row, and refused rather than repeated inside the freshness window, so it is
 * safe to call once per Video opened.
 */
export async function askForUserPreviews(prdbId: string): Promise<UserPreviewAsk> {
  return post<UserPreviewAsk>(`/api/catalogue/videos/${prdbId}/user-previews`)
}

/**
 * Which tile of a sprite sheet belongs to which second, read off the cached
 * pair. A local read that may fill the cache from the CDN on the way — no prdb
 * request, and nothing that waits: an answer that is still coming says so.
 */
export async function readSpriteTiles(
  previewId: string,
  version: string,
): Promise<SpriteTiles> {
  return json<SpriteTiles>(
    await fetch(`/api/catalogue/user-previews/${previewId}/${version}/tiles`),
  )
}

export async function listSites(
  search: string,
  page: number,
  scope: 'Favourites' | 'All' | 'Ignored',
  filter: CatalogueVideoFilter,
  signal?: AbortSignal,
): Promise<SitePage> {
  return json<SitePage>(
    await fetch(`/api/catalogue/sites?${parameters({
      search,
      page: String(page),
      scope: scope.toLowerCase(),
      filter,
    })}`, { signal }),
  )
}

export async function readSite(
  prdbId: string,
  search: string,
  page: number,
  filter: CatalogueVideoFilter,
  signal?: AbortSignal,
): Promise<SiteVideos> {
  return json<SiteVideos>(
    await fetch(`/api/catalogue/sites/${segment(prdbId)}?${parameters({ search, page: String(page), filter })}`, { signal }),
  )
}

export async function listActors(search: string, page: number, scope: 'Favourites' | 'All', filter: CatalogueVideoFilter, signal?: AbortSignal): Promise<ActorPage> {
  return json<ActorPage>(
    await fetch(`/api/catalogue/actors?${parameters({ search, page: String(page), scope: scope.toLowerCase(), filter })}`, { signal }),
  )
}

export async function setWanted(prdbId: string, desired: boolean): Promise<AccountPreferenceVerdict> {
  return preference(`/api/catalogue/wanted/${segment(prdbId)}`, desired)
}

export async function setFavouriteActor(prdbId: string, desired: boolean): Promise<AccountPreferenceVerdict> {
  return preference(`/api/catalogue/actors/${segment(prdbId)}/favourite`, desired)
}

export async function setFavouriteSite(prdbId: string, desired: boolean): Promise<AccountPreferenceVerdict> {
  return preference(`/api/catalogue/sites/${segment(prdbId)}/favourite`, desired)
}

/** ADR 0070. Setting it also takes away the Site's Favourite and its Wanted Videos, for good. */
export async function setIgnoredSite(prdbId: string, desired: boolean): Promise<AccountPreferenceVerdict> {
  return preference(`/api/catalogue/sites/${segment(prdbId)}/ignored`, desired)
}

export async function downloadBest(prdbId: string): Promise<DownloadVerdict> {
  return post<DownloadVerdict>(`/api/catalogue/videos/${segment(prdbId)}/download-best`)
}

export async function readDownloadSettings(): Promise<DownloadSettingsState> {
  return json<DownloadSettingsState>(await fetch('/api/settings/downloads'))
}

export async function saveDownloadSettings(
  preferredQuality: PreferredDownloadQuality,
): Promise<DownloadSettingsState> {
  return post<DownloadSettingsState>('/api/settings/downloads', { preferredQuality })
}

async function preference(path: string, desired: boolean): Promise<AccountPreferenceVerdict> {
  return json<AccountPreferenceVerdict>(await fetch(path, { method: desired ? 'POST' : 'DELETE' }))
}

export async function readActor(
  prdbId: string,
  search: string,
  page: number,
  filter: CatalogueVideoFilter,
  signal?: AbortSignal,
): Promise<ActorVideos> {
  return json<ActorVideos>(
    await fetch(`/api/catalogue/actors/${segment(prdbId)}?${parameters({ search, page: String(page), filter })}`, { signal }),
  )
}

export async function loadLatestActorVideos(prdbId: string): Promise<ActorVideoLoadStart> {
  return post<ActorVideoLoadStart>(`/api/catalogue/actors/${segment(prdbId)}/latest-videos`)
}

export async function listReleases(filters: {
  video?: string
  site?: string
  actor?: string
  state?: IdentificationState
  indexer?: string
  page: number
}): Promise<ReleasePage> {
  return json<ReleasePage>(
    await fetch(
      `/api/releases?${parameters({
        video: filters.video,
        site: filters.site,
        actor: filters.actor,
        state: filters.state,
        indexer: filters.indexer,
        page: String(filters.page),
      })}`,
    ),
  )
}

export async function startManualSearch(
  videoId: string,
  indexerId: string | null,
): Promise<ManualSearchStartVerdict> {
  return post<ManualSearchStartVerdict>('/api/releases/searches', { videoId, indexerId })
}

export async function readLatestManualSearch(videoId: string): Promise<ManualSearchView | null> {
  const response = await fetch(`/api/releases/searches/latest?video=${segment(videoId)}`)
  if (response.status === 204) return null
  return json<ManualSearchView>(response)
}

export async function retryManualSearchIndexer(
  searchId: string,
  indexerId: string,
): Promise<ManualSearchRetryVerdict> {
  return post<ManualSearchRetryVerdict>(
    `/api/releases/searches/${segment(searchId)}/indexers/${segment(indexerId)}/retry`,
  )
}

/** Reading these local schedule rows never starts discovery work. */
export async function readReleaseDiscoveryRoutines(): Promise<ReleaseDiscoveryRoutine[]> {
  return json<ReleaseDiscoveryRoutine[]>(await fetch('/api/releases/discovery-routines'))
}

/**
 * Makes the existing schedule row due. The lane still owns execution and all
 * of its ordinary Governor and query-budget limits.
 */
export async function runReleaseDiscoveryRoutine(
  routine: Pick<ReleaseDiscoveryRoutine, 'kind' | 'target'>,
): Promise<ReleaseDiscoveryRunNowVerdict> {
  return post<ReleaseDiscoveryRunNowVerdict>('/api/releases/discovery-routines/run-now', routine)
}

export async function previewReleaseDownload(
  releaseId: number | string,
  videoId: string,
): Promise<DownloadPreview> {
  return post<DownloadPreview>(`/api/releases/${segment(releaseId)}/download/preview`, { videoId })
}

export async function downloadRelease(
  releaseId: number | string,
  videoId: string,
  downloadId: string,
): Promise<DownloadVerdict> {
  return post<DownloadVerdict>(`/api/releases/${segment(releaseId)}/download`, { videoId, downloadId })
}

export async function listDownloads(filters: {
  state?: DownloadState
  indexer?: string
  download?: string
  page: number
}): Promise<DownloadPage> {
  return json<DownloadPage>(
    await fetch(
      `/api/downloads?${parameters({
        state: filters.state,
        indexer: filters.indexer,
        download: filters.download,
        page: String(filters.page),
      })}`,
    ),
  )
}

export async function previewStopFollowing(
  downloadIds: string[],
): Promise<DownloadSelectionPreview> {
  return post<DownloadSelectionPreview>('/api/downloads/stop-following/preview', { downloadIds })
}

export async function stopFollowing(downloadIds: string[]): Promise<DownloadSelectionVerdict> {
  return post<DownloadSelectionVerdict>('/api/downloads/stop-following', { downloadIds })
}

export async function previewResetDownloads(videoId: string): Promise<DownloadResetPreview> {
  return post<DownloadResetPreview>(`/api/releases/video/${segment(videoId)}/reset-downloads/preview`)
}

export async function resetDownloads(
  videoId: string,
  downloadIds: string[],
): Promise<DownloadResetVerdict> {
  return post<DownloadResetVerdict>(`/api/releases/video/${segment(videoId)}/reset-downloads`, {
    downloadIds,
  })
}

export async function readReviewQueue(filters: {
  group?: ReviewQueueGroup
  download?: string
  file?: string
  page: number
}): Promise<ReviewQueuePage> {
  return json<ReviewQueuePage>(
    await fetch(`/api/review-queue?${parameters({
      group: filters.group,
      download: filters.download,
      file: filters.file,
      page: String(filters.page),
    })}`),
  )
}

export async function readReviewQueueCount(): Promise<ReviewQueueCount> {
  return json<ReviewQueueCount>(await fetch('/api/review-queue/count'))
}

export async function searchReviewVideos(
  search: string,
  site?: string,
  page = 1,
  signal?: AbortSignal,
): Promise<ReviewVideoSearchPage> {
  return json<ReviewVideoSearchPage>(
    await fetch(`/api/review-queue/videos?${parameters({ search, site, page: String(page) })}`, { signal }),
  )
}

export async function previewReviewDelete(ids: string[]): Promise<ReviewSelectionPreview> {
  return post<ReviewSelectionPreview>('/api/review-queue/delete/preview', { arrivingFileIds: ids })
}

export async function deleteReviewEntries(ids: string[]): Promise<ReviewSelectionVerdict> {
  return post<ReviewSelectionVerdict>('/api/review-queue/delete', { arrivingFileIds: ids })
}

export async function dismissReviewEntries(ids: string[]): Promise<ReviewSelectionVerdict> {
  return post<ReviewSelectionVerdict>('/api/review-queue/dismiss', { arrivingFileIds: ids })
}

export async function confirmReviewProposals(proposals: ReviewProposal[]): Promise<ReviewConfirmVerdict> {
  return post<ReviewConfirmVerdict>('/api/review-queue/confirm', { proposals })
}

export function reviewContactSheetUrl(id: string): string {
  return `/api/review-queue/${segment(id)}/contact-sheet`
}

export async function fileReviewAs(id: string, videoId: string): Promise<ReviewDecisionVerdict> {
  return post<ReviewDecisionVerdict>(`/api/review-queue/${segment(id)}/file-as`, { videoId })
}

export async function replaceFromReview(id: string): Promise<ReviewDecisionVerdict> {
  return post<ReviewDecisionVerdict>(`/api/review-queue/${segment(id)}/replace`)
}

export async function fileOnlyCopyFromReview(id: string): Promise<ReviewDecisionVerdict> {
  return post<ReviewDecisionVerdict>(`/api/review-queue/${segment(id)}/file-as-only-copy`)
}

export async function readLibrary(filters: {
  search?: string
  site?: string
  actor?: string
  quality?: string
  sort?: LibraryEntrySort
  page: number
  confirmed?: string
  inProgress?: boolean
}, signal?: AbortSignal): Promise<LibraryPage> {
  return json<LibraryPage>(
    await fetch(`/api/library?${parameters({
      search: filters.search,
      site: filters.site,
      actor: filters.actor,
      quality: filters.quality,
      inProgress: filters.inProgress ? 'true' : undefined,
      sort: filters.sort,
      page: String(filters.page),
      // The status page's Gap links here with confirmed=no, so the address bar
      // carries the words rather than "true"/"false" (ADR 0036).
      confirmed: filters.confirmed === 'no' ? 'false' : filters.confirmed === 'yes' ? 'true' : undefined,
    })}`, { signal }),
  )
}

export async function readLibraryEntry(videoId: string): Promise<LibraryEntry> {
  return json<LibraryEntry>(await fetch(`/api/library/${segment(videoId)}`))
}

export async function previewLibraryEntryDelete(videoId: string): Promise<LibraryEntryDeletePreview> {
  return post<LibraryEntryDeletePreview>(`/api/library/${segment(videoId)}/delete/preview`)
}

export async function deleteLibraryEntry(
  videoId: string,
  videoFileIds: string[],
): Promise<LibraryEntryDeleteVerdict> {
  return post<LibraryEntryDeleteVerdict>(`/api/library/${segment(videoId)}/delete`, { videoFileIds })
}

export async function readOperationLog(filters: {
  act?: string
  search?: string
  page: number
}): Promise<OperationLogPage> {
  return json<OperationLogPage>(
    await fetch(`/api/operation-log?${parameters({
      act: filters.act,
      search: filters.search,
      page: String(filters.page),
    })}`),
  )
}

export async function readLibrarySettings(): Promise<LibrarySettingsState> {
  return json<LibrarySettingsState>(await fetch('/api/settings/library'))
}

export async function saveLibrarySettings(deleteLeftovers: boolean): Promise<LibrarySettingsState> {
  return post<LibrarySettingsState>('/api/settings/library', { deleteLeftovers })
}

/**
 * ADR 0010's second unauthenticated write, and ADR 0009's Restore.
 *
 * One act asked twice. Called without roots it reads the file and answers what
 * it needs; called with them it writes. The document goes up both times rather
 * than being parked on the server between the calls — there is no session to
 * park it under, which is the whole reason this endpoint is anonymous.
 */
export async function restoreBackup(
  document: string,
  roots?: { library: string | null; downloads: string | null },
): Promise<RestoreVerdict> {
  return post<RestoreVerdict>('/api/backup/restore', { document, roots: roots ?? null })
}

/**
 * The Backup, as a file the browser saves.
 *
 * A `POST` rather than a link, because ADR 0040 makes the export a named act and
 * because a link to this is a link to every credential the installation holds —
 * one a prefetch or a mis-click could follow. The response is therefore read
 * here and handed to the browser as a download, which is also what keeps the
 * cookie on it: a plain navigation would carry the session anyway, but nothing
 * would stop the file being re-fetched from history.
 *
 * Returns the name the file was saved under, so that the screen can say which
 * file it just produced rather than that something happened.
 */
export async function exportBackup(): Promise<string> {
  const response = await fetch('/api/backup/export', { method: 'POST' })

  if (response.status === 401) {
    throw new NotSignedIn()
  }

  if (!response.ok) {
    throw new Error(`${response.status} ${response.statusText}`)
  }

  const name = attachmentName(response) ?? 'prdb-fab-backup.json'
  const href = URL.createObjectURL(await response.blob())
  const anchor = document.createElement('a')

  anchor.href = href
  anchor.download = name
  anchor.click()

  // Released once the browser has taken the blob, not before: revoking in the
  // same turn cancels the download in some browsers. Released at all because
  // the object URL is the one copy of a readable credential file this tab would
  // otherwise hold until it is closed.
  setTimeout(() => URL.revokeObjectURL(href), 30_000)

  return name
}

/** The name the server put on the attachment, or null when it did not. */
function attachmentName(response: Response): string | null {
  const disposition = response.headers.get('Content-Disposition') ?? ''
  const quoted = /filename="([^"]+)"/.exec(disposition)

  if (quoted) return quoted[1]

  const bare = /filename=([^;]+)/.exec(disposition)

  return bare ? bare[1].trim() : null
}

/**
 * One value as a path segment. The ids are GUIDs today, so nothing is broken
 * without this — but several of them arrive from `useParams`, which is the
 * address bar, and the query parameters beside them already go through
 * `parameters()`. An address is built the same way wherever it is built.
 */
function segment(value: string | number): string {
  return encodeURIComponent(String(value))
}

function parameters(values: Record<string, string | undefined>): URLSearchParams {
  const answer = new URLSearchParams()

  for (const [name, value] of Object.entries(values)) {
    if (value) answer.set(name, value)
  }

  return answer
}

export type CollectionPreviewPage = Schema['CollectionPreviewPage']
export type CollectionApprovalRequest = Schema['CollectionApprovalRequest']
export function readCollectionPreview(page = 1): Promise<CollectionPreviewPage> {
  return fetch(`/api/collection?page=${page}`).then(json<CollectionPreviewPage>)
}
export function startCollection(directories: string[]): Promise<Schema['CollectionAct']> {
  return post('/api/collection/start', { directories })
}
export function approveCollection(request: CollectionApprovalRequest): Promise<Schema['CollectionAct']> {
  return post('/api/collection/approve', request)
}

export function retryCollection(): Promise<Schema['CollectionAct']> { return post('/api/collection/retry') }

export type AutopilotState = Schema['AutopilotState']
export function readAutopilot(): Promise<AutopilotState> { return fetch('/api/settings/automation/autopilot').then(json<AutopilotState>) }
export function startAutopilot(enabled: boolean, directories: string[]): Promise<Schema['CollectionAct']> {
  return post('/api/settings/automation/autopilot/start', { enabled, directories })
}
export function switchAutopilot(enabled: boolean): Promise<Schema['CollectionAct']> { return post('/api/settings/automation/autopilot', { enabled }) }

export function readAutopilotSelection(page: number): Promise<Schema['AutopilotSelection']> {
  return fetch(`/api/settings/automation/autopilot/selection?page=${page}`).then(json<Schema['AutopilotSelection']>)
}

/** Explicit reveal; held only in the mounted key control, never in the query cache. */
export async function revealConnectionKey(connection: string): Promise<Schema['ConnectionKey']> {
  return post<Schema['ConnectionKey']>(`/api/connections/keys/${segment(connection)}`, {})
}

export async function readLibraryVerification(): Promise<Schema['LibraryVerificationProgress']> {
  return json<Schema['LibraryVerificationProgress']>(await fetch('/api/library/verification'))
}

export async function requestLibraryVerification(onlyUnconfirmed: boolean): Promise<Schema['LibraryVerificationProgress']> {
  return post<Schema['LibraryVerificationProgress']>('/api/library/verification', { onlyUnconfirmed })
}

export type NotificationSettingsState = Schema['NotificationSettingsState']
export async function readNotificationSettings(): Promise<NotificationSettingsState> {
  return json<NotificationSettingsState>(await fetch('/api/settings/notifications'))
}
export async function saveNotificationSettings(enabled: boolean, webhookUrl: string | null): Promise<Schema['NotificationSettingsVerdict']> {
  return post<Schema['NotificationSettingsVerdict']>('/api/settings/notifications', { enabled, webhookUrl })
}

export type CollectionUndoPreview = Schema['CollectionUndoPreview']
export async function readCollectionUndo(page: number): Promise<CollectionUndoPreview> {
  return json<CollectionUndoPreview>(await fetch(`/api/collection/undo?page=${page}`))
}
export async function requestCollectionUndo(revision: CollectionUndoPreview['revision'], evidence: string, ids: string[], all: boolean): Promise<Schema['CollectionAct']> {
  return post<Schema['CollectionAct']>('/api/collection/undo', { revision, evidence, ids, all })
}
export async function resumeCollectionUndo(confirmRestoredReturns: boolean): Promise<Schema['CollectionAct']> {
  return post<Schema['CollectionAct']>('/api/collection/undo/resume', { confirmRestoredReturns })
}
