// Generated from openapi.json by `npm run generate:api`. Do not edit.

export interface components {
  schemas: {
    AccessState: {
      passwordSet: boolean
      signedIn: boolean
      nextStep: null | components["schemas"]["OnboardingStep"]
    }
    AccountPreferenceOutcome: "Updated" | "Deferred" | "Rejected" | "NotFound" | "Failed"
    AccountPreferenceVerdict: {
      outcome: components["schemas"]["AccountPreferenceOutcome"]
      desired: boolean
      detail: string
      retryAfterSeconds?: null | number | string
      updated?: boolean
    }
    ActorAlias: {
      name: string
      sitePrdbId: null | string
    }
    ActorBio: {
      prdbId: string
      text: string
    }
    ActorCard: {
      prdbId: string
      name: string
      videoCount: number | string
      favourite: boolean
      hasArtwork: boolean
    }
    ActorLink: {
      site: string
      url: string
    }
    ActorPage: {
      actors: components["schemas"]["ActorCard"][]
      page: number | string
      pageSize: number | string
      total: number | string
      scope: components["schemas"]["CatalogueScope"]
    }
    ActorProfile: {
      prdbId: string
      title: string
      favourite: boolean
      gender: null | string
      birthday: null | string
      birthdayType: null | string
      deathday: null | string
      birthplace: null | string
      haircolor: null | string
      eyecolor: null | string
      breastType: null | string
      heightCm: null | number | string
      braSize: null | string
      waistSizeCm: null | number | string
      hipSizeCm: null | number | string
      nationality: null | string
      ethnicity: null | string
      careerStart: null | number | string
      careerEnd: null | number | string
      tattoos: null | string
      piercings: null | string
      createdAt: null | string
      updatedAt: null | string
      videoLoad: null | components["schemas"]["CatalogueFillView"]
      aliases?: null | components["schemas"]["ActorAlias"][]
      bios?: null | components["schemas"]["ActorBio"][]
      links?: null | components["schemas"]["ActorLink"][]
    }
    ActorVideos: {
      actor: components["schemas"]["ActorProfile"]
      videos: components["schemas"]["VideoPage"]
    }
    AfterDownloadGateChoice: "ExactOnly" | "ExactAndStrong"
    ApplicableAutomationRule: {
      id: string
      name: string
    }
    ArrivingFileReason: "IdenticalFile" | "UnreadableQuality" | "Unidentified" | "Duplicate" | "EntryMissing" | null
    AutomationCapRequest: {
      automaticDownloadCap: number | string
    }
    AutomationCapVerdict: {
      saved: boolean
      automaticDownloadCap: number | string
      reconsidered: number | string
      detail: string
    }
    AutomationDecisionReason: "CollectionPreparation" | "WantedBaseline" | "OutsideRecentWanted" | "NotWanted" | "ConfidenceGate" | "Size" | "IndexerNotAllowed" | "HeldVideo" | "OpenReviewQueue" | "AutomaticDownloadCap" | "RetryBudgetSpent" | "NoReleasesLeft" | "DownloadInFlight" | "SiteIgnored" | "VideoUnavailable" | null
    AutomationIndexer: {
      id: string
      name: string
      enabled: boolean
    }
    AutomationRetryBudgetRequest: {
      retryBudget: number | string
    }
    AutomationRetryBudgetVerdict: {
      saved: boolean
      retryBudget: number | string
      reconsidered: number | string
      detail: string
    }
    AutomationRuleDeletePreview: {
      ruleId: string
      name: string
      existingOrigins: number | string
      detail: string
    }
    AutomationRuleDeleteVerdict: {
      ruleId: string
      reconsidered: number | string
      detail: string
    }
    AutomationRuleRequest: {
      name: null | string
      enabled: boolean
      minimumSize: null | number | string
      maximumSize: null | number | string
      allowedIndexerIds: string[]
    }
    AutomationRuleVerdict: {
      saved: boolean
      ruleId: null | string
      reconsidered: number | string
      detail: string
    }
    AutomationRuleView: {
      id: string
      name: string
      enabled: boolean
      minimumSize: null | number | string
      maximumSize: null | number | string
      allowedIndexers: components["schemas"]["AutomationIndexer"][]
    }
    AutomationSettingsState: {
      automaticDownloadCap: number | string
      retryBudget: number | string
      rules: components["schemas"]["AutomationRuleView"][]
      indexers: components["schemas"]["AutomationIndexer"][]
    }
    AutopilotSelectedVideo: {
      videoId: string
      title: null | string
      initial: boolean
      state: string
    }
    AutopilotSelection: {
      page: number | string
      pageSize: number | string
      total: number | string
      videos: components["schemas"]["AutopilotSelectedVideo"][]
    }
    AutopilotStartRequest: {
      enabled: boolean
      directories: string[]
    }
    AutopilotState: {
      present: boolean
      enabled: boolean
      phase: string
      detail: string
      actionRoute: string
      initialAdmitted: number | string
      admitted: number | string
      excluded: number | string
      enabledCustomRules: number | string
      downloadCap: number | string
      retryBudget: number | string
      initialHeld: number | string
      newAdmitted: number | string
      collectionTotal: number | string
      collectionFiled: number | string
      collectionLeft: number | string
    }
    AutopilotSwitchRequest: {
      enabled: boolean
    }
    BackupRoot: "None" | "Library" | "Downloads" | null
    BackupSummary: {
      formatVersion: number | string
      toolVersion: string
      writtenAt: string
      needsLibraryRoot: boolean
      needsDownloadDirectory: boolean
      recordedLibraryRoot: null | string
      recordedDownloadDirectory: null | string
      indexers: number | string
      automationRules: number | string
      libraryEntries: number | string
      videoFiles: number | string
      downloads: number | string
      arrivingFiles: number | string
    }
    BeforeDownloadGateChoice: "ExactOnly" | "ExactAndStrong" | "ThroughProbable"
    BrowseContext: {
      prdbId: string
      title: string
      favourite: boolean
      ignored: boolean
      metadata?: null | components["schemas"]["SiteMetadata"]
      videoLoad?: null | components["schemas"]["CatalogueFillView"]
    }
    CatalogueActivityCard: {
      prdbId: string
      title: string
      platform: null | string
      representativeVideoId: null | number | string
      videoCount: number | string
      previousCount: number | string
      dailyCounts: (number | string)[]
      latestAddedAt: null | string
      latestReleaseDate: null | string
    }
    CatalogueActivityPage: {
      items: components["schemas"]["CatalogueActivityCard"][]
      page: number | string
      pageSize: number | string
      total: number | string
      through: string
      recentWindowFilling: boolean
    }
    CatalogueDate: "Added" | "Released"
    CatalogueFillOutcome: "Started" | "AlreadyRunning" | "NotFound"
    CatalogueFillStart: {
      outcome: components["schemas"]["CatalogueFillOutcome"]
      load: null | components["schemas"]["CatalogueFillView"]
    }
    CatalogueFillView: {
      active: boolean
      videosSeen: number | string
      limit: number | string
      requestedAt: string
      completedAt: null | string
    }
    CatalogueLink: {
      label: null | string
      url: null | string
    }
    CataloguePlatform: "All" | "Fans" | "OnlyFans" | "Fansly"
    CatalogueScope: "Favourites" | "All" | "Ignored"
    CatalogueSyncOutcome: "Pending" | "Scheduled" | "Current" | "Deferred" | "Failed"
    CatalogueSyncState: {
      surface: string
      outcome: components["schemas"]["CatalogueSyncOutcome"]
      lastSyncedAt: null | string
      detail: null | string
      retryAt: null | string
    }
    CatalogueVideoFilter: "Available" | "All" | "DownloadReady" | "NeedsSearch" | "Wanted" | "Held" | "Outstanding"
    CatalogueVideoSort: "ReleaseDateDescending" | "ReleaseDateAscending" | "CreatedDescending" | "Relevance" | "TitleAscending" | "TitleDescending"
    ChangePasswordOutcome: "Changed" | "WrongPassword" | "TooManyAttempts" | "Refused"
    ChangePasswordRequest: {
      current: null | string
      next: null | string
    }
    ChangePasswordVerdict: {
      outcome: components["schemas"]["ChangePasswordOutcome"]
      refusal: null | string
      sessionsEnded: number | string
      retryAfterSeconds: null | number | string
    }
    CollectionAct: {
      accepted: boolean
      detail: string
    }
    CollectionApprovalRequest: {
      revision: number | string
      moveIds: string[]
      leaveIds: string[]
      allReady: boolean
      leaveUnresolved: boolean
    }
    CollectionPreviewFile: {
      id: string
      sourcePath: string
      sizeBytes: number | string
      videoId: null | string
      title: null | string
      confidence: null | components["schemas"]["IdentificationConfidence"]
      quality: null | string
      destination: null | string
      detail: string
      approved: boolean
      left: boolean
    }
    CollectionPreviewPage: {
      phase: string
      revision: number | string
      error: null | string
      page: number | string
      pageSize: number | string
      total: number | string
      ready: number | string
      unresolved: number | string
      approved: number | string
      left: number | string
      files: components["schemas"]["CollectionPreviewFile"][]
      storage: components["schemas"]["CollectionStorageSpace"]
    }
    CollectionStartRequest: {
      directories: string[]
    }
    CollectionStorageSpace: {
      requiredCopyBytes: number | string
      availableBytes: null | number | string
      insufficient: boolean
    }
    CollectionUndoPreview: {
      revision: number | string
      evidence: string
      phase: string
      page: number | string
      pageSize: number | string
      available: number | string
      files: components["schemas"]["CollectionUndoPreviewFile"][]
      requested: number | string
      completed: number | string
      progress: components["schemas"]["CollectionUndoProgress"][]
    }
    CollectionUndoPreviewFile: {
      id: string
      sourcePath: string
      destinationPath: string
      sizeBytes: number | string
      conflict: null | string
    }
    CollectionUndoProgress: {
      id: string
      sourcePath: string
      destinationPath: string
      state: string
      error: null | string
    }
    CollectionUndoRequest: {
      revision: number | string
      evidence: string
      ids: string[]
      all: boolean
    }
    CollectionUndoResumeRequest: {
      confirmRestoredReturns: boolean
    }
    ConfiguredIndexer: {
      id: string
      name: string
      url: string
      categories: string
      enabled: boolean
      rank: number | string
      dailyQueryBudget: number | string
      lastVerdict: components["schemas"]["IndexerConnectionOutcome"]
      lastCheckedAt: string
      lastSuccessAt: null | string
    }
    ConnectionKey: {
      apiKey: string
    }
    ConnectionsState: {
      prdbConfigured: boolean
      sabnzbdConfigured: boolean
      sabnzbdSkipped: boolean
      sabnzbdUrl: null | string
      sabnzbdCategory: null | string
      completedRoot: null | string
      downloadDirectory: null | string
      indexerCount: number | string
      indexersSkipped: boolean
      libraryRoot: null | string
      prdbKeyHint: null | string
      sabnzbdKeyHint: null | string
      prdbLastCheckedAt: null | string
      prdbLastSuccessAt: null | string
      prdbLastCheckOutcome: null | components["schemas"]["PrdbConnectionOutcome"]
      sabnzbdLastCheckedAt: null | string
      sabnzbdLastSuccessAt: null | string
      sabnzbdLastCheckOutcome: null | components["schemas"]["SabnzbdConnectionOutcome"]
    }
    DashboardArrival: {
      videoId: string
      artworkId: number | string
      title: string
      site: null | string
      filedAt: string
      qualities: string[]
      catalogueNotice: null | string
      sitePrdbId: null | string
      actors: components["schemas"]["PreviewActor"][]
    }
    DashboardDownload: {
      id: string
      title: string
      submissionState: components["schemas"]["DownloadSubmissionState"]
      lastSabnzbdStatus: null | string
      createdAt: string
      downloadPercent: null | number | string
    }
    DashboardState: {
      outstanding: number | string
      awaitingCollection: number | string
      activeDownloads: components["schemas"]["DashboardDownload"][]
      waitingForReview: number | string
      wanted: number | string
      heldWanted: number | string
      recent: components["schemas"]["DashboardArrival"][]
      downloadsByDay: components["schemas"]["DownloadDay"][]
    }
    DownloadCause: "Rejected" | "Failed" | "Unusable" | "Vanished" | "Abandoned" | "Empty" | null
    DownloadDay: {
      date: string
      count: number | string
    }
    DownloadIndexer: {
      id: string
      name: string
    }
    DownloadOrigin: "Person" | "Automation"
    DownloadOriginRuleView: {
      ruleId: null | string
      name: string
    }
    DownloadOriginView: {
      kind: components["schemas"]["DownloadOrigin"]
      rules: components["schemas"]["DownloadOriginRuleView"][]
    }
    DownloadOutcome: "Pending" | "Submitted" | "Rejected" | "SubmissionUnknown" | "ConnectionProblem" | "IndexerProblem" | "ReleaseNotEligible" | "NoReleasesLeft" | "RetryBudgetSpent" | "AlreadyDownloading" | "AlreadyHeld"
    DownloadPage: {
      downloads: components["schemas"]["DownloadViewRow"][]
      indexers: components["schemas"]["DownloadIndexer"][]
      page: number | string
      pageSize: number | string
      total: number | string
      counts: components["schemas"]["DownloadStateCounts"]
    }
    DownloadPlanOutcome: "Ready" | "ReleaseNotEligible" | "NoReleasesLeft" | "RetryBudgetSpent"
    DownloadPreview: {
      outcome: components["schemas"]["DownloadPlanOutcome"]
      downloadId: null | string
      release: components["schemas"]["ReleaseChoice"]
      downloadsSpent: number | string
      retryBudget: number | string
      detail: string
    }
    DownloadPreviewRequest: {
      videoId: string
    }
    DownloadProblem: {
      downloadId: null | string
      cause: null | components["schemas"]["DownloadCause"]
      reviewEntryId: null | string
      reason: null | components["schemas"]["ArrivingFileReason"]
    }
    DownloadRequest: {
      downloadId: string
      videoId: string
    }
    DownloadResetOutcome: "Ready" | "NothingToReset" | "SelectionChanged" | "Reset"
    DownloadResetPreview: {
      outcome: components["schemas"]["DownloadResetOutcome"]
      videoId: string
      downloads: components["schemas"]["DownloadSelectionRow"][]
      detail: string
    }
    DownloadResetRequest: {
      downloadIds: string[]
    }
    DownloadResetVerdict: {
      outcome: components["schemas"]["DownloadResetOutcome"]
      removed: number | string
      detail: string
    }
    DownloadSelectionOutcome: "Ready" | "SelectionChanged" | "Stopped"
    DownloadSelectionPreview: {
      outcome: components["schemas"]["DownloadSelectionOutcome"]
      downloads: components["schemas"]["DownloadSelectionRow"][]
      detail: string
    }
    DownloadSelectionRequest: {
      downloadIds: string[]
    }
    DownloadSelectionRow: {
      id: string
      videoId: string
      submittedName: string
      state: components["schemas"]["DownloadState"]
      cause: null | components["schemas"]["DownloadCause"]
      nzoId: null | string
      origin: components["schemas"]["DownloadOriginView"]
    }
    DownloadSelectionVerdict: {
      outcome: components["schemas"]["DownloadSelectionOutcome"]
      changed: number | string
      detail: string
    }
    DownloadSettingsRequest: {
      preferredQuality: components["schemas"]["PreferredDownloadQuality"]
    }
    DownloadSettingsState: {
      preferredQuality: components["schemas"]["PreferredDownloadQuality"]
    }
    DownloadState: "Outstanding" | "Completed" | "Collected" | "Failed" | "Abandoned"
    DownloadStateCounts: {
      outstanding: number | string
      completed: number | string
      collected: number | string
      failed: number | string
      abandoned: number | string
    }
    DownloadSubmissionState: "Submitted" | "Pending" | "Submitting" | "Unknown" | null
    DownloadVerdict: {
      outcome: components["schemas"]["DownloadOutcome"]
      downloadId: string
      state: null | components["schemas"]["DownloadState"]
      cause: null | components["schemas"]["DownloadCause"]
      nzoId: null | string
      detail: string
      submissionState?: null | components["schemas"]["DownloadSubmissionState"]
    }
    DownloadViewRow: {
      id: string
      videoId: string
      videoTitle: string
      site: null | string
      indexer: components["schemas"]["DownloadIndexer"]
      derivedReleaseId: string
      submittedName: string
      size: null | number | string
      nzoId: null | string
      submissionState: components["schemas"]["DownloadSubmissionState"]
      state: components["schemas"]["DownloadState"]
      cause: null | components["schemas"]["DownloadCause"]
      lastSabnzbdStatus: null | string
      failMessage: null | string
      stageLog: null | string
      outstandingSince: string
      origin: components["schemas"]["DownloadOriginView"]
      createdAt: string
      catalogueNotice?: null | string
      downloadPercent?: null | number | string
      artworkId?: null | number | string
    }
    FileAsRequest: {
      videoId: string
    }
    HealthResponse: {
      status: string
    }
    IdentificationConfidence: "None" | "Partial" | "Probable" | "Strong" | "Exact" | "Ambiguous" | null
    IdentificationGateChoices: {
      beforeDownload: components["schemas"]["BeforeDownloadGateChoice"]
      afterDownload: components["schemas"]["AfterDownloadGateChoice"]
    }
    IdentificationRung: "OsHash" | "PHash" | "Filename" | "ReleaseName" | "Site" | "Md5" | "SiteDateTitle" | "PreviewHash" | "Unrecognised" | null
    IdentificationSettingsRequest: {
      beforeDownload: components["schemas"]["BeforeDownloadGateChoice"]
      afterDownload: components["schemas"]["AfterDownloadGateChoice"]
    }
    IdentificationSettingsVerdict: {
      beforeDownload: components["schemas"]["BeforeDownloadGateChoice"]
      afterDownload: components["schemas"]["AfterDownloadGateChoice"]
      arrivingFilesReconsidered: number | string
      releasesReconsidered: number | string
    }
    IdentificationState: "Unexamined" | "Unremarkable" | "Awaiting" | "Matched" | "SiteOnly" | "Ambiguous" | "Unknown"
    IdentifiedVideo: {
      prdbId: string
      title: string
      site: null | string
    }
    IndexerConnectionOutcome: "Saved" | "WrongKey" | "LimitReached" | "NotAnIndexer" | "Refused" | "NotRightNow" | "AlreadyAdded" | "NoCategories"
    IndexerConnectionRequest: {
      name: null | string
      url: null | string
      apiKey: null | string
    }
    IndexerConnectionVerdict: {
      outcome: components["schemas"]["IndexerConnectionOutcome"]
      detail: string
      categories: string[]
    }
    IndexerDeletePreview: {
      indexerId: string
      name: string
      cachedReleases: number | string
      downloads: number | string
      rulesReferencing: number | string
      rulesLosingTheirLastIndexer: number | string
    }
    IndexerDeleteVerdict: {
      indexerId: string
      name: string
      cachedReleases: number | string
      rulesDisabled: number | string
    }
    IndexerMoveRequest: {
      up: boolean
    }
    IndexerMoveVerdict: {
      indexerId: string
      detail: string
    }
    IndexerRangeCoverage: {
      days: number | string
      fresh: boolean
      completedAt: null | string
      proofStartedAt: null | string
      oldestProvedAt: null | string
      resumeOffset: number | string
      passInProgress: boolean
    }
    IndexerSettingsRequest: {
      enabled: boolean
      dailyQueryBudget: null | number | string
    }
    IndexerSettingsVerdict: {
      saved: boolean
      enabled: boolean
      dailyQueryBudget: number | string
      detail: string
    }
    LibraryActor: {
      id: string
      name: string
    }
    LibraryCard: {
      id: string
      artworkId: number | string
      title: string
      site: null | string
      releaseDate: null | string
      qualities: string[]
      runtimeSeconds: null | number | string
      catalogueNotice?: null | string
      activeDownloadId?: null | string
      activeDownloadState?: null | components["schemas"]["DownloadState"]
      activeSubmissionState?: null | components["schemas"]["DownloadSubmissionState"]
      downloadPercent?: null | number | string
      downloadProblem?: null | components["schemas"]["DownloadProblem"]
      sitePrdbId?: null | string
      platform?: null | string
      actors?: null | components["schemas"]["PreviewActor"][]
    }
    LibraryEntry: {
      id: string
      title: string
      site: null | string
      releaseDate: null | string
      consensusRuntimeMs: null | number | string
      consensusRuntimeSpreadMs: null | number | string
      consensusRuntimeFileCount: null | number | string
      entryDirectory: string
      filedAt: string
      actors: components["schemas"]["LibraryActor"][]
      files: components["schemas"]["LibraryFile"][]
      operations: components["schemas"]["OperationLogPage"]
      catalogueNotice?: null | string
      sitePrdbId?: null | string
    }
    LibraryEntryDeleteFile: {
      id: string
      fileName: string
      path: string
      quality: string
      sizeBytes: number | string
    }
    LibraryEntryDeleteOutcome: "Ready" | "EntryChanged" | "Deleted"
    LibraryEntryDeletePreview: {
      outcome: components["schemas"]["LibraryEntryDeleteOutcome"]
      videoId: string
      entryDirectory: string
      files: components["schemas"]["LibraryEntryDeleteFile"][]
      detail: string
    }
    LibraryEntryDeleteRequest: {
      videoFileIds: string[]
    }
    LibraryEntryDeleteVerdict: {
      outcome: components["schemas"]["LibraryEntryDeleteOutcome"]
      deletedFiles: number | string
      detail: string
    }
    LibraryEntrySort: "FiledAtDescending" | "FiledAtAscending" | "TitleAscending" | "TitleDescending"
    LibraryFile: {
      id: string
      filedPath: string
      quality: string
      sizeBytes: number | string
      runtimeSeconds: null | number | string
      width: null | number | string
      height: null | number | string
      videoCodec: null | string
    }
    LibraryFilter: {
      id: string
      name: string
    }
    LibraryFilters: {
      sites: components["schemas"]["LibraryFilter"][]
      actors: components["schemas"]["LibraryFilter"][]
      qualities: string[]
    }
    LibraryPage: {
      entries: components["schemas"]["LibraryCard"][]
      filters: components["schemas"]["LibraryFilters"]
      page: number | string
      pageSize: number | string
      total: number | string
    }
    LibraryRootOutcome: "Saved" | "SavedWithWarning" | "NotAbsolute" | "Missing" | "NotWritable" | "InsideDownloadDirectory" | "ContainsDownloadDirectory"
    LibraryRootRequest: {
      path: null | string
    }
    LibraryRootVerdict: {
      outcome: components["schemas"]["LibraryRootOutcome"]
      detail: string
    }
    LibrarySettingsRequest: {
      deleteLeftovers: boolean
    }
    LibrarySettingsState: {
      libraryRoot: null | string
      deleteLeftovers: boolean
    }
    LibraryVerificationProgress: {
      total: number | string
      pending: number | string
      unconfirmed: number | string
    }
    LibraryVerificationRequest: {
      onlyUnconfirmed: boolean
    }
    ManualSearchIndexerState: "Queued" | "Searching" | "Deferred" | "Searched" | "Failed"
    ManualSearchIndexerView: {
      indexerId: string
      indexer: string
      state: components["schemas"]["ManualSearchIndexerState"]
      startedAt: null | string
      finishedAt: null | string
      deferredUntil: null | string
      resultsSeen: number | string
      rowsAdded: number | string
      detail: null | string
      canRetry: boolean
    }
    ManualSearchPhase: "Queued" | "Searching" | "Deferred" | "Identifying" | "Complete" | "Failed"
    ManualSearchRequest: {
      videoId: string
      indexerId: null | string
    }
    ManualSearchResultCounts: {
      seen: number | string
      added: number | string
      pending: number | string
      awaiting: number | string
      matchedVideo: number | string
      matchedOtherVideo: number | string
      ambiguous: number | string
      siteOnly: number | string
      unknown: number | string
      unremarkable: number | string
    }
    ManualSearchRetryOutcome: "Scheduled" | "SearchNotFound" | "IndexerNotSelected" | "NotRetryable"
    ManualSearchRetryVerdict: {
      outcome: components["schemas"]["ManualSearchRetryOutcome"]
    }
    ManualSearchStartOutcome: "Started" | "AlreadyRunning" | "VideoNotFound" | "TitleNotSearchable" | "NoEnabledIndexers" | "IndexerNotEnabled"
    ManualSearchStartVerdict: {
      outcome: components["schemas"]["ManualSearchStartOutcome"]
      searchId: null | string
      detail: string
    }
    ManualSearchView: {
      id: string
      videoId: string
      videoTitle: string
      query: string
      requestedAt: string
      phase: components["schemas"]["ManualSearchPhase"]
      active: boolean
      indexers: components["schemas"]["ManualSearchIndexerView"][]
      results: components["schemas"]["ManualSearchResultCounts"]
    }
    NavigationCounts: {
      outstanding: number | string
      waitingForReview: number | string
    }
    NotificationSettingsRequest: {
      enabled: boolean
      webhookUrl: null | string
    }
    NotificationSettingsState: {
      enabled: boolean
      configured: boolean
      lastDeliveredAt: null | string
      error: null | string
    }
    NotificationSettingsVerdict: {
      accepted: boolean
      detail: string
    }
    OnboardingOutcome: "Taken" | "Skipped" | "NotTheCurrentStep" | "NotConfigured" | "NotSkippable"
    OnboardingStep: "Password" | "PrdbKey" | "Sabnzbd" | "Indexers" | "LibraryRoot" | "Publishing" | "Complete" | "Collection" | null
    OnboardingStepRequest: {
      step: components["schemas"]["OnboardingStep"]
    }
    OnboardingVerdict: {
      outcome: components["schemas"]["OnboardingOutcome"]
      detail: string
      nextStep: components["schemas"]["OnboardingStep"]
    }
    OperationLogEntry: {
      id: string
      act: string
      videoId: null | string
      downloadId: null | string
      origin: null | components["schemas"]["DownloadOriginView"]
      pathBefore: null | string
      pathAfter: null | string
      displacedPath: null | string
      leftoverNamesJson: null | string
      actor: string
      reason: string
      at: string
    }
    OperationLogPage: {
      entries: components["schemas"]["OperationLogEntry"][]
      page: number | string
      pageSize: number | string
      total: number | string
    }
    PrdbConnectionOutcome: "Saved" | "WrongKey" | "NoApiAccess" | "QuotaSpent" | "NotRightNow" | "AnotherAccount" | null
    PrdbConnectionRequest: {
      apiKey: null | string
      confirmAnotherAccount: boolean
    }
    PrdbConnectionVerdict: {
      outcome: components["schemas"]["PrdbConnectionOutcome"]
      detail: string
      retryAfterSeconds: null | number | string
    }
    PreferredDownloadQuality: "P480" | "P720" | "P1080" | "P2160"
    PreviewActor: {
      prdbId: string
      name: string
    }
    PreviewBackfillOffer: {
      eligible: number | string
      publishing: boolean
      explained: boolean
      connected: boolean
      askable?: boolean
    }
    PreviewBackfillState: "Running" | "Paused" | "Cancelled" | "Finished"
    PreviewBackfillVerdict: {
      id: null | string
      refusal: null | string
    }
    PreviewHashOutcome: "NoEvidence" | "Conflicting" | "OutsideTheCandidates" | "WaitingForTheCatalogue" | "Assigned" | "NotNeeded"
    PreviewImage: {
      prdbId: string
      chosen: boolean
    }
    PreviewPictureAsk: {
      outcome: components["schemas"]["PreviewPictureOutcome"]
    }
    PreviewPictureOutcome: "Asked" | "AlreadyKnown" | "PrdbPublishesNone" | "VideoNotFound"
    ProblemDetails: {
      type?: null | string
      title?: null | string
      status?: null | number | string
      detail?: null | string
      instance?: null | string
    }
    PublicationProgressState: {
      publishing: boolean
      explained: boolean
      connected: boolean
      tally: components["schemas"]["PublicationTally"]
      uncertain: components["schemas"]["UncertainPublication"][]
      request: null | components["schemas"]["PublicationRequest"]
      offer: components["schemas"]["PreviewBackfillOffer"]
    }
    PublicationRequest: {
      id: string
      state: components["schemas"]["PreviewBackfillState"]
      selected: number | string
      takenUp: number | string
      requestedAt: string
      settledAt: null | string
      note: null | string
      remaining: number | string
    }
    PublicationTally: {
      waiting: number | string
      ready: number | string
      sending: number | string
      submitted: number | string
      shown: number | string
      refused: number | string
      uncertain: number | string
      dropped: number | string
    }
    RecentWindowCoverageState: {
      days: number | string
      complete: boolean
      catalogue: components["schemas"]["RecentWindowSource"]
      indexers: components["schemas"]["RecentWindowIndexer"][]
      catalogueDetailsDue: number | string
      identificationsDue: number | string
      videoChanges?: null | components["schemas"]["VideoChangeProgress"]
      indexerInitialDays: number | string
      identificationInputsDue: number | string
    }
    RecentWindowIndexer: {
      id: string
      name: string
      complete: boolean
      completedAt: null | string
      oldestProvedAt: null | string
      passInProgress: boolean
      ranges?: null | components["schemas"]["IndexerRangeCoverage"][]
      headLastSucceededAt?: null | string
    }
    RecentWindowSource: {
      complete: boolean
      completedAt: null | string
      oldestProvedAt: null | string
      passInProgress: boolean
      baselinePhase?: null | string
      baselinePages: number | string
      baselineDocuments: number | string
    }
    ReleaseCandidate: {
      prdbId: string
      title: string
      site: null | string
    }
    ReleaseChoice: {
      id: number | string
      indexerId: string
      indexerName: string
      derivedReleaseId: string
      title: string
      size: null | number | string
      confidence: null | components["schemas"]["IdentificationConfidence"]
      position: null | number | string
      exclusion: null | components["schemas"]["ReleaseExclusion"]
      matchedBy?: null | components["schemas"]["IdentificationRung"]
    }
    ReleaseContext: {
      kind: components["schemas"]["ReleaseContextKind"]
      prdbId: string
      title: string
    }
    ReleaseContextKind: "Video" | "Site" | "Actor"
    ReleaseDiscoveryRoutine: {
      kind: components["schemas"]["ReleaseDiscoveryRoutineKind"]
      target: null | string
      label: string
      detail: string
      dueAt: string
      lastSuccessAt: null | string
      lastFailureAt: null | string
      consecutiveFailures: number | string
    }
    ReleaseDiscoveryRoutineKind: "WantedSweep" | "Screening" | "BackwardsScreening" | "Identification"
    ReleaseDiscoveryRunNowRequest: {
      kind: components["schemas"]["ReleaseDiscoveryRoutineKind"]
      target: null | string
    }
    ReleaseDiscoveryRunNowVerdict: {
      accepted: boolean
      detail: string
    }
    ReleaseExclusion: "PasswordProtected" | "ConfidenceNotAllowed" | "Consumed" | "MissingDownload" | null
    ReleaseIndexer: {
      id: string
      name: string
      rank: number | string
    }
    ReleasePage: {
      context: components["schemas"]["ReleaseContext"]
      releases: components["schemas"]["ReleaseViewRow"][]
      indexers: components["schemas"]["ReleaseIndexer"][]
      page: number | string
      pageSize: number | string
      total: number | string
      acquisition: null | components["schemas"]["VideoAcquisition"]
      recentWindow: components["schemas"]["RecentWindowCoverageState"]
    }
    ReleaseViewRow: {
      id: number | string
      title: string
      indexer: components["schemas"]["ReleaseIndexer"]
      size: null | number | string
      firstSeenAt: string
      identificationState: components["schemas"]["IdentificationState"]
      confidence: null | components["schemas"]["IdentificationConfidence"]
      matchedBy: null | components["schemas"]["IdentificationRung"]
      video: null | components["schemas"]["IdentifiedVideo"]
      candidates: components["schemas"]["ReleaseCandidate"][]
      siteOnlyMatch: null | components["schemas"]["SiteOnlyMatch"]
      rankingPosition: null | number | string
      rankingExclusion: null | components["schemas"]["ReleaseExclusion"]
      applicableRules: components["schemas"]["ApplicableAutomationRule"][]
      automaticDecisionReason: null | components["schemas"]["AutomationDecisionReason"]
      qualityHint?: null | string
    }
    ReportingSettingsRequest: {
      reportFulfilments: boolean
      reportConfirmedAssignments: boolean
      publishGeneratedPreviews: boolean
    }
    ReportingSettingsState: {
      reportFulfilments: boolean
      fulfilmentBacklog: number | string
      reportConfirmedAssignments: boolean
      confirmedAssignmentBacklog: number | string
      publishGeneratedPreviews: boolean
      previewPublicationExplained: boolean
    }
    RestoreOutcome: "Restored" | "NotOffered" | "NotABackup" | "FromANewerTool" | "RootsNeeded" | "NotEmpty" | "LibraryRootRefused" | "DownloadDirectoryRefused" | "PathOutsideItsRoot"
    RestoreRequest: {
      document: null | string
      roots: null | components["schemas"]["RestoreRootsRequest"]
    }
    RestoreRootsRequest: {
      library: null | string
      downloads: null | string
    }
    RestoreVerdict: {
      outcome: components["schemas"]["RestoreOutcome"]
      detail: string
      summary: null | components["schemas"]["BackupSummary"]
      found: string[]
      refusal: null | components["schemas"]["RootRefusal"]
      refusedRoot: null | components["schemas"]["BackupRoot"]
      writtenBy: null | string
    }
    ReviewConfirmRefusal: {
      arrivingFileId: string
      fileName: null | string
      detail: string
    }
    ReviewConfirmRequest: {
      proposals: components["schemas"]["ReviewProposal"][]
    }
    ReviewConfirmVerdict: {
      confirmed: number | string
      refused: components["schemas"]["ReviewConfirmRefusal"][]
    }
    ReviewDecisionOutcome: "SelectionChanged" | "CannotAct" | "VideoNotFound" | "QueuedForFiling" | "QueuedForReplacement"
    ReviewDecisionVerdict: {
      outcome: components["schemas"]["ReviewDecisionOutcome"]
      detail: string
    }
    ReviewDownload: {
      id: string
      name: string
    }
    ReviewFiledFile: {
      path: string
      quality: string
      sizeBytes: number | string
    }
    ReviewPicture: {
      prdbId: string
      version: string
      sprite: boolean
    }
    ReviewProposal: {
      arrivingFileId: string
      videoId: string
    }
    ReviewQueueAction: "FileAs" | "Replace" | "FileAsOnlyCopy" | null
    ReviewQueueCount: {
      open: number | string
    }
    ReviewQueueCounts: {
      proposed: number | string
      candidates: number | string
      library: number | string
      noMatch: number | string
    }
    ReviewQueueEntry: {
      id: string
      reason: components["schemas"]["ArrivingFileReason"]
      group: components["schemas"]["ReviewQueueGroup"]
      actingAction: null | components["schemas"]["ReviewQueueAction"]
      fileName: string
      path: string
      isOnDisk: boolean
      sizeBytes: number | string
      runtimeSeconds: null | number | string
      quality: null | string
      width: null | number | string
      height: null | number | string
      videoCodec: null | string
      probeError: null | string
      confidence: null | components["schemas"]["IdentificationConfidence"]
      matchedBy: null | components["schemas"]["IdentificationRung"]
      video: null | components["schemas"]["ReviewVideo"]
      candidates: components["schemas"]["ReviewVideo"][]
      filedFile: null | components["schemas"]["ReviewFiledFile"]
      download: null | components["schemas"]["ReviewDownload"]
      release: string
      indexer: string
      automaticIdentification: components["schemas"]["PreviewHashOutcome"]
      pictures: components["schemas"]["ReviewPicture"][]
    }
    ReviewQueueGroup: "Proposed" | "Candidates" | "Library" | "NoMatch"
    ReviewQueuePage: {
      entries: components["schemas"]["ReviewQueueEntry"][]
      page: number | string
      pageSize: number | string
      total: number | string
      counts: components["schemas"]["ReviewQueueCounts"]
    }
    ReviewSelectionFile: {
      id: string
      fileName: string
      path: string
      sizeBytes: number | string
      reason: components["schemas"]["ArrivingFileReason"]
      isOnDisk: boolean
    }
    ReviewSelectionOutcome: "Ready" | "SelectionChanged" | "Deleted" | "Dismissed"
    ReviewSelectionPreview: {
      outcome: components["schemas"]["ReviewSelectionOutcome"]
      files: components["schemas"]["ReviewSelectionFile"][]
      detail: string
    }
    ReviewSelectionRequest: {
      arrivingFileIds: string[]
    }
    ReviewSelectionVerdict: {
      outcome: components["schemas"]["ReviewSelectionOutcome"]
      changed: number | string
      detail: string
    }
    ReviewVideo: {
      id: string
      title: string
      site: null | string
      releaseDate: null | string
      consensusRuntimeMs?: null | number | string
      consensusRuntimeFileCount?: null | number | string
      artworkId?: null | number | string
      catalogueNotice?: null | string
    }
    ReviewVideoSearchPage: {
      videos: components["schemas"]["ReviewVideo"][]
      page: number | string
      pageSize: number | string
      total: number | string
    }
    RootRefusal: "Unanswered" | "NotAbsolute" | "Missing" | "NotReadable" | "NotWritable" | "TheSameAsTheOther" | "OverlapsTheOther" | null
    RunNowOutcome: "Accepted" | "Deferred" | "Refused" | null
    RunNowVerdict: {
      outcome: components["schemas"]["RunNowOutcome"]
      detail: string
      accepted?: boolean
    }
    SabnzbdCategoriesRequest: {
      url: null | string
      apiKey: null | string
    }
    SabnzbdCategoriesVerdict: {
      outcome: components["schemas"]["SabnzbdConnectionOutcome"]
      detail: string
      categories: components["schemas"]["SabnzbdCategory"][]
    }
    SabnzbdCategory: {
      name: string
      completedRoot: string
    }
    SabnzbdConnectionOutcome: "Saved" | "WrongKey" | "AccessDenied" | "NotSabnzbd" | "NotRightNow" | "UnknownCategory" | "DownloadDirectoryMissing" | "DownloadDirectoryUnreadable" | null
    SabnzbdConnectionRequest: {
      url: null | string
      apiKey: null | string
      category: null | string
      downloadDirectory: null | string
    }
    SabnzbdConnectionVerdict: {
      outcome: components["schemas"]["SabnzbdConnectionOutcome"]
      detail: string
      completedRoot: null | string
    }
    SetPasswordOutcome: "Set" | "AlreadySet" | "Refused"
    SetPasswordRequest: {
      password: null | string
    }
    SetPasswordVerdict: {
      outcome: components["schemas"]["SetPasswordOutcome"]
      refusal: null | string
    }
    SignInOutcome: "SignedIn" | "WrongPassword" | "TooManyAttempts" | "NoPasswordYet"
    SignInRequest: {
      password: null | string
    }
    SignInVerdict: {
      outcome: components["schemas"]["SignInOutcome"]
      retryAfterSeconds: null | number | string
    }
    SiteCard: {
      prdbId: string
      title: string
      network: null | string
      videoCount: number | string
      heldVideoCount: number | string
      favourite: boolean
      representativeVideoId: null | number | string
      ignored: boolean
    }
    SiteMetadata: {
      network: null | string
      url: null | string
      platformId: null | string
      platformKey: null | string
      platformTitle: null | string
      accountHandle: null | string
      links: components["schemas"]["CatalogueLink"][]
    }
    SiteOnlyMatch: {
      prdbId: string
      title: string
    }
    SitePage: {
      sites: components["schemas"]["SiteCard"][]
      page: number | string
      pageSize: number | string
      total: number | string
      scope: components["schemas"]["CatalogueScope"]
    }
    SiteVideos: {
      site: components["schemas"]["BrowseContext"]
      videos: components["schemas"]["VideoPage"]
    }
    SpriteTiles: {
      usable: boolean
      tiles: components["schemas"]["SpriteTileView"][]
      coming: boolean
    }
    SpriteTileView: {
      startMs: number | string
      endMs: number | string
      x: number | string
      y: number | string
      width: number | string
      height: number | string
    }
    StatusCondition: {
      kind: components["schemas"]["StatusConditionKind"]
      title: string
      detail: string
      stage: string
      cleared: boolean
      route: null | string
      deferral?: null | components["schemas"]["StatusDeferral"]
    }
    StatusConditionKind: "Gap" | "Brake"
    StatusDeferral: {
      reason: string
      retryAt: string
      work: string
      target: null | string
      source: string
    }
    StatusFact: {
      label: string
      value: string
      route: null | string
    }
    StatusLink: {
      label: string
      route: string
    }
    StatusRoutine: {
      name: string
      target: null | string
      label: string
      stage: string
      dueAt: string
      lastSuccessAt: null | string
      lastFailureAt: null | string
      consecutiveFailures: number | string
      backingOff: boolean
      workSetSize: null | number | string
      lastCompletedAt: null | string
      resultsSeen: null | number | string
      rowsAdded: null | number | string
      lastRunNowAt: null | string
      lastRunNowOutcome: null | components["schemas"]["RunNowOutcome"]
      lastRunNowDetail: null | string
      runNowPending: boolean
    }
    StatusRunNowRequest: {
      name: string
      target: null | string
    }
    StatusStage: {
      id: string
      title: string
      routines: components["schemas"]["StatusRoutine"][]
      facts: components["schemas"]["StatusFact"][]
      gaps: components["schemas"]["StatusCondition"][]
      brakes: components["schemas"]["StatusCondition"][]
    }
    StatusState: {
      gapCount: number | string
      lastUsefulAct: null | components["schemas"]["StatusUsefulAct"]
      stages: components["schemas"]["StatusStage"][]
      related: components["schemas"]["StatusLink"][]
    }
    StatusUsefulAct: {
      act: string
      at: null | string
    }
    UncertainPublication: {
      id: string
      videoId: string
      osHash: string
      at: null | string
      note: null | string
      holds: boolean
    }
    UserPreviewAsk: {
      outcome: components["schemas"]["UserPreviewOutcome"]
    }
    UserPreviewCard: {
      prdbId: string
      version: string
      sprite: boolean
      width: number | string
      height: number | string
      tileWidth: null | number | string
      tileHeight: null | number | string
      tileCount: null | number | string
    }
    UserPreviewOutcome: "Asked" | "Fresh"
    VideoAcquisition: {
      downloadsSpent: number | string
      retryBudget: number | string
      nextRelease: null | components["schemas"]["ReleaseChoice"]
      downloads: components["schemas"]["DownloadSelectionRow"][]
      heldQualities: string[]
      siteIgnored: boolean
    }
    VideoActivity: {
      prdbId: string
      wanted: boolean
      wantedSyncPending: boolean
      wantedSyncFailure: null | string
      heldQualities: string[]
      activeDownloadId: null | string
      activeDownloadState: null | components["schemas"]["DownloadState"]
      activeSubmissionState: null | components["schemas"]["DownloadSubmissionState"]
      downloadPercent: null | number | string
      downloadProblem: null | components["schemas"]["DownloadProblem"]
      downloadReady: boolean
      availability: components["schemas"]["VideoAvailability"]
      bestAvailableQuality: null | string
    }
    VideoAvailability: "Ready" | "ReleasesNeedInspection" | "NoIdentifiedRelease"
    VideoCard: {
      id: number | string
      prdbId: string
      title: string
      site: null | string
      sitePrdbId: null | string
      releaseDate: null | string
      downloadReady: boolean
      wanted: boolean
      wantedSyncPending: boolean
      wantedSyncFailure?: null | string
      outstanding: boolean
      heldQualities?: null | string[]
      availability?: components["schemas"]["VideoAvailability"]
      activeDownloadId?: null | string
      activeDownloadState?: null | components["schemas"]["DownloadState"]
      siteIgnored: boolean
      catalogueNotice?: null | string
      durationMs?: null | number | string
      activeSubmissionState?: null | components["schemas"]["DownloadSubmissionState"]
      downloadPercent?: null | number | string
      downloadProblem?: null | components["schemas"]["DownloadProblem"]
      createdAtUtc?: null | string
      platform?: null | string
      actors?: null | components["schemas"]["PreviewActor"][]
      bestAvailableQuality?: null | string
    }
    VideoChangeProgress: {
      baselineCompletedAt: null | string
      caughtUpAt: null | string
      lagSeconds: null | number | string
      fresh: boolean
    }
    VideoPage: {
      videos: components["schemas"]["VideoCard"][]
      page: number | string
      pageSize: number | string
      total: number | string
    }
    VideoPreview: {
      video: components["schemas"]["VideoCard"]
      durationMs: null | number | string
      durationSpreadMs: null | number | string
      durationFileCount: null | number | string
      picturesComing: boolean
      actors: components["schemas"]["PreviewActor"][]
      images: components["schemas"]["PreviewImage"][]
      userPreviews: components["schemas"]["UserPreviewCard"][]
      userPreviewsComing: boolean
      description?: null | string
      stashdbSceneId?: null | string
      siteMetadata?: null | components["schemas"]["SiteMetadata"]
    }
    WantedList: {
      videos: components["schemas"]["VideoCard"][]
      page: number | string
      pageSize: number | string
      total: number | string
      feedHasRun: boolean
      recentWindowFilling: boolean
    }
    WantedVideoSort: "WantedDescending" | "WantedAscending" | "ReleaseDateDescending" | "ReleaseDateAscending" | "TitleAscending" | "TitleDescending"
    WhatsNewArrivals: {
      newCount: number | string
      started: boolean
      newestVideoId?: null | number | string
      newestCreatedAt?: null | string
    }
    WhatsNewObservation: {
      videoId: number | string
      createdAt: string
    }
    WhatsNewPage: {
      videos: components["schemas"]["VideoCard"][]
      page: number | string
      pageSize: number | string
      total: number | string
      newCount: number | string
      checkpointVideoId: null | number | string
      checkpointCreatedAt: null | string
    }
  }
}
