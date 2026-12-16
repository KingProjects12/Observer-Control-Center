# Local protocol v1

Each frame has a four-byte unsigned little-endian length followed by a UTF-8 JSON object. Endpoints reject lengths outside 2–1,048,576 bytes before parsing. Start with `{"id":"<uuid>","version":1,"command":"hello","data":{}}`. Its reply echoes the ID, version, implemented capabilities and a full snapshot.

Requests carry a new UUID, command and data. Replies contain result or a structured error with code and message. Long operations return operationId. Snapshot activity contains id, state, stage, done, total and error. Zero total means indeterminate progress. Notifications are coalesced full snapshots with increasing sequence. After reconnect the hello snapshot supersedes missed state. The client drops pending requests and never resends an effect automatically. A provider remembers the last 128 effect replies across reconnects. Restarting the provider starts a new session.

Windows enforces PIPE_REJECT_REMOTE_CLIENTS, first-instance protection and a current-user DACL. The server checks client PID and token elevation; the Qt client checks the server PID against its child. Neither endpoint requests elevation. Only the provider's last result can be revealed. There is no command interpreter.

Capabilities: snapshot, reports.refresh, reports.select(path), filters.save(kind,text), export.csv(path), export.analysis, operation.cancel(operationId), result.reveal. File selections accept absolute local CSV paths. History and journal are included in snapshots. PORTING.md tracks remaining parity work.
