# Local protocol v1

Each frame has a four-byte unsigned little-endian length followed by a UTF-8 JSON object. Endpoints reject lengths outside 2–1,048,576 bytes before parsing. Start with `{"id":"<uuid>","version":1,"command":"hello","data":{}}`. Its reply echoes the ID, version, implemented capabilities and a full snapshot.

Requests carry a new UUID, command and data. Replies contain result or a structured error with code and message. Long operations return operationId. Snapshot activity contains id, state, stage, done, total and error. Zero total means indeterminate progress. Notifications are coalesced full snapshots with increasing sequence. After reconnect the hello snapshot supersedes missed state. The client drops pending requests and never resends an effect automatically. A provider remembers the last 128 effect replies across reconnects. Restarting the provider starts a new session.

Windows enforces PIPE_REJECT_REMOTE_CLIENTS, first-instance protection and a current-user DACL. The server checks client PID and token elevation; the Qt client checks the server PID against its child. Neither endpoint requests elevation. Only the provider's last result can be revealed. There is no command interpreter.

The hello capability list is authoritative. Read operations include snapshot, reports.refresh and table.page(view,query,offset,column,request). A table page returns up to 25 rows and 10 columns, matched totals, and the view request so clients can discard stale results. Rows come from the 2.7.3 CSV reader and analysis types.

Local report actions include reports.select(path), reports.folder, traffic.open(path), flow.import(path), analysis.run(files), analysis.compare(files,later), analysis.clear, export.csv(path), export.analysis, operation.cancel(operationId), result.reveal and report.reveal. Results can only be revealed after the adapter records their path. Multi-file analysis retains per-file diagnostics. Comparative exports include both delta sheets.

Use filters.save(kind,text,previous) with the previously displayed value to detect concurrent edits. settings.save(theme,language,snow) and settings.protocol(https) write the current user's preferences. journal.clear clears the in-memory journal. updates.check queries the stable channel on demand. The Qt preview does not install an update.

Use widgets.refresh(screenColumns,screenRows) to load the desktop layout. widgets.target returns the nearest allowed destination and echoes the placement request without writing to disk. widgets.change carries the action, layout stamp, screen bounds, card ID when applicable and action-specific fields. The editor uses begin, draft changes, then commit or discard. Outside the editor a successful change saves immediately. A conflicting on-disk layout requires reloading before retrying.

Collection actions include collection.nat, collection.retry, collection.traffic and router.probe. An explicit user event supplies addresses, protocol, VPN mode and transient credentials. The provider uses the original router address, private-network and sampling checks. Plain HTTP requires confirmation. analysis.tcp requires both explicit confirmation and an analysis of observed private destinations. Startup and IPC reconnection never initiate router activity. Passwords are omitted from responses, journal and request deduplication records.
