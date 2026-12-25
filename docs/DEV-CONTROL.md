# Dev control

A way to drive a running PackItPro from outside: read its state, add files, press buttons, pack, take screenshots.
For development only. A normal start does not open it.

## Quick start

```powershell
dotnet run --project tools/PackItPro.DevMcp -- --home .dev-scratch --smoke   # build, start, smoke test, exit code 1 on failure
```

For an AI agent, [.mcp.json](../.mcp.json) in the top folder registers the MCP server `packitpro-dev`. Call `launch` first: it builds the
current code and starts it on `.dev-scratch/`, which git ignores.

## Turning it on

| Switch | Effect |
| --- | --- |
| `--dev` or `PACKITPRO_DEV=1` | Opens the control pipe |
| `--home <folder>` or `PACKITPRO_HOME` | Uses that folder instead of `%LocalAppData%\PackItPro` and `%AppData%\PackItPro` |

Any other folder than the two real ones is a **scratch home**. There the app shows no toasts and does not look for updates at the start.
The MCP server refuses to launch on the real folders. With `PACKITPRO_PORTABLE=1` the folder counts as real data, so deleting is refused there.

## Protocol

The app opens the named pipe `packitpro-dev-<pid>` for the current user and writes its name to `<home>/dev-control.json`.
One client at a time. Each request and answer is one line of JSON:

```
{"id":1,"cmd":"get_setting","args":{"name":"RequiresAdmin"}}
{"id":1,"ok":true,"result":{"name":"RequiresAdmin","type":"bool","value":false}}
{"id":2,"ok":false,"error":"unknown command 'x'"}
```

## Commands

| Group | Commands |
| --- | --- |
| State | `ping`, `state`, `list_files`, `controls`, `logs`, `problems`, `wait_idle`, `screenshot` |
| Package | `add_files`, `edit_file`, `add_shortcut` |
| Settings | `list_settings`, `get_setting`, `set_setting` |
| Interface | `invoke`, `click`, `key`, `scroll`, `set_text`, `window`, `pick` |
| End | `exit` |

The MCP server has one tool for each, with its arguments described, and three of its own: `launch`, `pack` (the whole way through the real
windows) and `smoke` (every window in both themes and two sizes, then a real package).

## Safety rules

- Settings that look like a key, token or password are shown as `<hidden>`; reading or writing them is refused, and so is typing into such a box.
- Commands that delete something work only on a scratch home.
- Screenshots, packages and picker answers must lie in the data folder or the temp folder.
- `pack` never runs the package.

## Limits

- `invoke` and `key` reach the main window even while a dialog is open. A real mouse or keyboard cannot do that.
- Drag and drop, toasts and the administrator prompt cannot be driven.
- `StubInstaller` has no control pipe.
