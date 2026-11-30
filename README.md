# Universal Server Selector

![Universal Server Selector](assets/banner.png)

**Pick which server regions your games can put you in.** A free, open-source Windows server selector for games that don't let you choose a region yourself.

**Supported games:** Deadlock (more to come).

Deadlock has no region setting, so matchmaking sends you wherever your ping looks lowest. Universal Server Selector lets you choose, for example **Europe only** so you stop landing on Middle East servers.

> Formerly **Deadlock Server Selector**. Old links to this repository redirect here.

> Not affiliated with or endorsed by Valve. Deadlock and Steam are trademarks of Valve Corporation.

## Features

- **Every region, live.** The list comes straight from Steam, so new regions show up on their own, and it's grouped by continent.
- **Live pings.** Each region shows a colour-coded ping (green, yellow, red), closest first.
- **One switch per region.** Switch off what you don't want, click **Apply**, done.
- **Only affects Deadlock.** By default the blocks apply to `deadlock.exe` only (found automatically in your Steam libraries), so CS2 and other games keep every region. You can switch to blocking for all programs in **Settings**.
- **Presets.** The **More** panel has "play only in" presets for Europe, North America, South America, Asia, Oceania, Middle East and Africa, plus **Block Middle East** and **Allow all**.
- **Shows what's pending.** Cards you've changed are tagged **WILL BLOCK** / **WILL UNBLOCK** until you apply. Blocked regions show a red **BLOCKED** tag.
- **Dark, compact UI** with its own art-deco logo, a sidebar that starts as a slim icon strip and slides open (**Ctrl+B**), continent filters, search, an animated intro (click to skip; turned off when Windows animation effects are off), Settings and Credits pages.
- **Knows when Deadlock is running** and tells you to restart it after applying.
- **Safe to undo.** **Unblock all** removes every rule the app made. It never touches other firewall rules.

## Download

Get the latest version from the [**Releases**](https://github.com/SwiftCS/universal-server-selector/releases/latest) page:

- **`UniversalServerSelector-vX.Y.Z-win-x64.zip`** (recommended): works on any Windows 10/11 PC, nothing else to install.
- `UniversalServerSelector-vX.Y.Z-win-x64-lite.zip`: much smaller, needs the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).
- **Source code** (zip / tar.gz) is attached to every release too.

Unzip and run `UniversalServerSelector.exe`. The exe isn't code-signed yet, so if Windows SmartScreen appears, click **More info > Run anyway**.

**Updates:** the app checks for a new release when it starts. If there is one, a bar at the top offers **Update now** (downloads it, checks its SHA-256, swaps the exe and restarts) or **What's new**. You can turn this off or check by hand in **Settings**.

## How it works

Deadlock connects through Valve's **Steam Datagram Relay** network. Every region (Frankfurt, Dubai, Hong Kong, ...) has a set of relay IPs, and Steam publishes the list for each game (`GetSDRConfig`, app id `1422450`).

The app downloads that list, pings every region, and adds an **outbound Windows Firewall block rule** for each region you switch off. In **Deadlock only** mode each rule is limited to `deadlock.exe`. When Deadlock can't reach a region's relays it can't get a ping there, so matchmaking leaves that region out.

- It doesn't touch the game files, memory or Steam. It only adds firewall rules.
- All rules sit in one firewall group, **Universal Server Selector**, and the app only ever adds or removes rules in that group. Rules made by the older Deadlock Server Selector (group **Deadlock Server Selector**) are recognised too, and replaced the next time you click **Apply**.
- If Steam can't be reached, it uses the last server list it saved in `%LOCALAPPDATA%\UniversalServerSelector`.

## Using it

1. Run `UniversalServerSelector.exe` and accept the administrator prompt (firewall rules need it).
2. Open **More** and pick a preset (for example **Europe**), or switch regions off yourself.
3. Click **Apply**.
4. Restart Deadlock so it measures pings again, then queue.

Blocked regions show a red **BLOCKED** tag. In **All programs** mode their ping also changes to "no reply". In **Deadlock only** mode the app's own pings still get through, so you keep seeing the ping.

To go back to normal, open the app and click **Unblock all**.

### Good to know

- In **All programs** mode the rules block those relay IPs for every program, so other Valve games that use the same relays (for example CS2) can't use them either. **Deadlock only** mode (the default) avoids that.
- If Deadlock is installed somewhere unusual, use **Settings > Browse** to pick `deadlock.exe` (in `Deadlock\game\bin\win64`).
- Blocking your closest region raises your ping, and queues can take longer with fewer regions.
- Valve sometimes changes relay IPs. If a region says **IPS CHANGED**, click **Apply** to refresh the rules.
- You can't switch off every region; the app stops you, because Deadlock would find no server.

## Building

Needs Windows and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build -c Release
```

Single exe (needs the .NET 8 Desktop Runtime on the PC that runs it):

```powershell
dotnet publish src/UniversalServerSelector -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

Self-contained exe (bigger, runs without installing .NET):

```powershell
dotnet publish src/UniversalServerSelector -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish
```

## Making a release

Releases are built by GitHub Actions (`.github/workflows/release.yml`) when a version tag is pushed:

1. Bump `<Version>` in `src/UniversalServerSelector/UniversalServerSelector.csproj`.
2. Optionally write `release-notes/vX.Y.Z.md` (otherwise GitHub generates notes).
3. Commit, then tag and push:

```powershell
git tag v0.5.0
git push origin main v0.5.0
```

The workflow runs `scripts/package.ps1`, which builds both zips (each with `LICENSE.txt` and a quick-start `README.txt`), runs each exe's hidden `--selftest` (loads the window, theme and logo and reads the firewall rules without showing anything), and only then publishes the release. **Actions > Release > Run workflow** builds and tests without publishing. You can also run the script locally; the zips land in `dist/`.

The all-in-one build leaves out .NET's translated resource packs and the unused WinForms libraries (see `UniversalServerSelector.csproj`), which keeps the zip around 50 MB instead of 63 MB.

## Logo and icon

The logo is original vector art in `src/UniversalServerSelector/Logo.xaml`. After changing it, regenerate the app icon and README images:

```powershell
dotnet run --project tools/IconExport -- .
```

## Project layout

- `src/UniversalServerSelector/Core/SdrConfigClient.cs` downloads and caches the relay list.
- `src/UniversalServerSelector/Core/RegionCatalog.cs` groups regions by continent.
- `src/UniversalServerSelector/Core/Pinger.cs` pings each region.
- `src/UniversalServerSelector/Core/FirewallManager.cs` adds and removes the firewall rules.
- `src/UniversalServerSelector/Core/UpdateChecker.cs` checks GitHub for new releases and installs them.
- `src/UniversalServerSelector/Core/GameLocator.cs` finds `deadlock.exe` and checks whether the game is running.
- `src/UniversalServerSelector/AppSettings.cs` saves settings to `%LOCALAPPDATA%\UniversalServerSelector\settings.json`.
- `src/UniversalServerSelector/MainWindow.xaml` is the window (WPF), with the intro, sidebar, pages and presets; `Theme.xaml` holds the dark theme.
- `src/UniversalServerSelector/PopItem.cs` is one region card's state.

## Credits

- **Created by** [SwiftCS](https://github.com/SwiftCS)
- **Built with AI:** made with the help of [Claude](https://claude.com/claude-code) by Anthropic
- **Server data:** Valve's Steam Datagram Relay network

## License

[MIT](LICENSE). Free to use, change and share.
