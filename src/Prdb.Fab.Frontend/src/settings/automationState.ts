export function autopilotPhase(phase: string) {
  return ({ NotAdopted: 'Not started', Off: 'Off', PreparationRequired: 'Collection check needed', Preview: 'Your review is needed', Active: 'On',
    Inventory: 'Checking your collection', Probing: 'Reading files', Identifying: 'Identifying files', Planning: 'Preparing your preview',
    Importing: 'Importing approved files', Validating: 'Checking approved files', WantedBaseline: 'Waiting for Wanted sync',
    Connections: 'Connection needed', Setup: 'Setup needed' } as Record<string, string>)[phase] ?? 'Preparing'
}

export function customRules(enabled: number | string) {
  const count = Number(enabled)
  return `${count} custom ${count === 1 ? 'rule' : 'rules'} enabled`
}
