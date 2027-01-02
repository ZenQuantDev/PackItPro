# Designs for v0.9.2

> Short designs of the four features of v0.9.2, written 02-Jan-2027 before building them. What can be used is in [GUIDE.md](GUIDE.md).

## Contrast themes and text size of Windows (4)

- **Contrast theme on:** both programs take the colors of Windows (background, text, highlight, link) in place of their own theme. The chosen theme comes back when it is turned off. No setting of ours.
- **Text size** (Windows Settings, Accessibility, 100 to 225 %): every text grows by it, and windows open wider, up to the edge of the screen. Icons and pictures keep their size. A change counts from the next start on.
- **How:** colors go through the same place as custom color files (`Shared/SystemLook.cs`). Text sizes are resources `Text9` to `Text44`, so no view has a fixed number.
- **Not chosen:** zooming the whole window. Menus and hints are windows of their own and would stay small.

## Export and import of settings (10)

- **Settings > Export Settings…** writes one `.json` file, **Import Settings…** reads it and applies it at once.
- **Never in the file:** the VirusTotal key, the trusted files, the recent packages and the projects opened before. The last one matters: a project that counts as known opens without showing its arguments first.
- The import ignores those four as well when somebody wrote them into the file, keeps numbers in their range, and keeps the output folder of this PC when the one in the file does not exist here.
- **Not chosen:** copying `settings.json` by hand. It contains the lists above.

## Limits per app (11)

- **App options** get **Only for**: any PC, x64 PCs, ARM64 PCs, and **Needs Windows 11**.
- In the package window an app that is not for this PC stays in the list, grey, with the reason, and cannot be ticked. A silent run leaves it out and says so in the log. It never counts as a failure, also not with "Must work".
- The processor is asked from Windows, because a package is an x64 program and would always see x64.

## App groups and a picture (9)

- **Group:** a name in the **App options**, with the groups used so far to click on. The package window shows the apps under the name of their group, those without one first. A box next to the name ticks the whole group.
- The order of installation does not change: it is the order of the list in PackItPro. Groups only change what is shown.
- **Picture:** chosen in **Package Window** (PNG, JPEG, WebP, BMP). It stands above the welcome text, at most 140 high. PackItPro draws it anew as a PNG of at most 1200 x 600, so no data of the camera (place, date) gets into the package.
- It travels inside the manifest of the package, which the integrity check already covers. A project keeps only the path to it, like for the installers.
- **Not chosen:** the picture in place of the small box next to the title. Most logos cannot be read at 40 x 40.
