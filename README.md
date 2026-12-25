# Halo Island

A compact Windows clock that expands into a media player, agent activity view and full-screen weather clock.

[**Download the Windows installer (v1.7.0)**](https://github.com/chanveer-singh/Halo-Island/releases/download/v1.7.0/Halo-Island-Setup-1.7.0.msi) · [All installers](https://github.com/chanveer-singh/Halo-Island/releases) · [Checksums](SHA256SUMS)

![Halo shows a running task, song progress and time](images/duet.png)

## Install

1. Use the installer link above or download the **.msi** from the [latest release](https://github.com/chanveer-singh/Halo-Island/releases/latest). The automatically generated source archives are for developers.
2. Quit an older running copy from the tray. Run the MSI and choose whether Halo should start at sign-in.
3. Open **Halo Island** from Start. Hover to expand and right-click for Settings.

Designed for Windows 10 build 17763 or newer and Windows 11 with .NET Framework 4.8. Tested on Windows 11. The installers are unsigned. Check the file against [SHA256SUMS](SHA256SUMS) before installation. The original installers are free to use and share unchanged.

## Multiple players and playlists in 1.7.0

Open **Player** from the expanded island. Drag the artwork sideways, scroll on it, use the arrows or choose a row. The row buttons play or pause individual sessions without changing the main selection. Windows decides which sessions and controls are available. Browsers may combine multiple tabs into one session. The wave shows combined output.

Select **+** under the cover to save the selected track. Choose Favorites or type a playlist name and click **Add track**. Halo stores title, artist and app locally in %LOCALAPPDATA%\HaloIsland\playlists.json. The Spotify and YouTube buttons send the title and artist to the selected search service only when clicked. Lists do not sync to streaming accounts or store audio.

![Three sample media sessions](images/player.png)
![Local playlist](images/Playlists.png)

## Live wallpaper and clock layout in 1.6.0

Choose **Settings → Screen saver → Clock size & position**. Drag the glass clock, then scroll or press **−** and **+** to resize. Choose **Save** or press Enter. Cancel or Escape restores the previous layout. **Reset** puts the clock near the bottom at 36% width. The clock, weather and music scale together. Regular preview and idle mode still wake on input.

![Clock layout editor](images/Layout.png)

The four panoramic landscapes use original AI-generated artwork. Halo animates clouds, lake highlights, moon phases and changing light over the artwork. All textures are bundled with the installer.

## Live sky

In **Settings → Screen saver**, enter a city and click **Apply**. Open **Background & colors → Live**, then choose Hills, Lake, City or Dunes. Preview the result immediately. Dawn, Sunset, Wind and Midnight are fixed alternatives. The weather card always shows the actual city reading, even in a manual scene.

![Dawn over the lake with sample weather and music](images/Dawn.png)

![Moonlit dunes with sample playback](images/Midnight.png)

The sky checks [Open-Meteo](https://open-meteo.com/en/docs) every 15 minutes while the screen saver runs. Rain, snow, clouds and drifting fog respond to the readings. Wind speed, gusts and direction affect motion. **Smart haze** uses a small local nearest-neighbour model with hand-authored examples to estimate visual haze from visibility, humidity, temperature and wind. It makes no forecasts.

With motion enabled, Live mode recalculates approximate sun and moon positions every second and updates lunar phase every minute using UTC and the selected coordinates using [low-precision orbital calculations](https://stjarnhimlen.se/comp/ppcomp.html). The illustration compresses the path to fit the screen. Without city coordinates, the sky approximates daylight from the PC time zone. Weather effects expire after one hour without fresh data.

## Bluetooth and updates

![Sample Bluetooth connection banner](images/connected.png)

Open **Devices** on the expanded island. Halo lists paired Bluetooth and Bluetooth LE devices. When a device connects while the island is idle, its name and an illustrated icon appear for five seconds. Click the banner to open the device panel. Icons are inferred from the device name and available Windows device class. Pairing and output selection open Windows settings. The radio switch depends on Windows permissions.

![Bluetooth panel with sample accessories](images/bluetooth.png)

Halo checks paired devices locally every six seconds. Turn off **Show connection pop-ups** to limit checks to the open device panel. Halo does not upload accessory names.

Versions before 1.4.1 should upgrade manually. Under **Settings → Updates**, automatic updates are on by default for the standard per-user installation. Halo checks the latest stable GitHub release at startup and every 12 hours. It verifies the MSI against GitHub's SHA-256 digest and the embedded release key, then restarts to install when the island is idle. The manual check lets you choose when to restart. GitHub receives standard web request information.

The detached **.msi.sig** authenticates updates to Halo. Windows still displays **Unknown publisher** for this build. No local certificate installation is required.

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
.\Test-Release.ps1 -Installer .\release\Halo-Island-Setup-1.7.0.msi
~~~

The public executable and MSI appear under **release**. Run the executable with **--test** from a separate writable folder to generate checks.txt and preview images. Approval tests exercise a temporary dummy window. A shortcut check can report false while another copy is running.

## Signing a release

For Windows publisher signing, pass `-SigningThumbprint` to MakeInstaller.ps1 with the thumbprint of a trusted code-signing certificate in the current user's Personal store. The build signs and timestamps Halo.exe before packaging and the MSI afterward. Without the parameter, the build skips Authenticode.

On the maintainer's signing PC, run the following after the final MSI is built.

~~~powershell
.\Sign-Update.ps1 -Installer .\release\Halo-Island-Setup-1.7.0.msi
.\Test-Update.ps1 -Installer .\release\Halo-Island-Setup-1.7.0.msi
~~~

Publish the MSI and matching .msi.sig together under a stable vX.Y.Z tag. The signature covers the exact filename, a line feed and the MSI bytes. The private update key stays in the maintainer's Windows user key container. Losing it requires a manually installed release with a replacement verification key. Forks should configure their own repository and key before distribution.

## Releases

The [archive inventory](ARCHIVE.md) explains which historical tags have source snapshots. Report reproducible issues with the Windows version, Halo version, steps and redacted diagnostics. Avoid uploading notifications, agent logs or personal settings.
