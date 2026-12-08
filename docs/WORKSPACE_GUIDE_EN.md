# Observer 2.6.0: workspace guide

[Latest portable EXE](https://github.com/KingProjects12/Observer-Control-Center/releases/latest/download/Observer.ControlCenter.exe) · [Latest release, installer and SHA-256 files](https://github.com/KingProjects12/Observer-Control-Center/releases/latest) · [Русский](WORKSPACE_GUIDE_RU.md)

## Choose a module

Pick a module on the start screen. Use **Modules** to return to the start screen.

| Module | What to use it for |
| --- | --- |
| **Routers** | Collect NAT snapshots from authorized Keenetic routers. Enter their addresses and credentials, set the office subnet, and start collection. Prefer HTTPS with a trusted certificate. **VPN REMOTE** uses an existing authorized VPN connection; it does not create one. |
| **Connections** | Open saved connection CSVs, analyze them, compare two periods, or export the analysis as CSV or Excel (XLSX). A new router collection is not required. |
| **TCP** | Check TCP reachability for destinations from your observations. The result is a reachability check from the computer running Observer, not confirmation of a service's identity. |
| **Traffic** | Collect and review traffic statistics by device for the selected period. |
| **Issues** | Review failed or incomplete NAT collections. **Retry incomplete** retries only the affected routers. |

If a new analysis fails, Observer keeps the previous successful result. Check which input produced the displayed results before exporting. Review reports and logs before sharing them. A NAT snapshot may not include all VPN or LAN traffic.

## Update the portable version

Keep the name `Observer.ControlCenter.exe` so built-in updates can replace it. Open **Updates** from the app toolbar to check for a release. Observer verifies the SHA-256 checksum and asks for confirmation before replacing the EXE.
