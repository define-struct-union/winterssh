# winterssh

**Windows Terminal ssh reconnector.** When an ssh session drops (or you log out), a card appears right in the
tab. Press Enter and you are back on the same server, in the same folder, with your AI CLI (`claude`, `agy`) resumed.

![A connection drops, the card appears, Enter reconnects and resumes claude](docs/demo.gif)

## How it works

- `ssh` in PowerShell becomes a one-line profile function that runs `winterssh.exe`. It starts the normal `ssh.exe`
  in the same tab and passes a session id along (`LC_WINTERSSH_ID`). Anything that is not a plain interactive login
  (`ssh host cmd`, `-N`, scp, git) goes straight to ssh.
- On the server, `~/.winterssh.sh` (loaded from `~/.bashrc`) saves the current folder at every prompt and the last
  `claude`/`agy` command, per session.
- When ssh exits, the card asks the server where you were, retrying while the network is down. Enter reconnects
  with `ssh -t host 'cd <folder>; claude -c; exec $SHELL -l'`.

## Install

In PowerShell:

```powershell
irm https://raw.githubusercontent.com/define-struct-union/winterssh/main/install.ps1 | iex
```

This downloads the source, builds it with the .NET 8 SDK (offering to install it with winget if it's missing),
installs winterssh to `%LOCALAPPDATA%\winterssh`, adds the `ssh` function to your PowerShell profile and offers to
set up servers. No admin rights needed; run it again to update. Prefer to read first? Clone the repo and run
`install.cmd`.

You need Windows 10/11 with the OpenSSH client (built in). Servers need bash and an sshd that accepts `LC_*`
variables (the default on Debian/Ubuntu). In a new tab, set up each server once, then use ssh as always:

```powershell
ssh --install-remote myserver
ssh myserver
```

**Card keys:** `↑↓` select · `Space` or `1`–`9` toggle a step · `Enter` reconnect · `Esc` close · `r` retry now

## Settings

Optional, in `%APPDATA%\winterssh\settings.json`:

```json
{ "ShowCardOnLogout": true, "ConnectTimeoutSeconds": 4, "RetryDelaySeconds": 3 }
```

To resume another tool, add `mytool() { _winterssh_run mytool "$@"; }` to `~/.winterssh.sh` on the server
(it resumes with `-c`).

## Notes

- The card looks up the folder with a non-interactive login, so that part needs key-based auth. With a password,
  Enter still reconnects and restores everything.
- winterssh passes `-o SetEnv=…`, which overrides a `SetEnv` from your ssh config for that call.

## Uninstall

Run `ssh --uninstall` and delete `%LOCALAPPDATA%\winterssh`. On servers, remove the `# winterssh` lines from
`~/.bashrc`, then `~/.winterssh.sh` and `~/.cache/winterssh`.

## License

[MIT](LICENSE)
