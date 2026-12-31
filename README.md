# WallShift

WallShift automatically changes your Windows desktop wallpaper on a schedule. Pick pictures from online sources, a folder on your computer, or a direct image URL, then choose how often Windows should use a new one.

## Features

- Change the wallpaper every few minutes or hours, daily, on selected weekdays, or monthly.
- Choose a screen size or let WallShift use the current screen size.
- Pick images from Wallhaven, Steam game screenshots, NASA, or Picsum.
- Use your own image folder or a direct HTTP/HTTPS image link.
- Choose a category and content rating for Wallhaven searches. A Wallhaven API key is required for its Safe + NSFW and NSFW only options.
- Keep the app running in the notification area and start it automatically when you sign in to Windows.

## Install and use

### For most users

1. [Download WallShift.exe](https://github.com/LordKriz/WallShift/raw/refs/heads/main/WallShift.exe). If the direct link does not start a download, open the [WallShift GitHub page](https://github.com/LordKriz/WallShift), click the green **Code** button, and choose **Download ZIP**.
2. If you downloaded the ZIP, open it and extract it (for example, right-click it and choose **Extract All**). If you downloaded the EXE directly, skip this step.
3. Double-click `WallShift.exe`. You do not need `WallShift.cs` to use the app.
4. Choose your schedule and picture source, then press **Install & start**.
5. WallShift copies itself into your local app data folder and starts the installed copy. Your downloaded images are saved under Pictures.
6. To open the window after installation, run `WallShift.exe` again or use the WallShift shortcut in the Start menu. Closing the window hides the app in the notification area; use its tray menu to open it or exit.

The repository currently has no GitHub Release. The ZIP download includes the app executable and source files; only `WallShift.exe` is needed to run the app. If a release is published later, download `WallShift.exe` from that release instead.

The first wallpaper change happens after installation when the settings are saved. Later changes follow the schedule. **Change now** runs the current saved settings immediately.

## Files and settings

WallShift stores its files in these locations for the current Windows user:

| What | Location |
| --- | --- |
| Installed application | `%LOCALAPPDATA%\WallShift\WallShift.exe` |
| Saved settings and last-change time | `%LOCALAPPDATA%\WallShift\settings.txt` |
| Downloaded wallpapers | `%USERPROFILE%\Pictures\WallShift\` |
| Start menu shortcut | `%APPDATA%\Microsoft\Windows\Start Menu\Programs\WallShift.url` |

WallShift keeps up to 30 of the images it downloads. Images selected from **My own folder** are used in place and are not copied into the WallShift pictures folder. Settings are stored as plain text in `settings.txt`; if you enter a Wallhaven API key, it is saved there too. Keep that file private.

WallShift registers itself to start at sign-in in the current user's Windows Run key (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`). It does not need administrator access.

## Uninstall

Open the installed app and press **Uninstall**. This removes the installed executable, settings file, Start menu shortcut, and sign-in entry. Downloaded pictures in `%USERPROFILE%\Pictures\WallShift\` are kept.

## Build from source

The project source is a single C# Windows Forms file. On Windows with the .NET Framework C# compiler available, run this from the project folder:

```powershell
csc /nologo /target:winexe /out:WallShift.exe /reference:System.Web.Extensions.dll WallShift.cs
```

Then run `WallShift.exe`. The application uses Windows Forms and Windows wallpaper APIs, so it is for Windows desktop use.

## Image sources

Online sources are accessed directly by the app: Wallhaven, Steam Store APIs, NASA's image library, and Picsum. Availability and image licensing are determined by those services. For Wallhaven's NSFW search options, use an API key from your Wallhaven account; those options are intended for adults and include an additional adult term filter.
