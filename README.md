# Worktree Art

Give each desktop a picture you can recognize at a glance. Open a terminal in a
Git worktree and run `worktree-art`. The picture scales with the pane and stays
still until you click it or press Space. In a narrow pane the repository and
branch wrap beneath the picture. Press H to toggle the keyboard hints, or
launch with `--no-hints` to hide them from the start. Press Q to return to the shell.

## Run from source

With Git and the .NET 10 SDK installed, run this from the repository root.

```sh
dotnet run
```

To make the command available from other worktrees, install the local package once.

```sh
dotnet pack -c Release
dotnet tool install --global WorktreeArt --version 0.1.0 --add-source ./bin/Release
```

The global tool directory must be on your PATH. Run the command from any directory
inside a checkout, or pass a worktree path explicitly.

```sh
worktree-art
worktree-art ../another-worktree
worktree-art --icon lighthouse
worktree-art --list
worktree-art --once
```

The repository name and Git's per-worktree directory name determine the default
silhouette and palette. Commits, branch switches, and the directory you launch
from inside the worktree all keep the same picture. Two worktrees can draw the
same combination. Use `--icon` in a desktop's launch command to pick a familiar
shape. The caption shows the repository and branch at launch, or the short
commit ID for a detached checkout.

Interactive mode uses a mouse-reporting terminal such as Windows Terminal. Space
also works in terminals that intercept clicks. On Unix the app uses `stty`.
Use `--once` for a plain-text snapshot. Redirected output also selects snapshot
mode. Set `NO_COLOR` for monochrome interactive art.

## License

MIT. See [LICENSE](LICENSE).
