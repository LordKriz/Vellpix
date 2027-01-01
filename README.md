# Vellpix

Vellpix automatically changes your Windows desktop wallpaper on a schedule. Pick pictures from online sources or folders on your computer, then choose how often Windows should use a new one.

## Features

- Change the wallpaper every few minutes or hours, daily, on selected weekdays, or monthly.
- See a live `HH:MM:SS` countdown to the next scheduled wallpaper change.
- Choose a screen size or let Vellpix use the current screen size.
- Choose where downloaded pictures are stored and set a maximum number to keep; older unstarred downloads are removed automatically.
- Browse downloaded pictures in the **Downloaded pictures** tab and star favorites so they stay saved outside the download limit.
- Pick images from Wallhaven, Steam game screenshots, NASA, Picsum, your own folder, or your saved pictures folder.
- Choose any combination of Wallhaven's Safe, Sketchy, and NSFW content ratings. A Wallhaven API key is required for options that include NSFW.
- Keep the app running in the notification area and start it automatically when you sign in to Windows.

## Install and use

### For most users

1. [Download Vellpix.exe](https://github.com/LordKriz/Vellpix/raw/refs/heads/main/Vellpix.exe). If the direct link does not start a download, open the [Vellpix GitHub page](https://github.com/LordKriz/Vellpix), click the green **Code** button, and choose **Download ZIP**.
2. If you downloaded the ZIP, open it and extract it (for example, right-click it and choose **Extract All**). If you downloaded the EXE directly, skip this step.
3. Double-click `Vellpix.exe`. You do not need `Vellpix.cs` to use the app.
4. Choose your schedule and picture source, then press **Install & start**.
5. Vellpix copies itself into your local app data folder and starts the installed copy. Your downloaded images are saved under Pictures.
6. To open the window after installation, run `Vellpix.exe` again or use the Vellpix shortcut in the Start menu. Closing the window hides the app in the notification area; use its tray menu to open it or exit.

The repository currently has no GitHub Release. The ZIP download includes the app executable and source files; only `Vellpix.exe` is needed to run the app. If a release is published later, download `Vellpix.exe` from that release instead.

The first wallpaper change happens after installation when the settings are saved. Later changes follow the schedule. **Change now** runs the current saved settings immediately.

When Vellpix starts, it checks the `Vellpix.exe` tracked on the repository's `main` branch. If that file is newer than the running copy, Vellpix asks whether to update. Choosing **Yes** replaces the executable and reopens the app; settings and downloaded pictures are kept. The check needs an internet connection. If GitHub cannot be reached, Vellpix starts normally.

## Files and settings

Vellpix stores its files in these locations for the current Windows user:

| What | Location |
| --- | --- |
| Installed application | `%LOCALAPPDATA%\Vellpix\Vellpix.exe` |
| Saved settings and last-change time | `%LOCALAPPDATA%\Vellpix\settings.txt` |
| Wallpaper backup for uninstall restore | `%LOCALAPPDATA%\Vellpix\original-wallpaper.*` and `original-wallpaper.txt` |
| Downloaded wallpapers | The folder selected in Vellpix (defaults to `%USERPROFILE%\Pictures\Vellpix\`) |
| Starred wallpapers | The folder selected in Vellpix (defaults to `%USERPROFILE%\Pictures\Vellpix\Favorites\`) |
| Start menu shortcut | `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Vellpix.url` |

Vellpix keeps the number of unstarred downloads set in the app and deletes the oldest ones when the limit is exceeded. Starred pictures are moved into the selected saved pictures folder and do not count toward that limit. Images selected from **My own folder** or **Favorites folder** are used in place. Settings are stored as plain text in `settings.txt`; if you enter a Wallhaven API key, it is saved there too. Keep that file private.

Vellpix registers itself to start at sign-in in the current user's Windows Run key (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`). It does not need administrator access.

## Uninstall

Open the installed app and press **Uninstall**. Vellpix asks whether to restore the wallpaper that was active before installation. Choosing **Yes** copies it into the selected download folder under a unique name, restores it, and uninstalls Vellpix; **No** uninstalls while leaving the current wallpaper in place; **Cancel** keeps Vellpix installed. The installed executable, settings file, wallpaper backup, Start menu shortcut, and sign-in entry are removed. Downloaded and starred pictures are kept in their selected folders.

## Build from source

<!-- Vellpix.exe is built from Vellpix.cs using the command below. -->

The project source is a single C# Windows Forms file. On Windows with the .NET Framework C# compiler available, run this from the project folder:

```powershell
csc /nologo /target:winexe /out:Vellpix.exe /win32icon:Vellpix.ico /reference:System.Web.Extensions.dll Vellpix.cs
```

Then run `Vellpix.exe`. The application uses Windows Forms and Windows wallpaper APIs, so it is for Windows desktop use.

## Image sources

Online sources are accessed directly by the app: Wallhaven, Steam Store APIs, NASA's image library, and Picsum. Availability and image licensing are determined by those services. For Wallhaven search options that include NSFW, use an API key from your Wallhaven account; those options include an additional adult term filter.
