# Add a .NET 10 solution-aware cloud flow CLI

Target master from feature/solution-cloud-flows in jotakv/allsetic-power-automate-engine only.

Replace the inherited metadata engine with a strict manual Dataverse ListRecords profile. Add offline validation, solution and reference checks, drift detection, approval gates, explicit state transitions and private definition snapshots.

Review the inherited file removals, organization pinning, owner checks, optimistic concurrency and handling of server-generated JSON. Require an isolated sandbox run before recommending deployment. Release build and 19 offline tests passed locally. No live tenant evidence yet.
