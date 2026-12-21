# Halo Island

A compact Windows clock that expands into a media player, agent activity view and full-screen weather clock.

[**Download the Windows installer (v1.3.1)**](https://github.com/chanveer-singh/Halo-Island/releases/download/v1.3.1/Halo-Island-Setup-1.3.1.msi) · [All installers](https://github.com/chanveer-singh/Halo-Island/releases) · [Checksums](SHA256SUMS)

![Halo shows a running task, song progress and time](images/duet.png)

## Install

1. Use the installer link above or download the **.msi** from the [latest release](https://github.com/chanveer-singh/Halo-Island/releases/latest). The automatically generated source archives are for developers.
2. Quit an older running copy from the tray. Run the MSI and choose whether Halo should start at sign-in.
3. Open **Halo Island** from Start. Hover to expand and right-click for Settings.

Designed for Windows 10 build 17763 or newer and Windows 11 with .NET Framework 4.8. Tested on Windows 11. The installers are unsigned. Check the file against [SHA256SUMS](SHA256SUMS) before installation. The original installers are free to use and share unchanged.

## A day with Halo

![Idle date and clock](images/clock.png)

**Listen.** Start Spotify or another Windows media app. Click the thumbnail to open the player. Long titles scroll. The wave responds to the combined output level of the default playback device. Controls depend on the player. The optional five-band equalizer needs Equalizer APO and writes an adjustment file only when you click Apply. Choose Original and Apply to reset the adjustment.

**Work.** Enable agent detection in Settings, then use **Ctrl + Alt + H** to cycle through detected apps and jobs. A running process alone gives no progress measurement. For an explicit report from a task hook, use the included script.

~~~powershell
.\Report-Agent.ps1 -Name Builder -Status 'Running tests' -Percent 62 -SecondsLeft 82
~~~

Refresh reports within two minutes. Treat status files as unverified local text. Optional Codex activity reads local task event types and timestamps. Estimates use recent task durations and can be inaccurate. The companion appears during detected work and approvals.

**Step away.** Use **Settings → Screen saver → Background & colors** to choose a live sky, a manual scene or a still background. Set the delay from 1 to 120 minutes. Keyboard, touch or mouse input ends the full-screen view. Windows sleep and lock settings still apply.

![Full-screen weather clock with sample weather and track](images/saver.png)

![Scene and color controls](images/Appearance.png)

Screenshots use sample task, weather and playback data.

## Privacy and controls

- Fresh MSI installations start with agent monitoring, Codex activity, notifications, agent previews and approval detection off. Only add agent names you trust.
- Windows notification access depends on local permissions. Halo can fall back to visible banners. Enabling previews may display sensitive text.
- Optional approval detection uses Windows accessibility controls in visible agent windows. A click invokes a matching action in the original app after checking the request again. If the details or options look incomplete, open the agent. Some apps and terminal prompts have no accessible buttons.
- The audio meter reads levels without recording. For weather, entering a city sends its name and city-level coordinates to [Open-Meteo](https://open-meteo.com/). Clear the city and click Apply to disable lookups. Weather data is displayed with rounded temperatures and mapped condition names under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- Preferences and status files live in %LOCALAPPDATA%\HaloIsland. Quit via the tray and use Windows **Installed apps** to uninstall. Local preferences remain.

## Build and check

Run these commands from a Windows PowerShell terminal at the repository root. The build uses the Windows .NET Framework compiler, Windows Runtime metadata, MakeCab and Windows Installer. No package restore is needed.

~~~powershell
.\build.ps1 -PublicBuild
.\MakeInstaller.ps1
.\Test-Release.ps1 -Installer .\release\Halo-Island-Setup-1.3.1.msi
~~~

The public executable and MSI appear under **release**. Run the executable with **--test** from a separate writable folder to generate checks.txt and preview images. Approval tests exercise a temporary dummy window. A shortcut check can report false while another copy is running.

## Releases

The [archive inventory](ARCHIVE.md) explains which historical tags have source snapshots. Report reproducible issues with the Windows version, Halo version, steps and redacted diagnostics. Avoid uploading notifications, agent logs or personal settings.
