# Page Saver

Opens web pages on your Windows PC, follows the pagination by itself and saves every page.

One `PageSaver.exe`, nothing to install.

- Saves each page as HTML that opens offline, as PDF and as a picture
- Finds Next buttons, page numbers, Load more, endless scroll and drop-downs, or uses the button you point at
- **Every item's page:** opens each thing on the list and saves that too
- **Excel list:** names, links, prices and pictures in one file
- **Queue:** paste many addresses and it works through them all
- **What's new:** checks a site again by itself and saves only the new items
- **Search:** finds words in any page you've saved
- An API and MCP on your own PC, so other programs and AIs can look at a page, choose what to save, pause and carry on
- **Close to tray:** keeps saving, checking and answering after you close the window
- **Portable:** tick it, and everything is kept next to the exe, so it all goes along on a USB stick
- Updates itself

## Getting it

Download `PageSaver.exe` from the [newest release](https://github.com/MichaelGaga/PageSaver/releases/latest) and open it. It needs Windows 10 or 11, which already have the Microsoft Edge part it uses to show pages.

After that it updates itself. Press **Update** at the top right when there's a new version, or leave it in the tray, where it updates by itself.

## Making a new version

Raise the version in `src/App.cs` (both lines), write what's new in `src/release-notes.md` and push to `main`. GitHub tests it on Windows, builds it and releases it, and every Page Saver picks it up within about an hour. Branches called `try/...` are tested and never released.

## Building it yourself

Double-click `src/Build EXE.bat`. It uses the C# compiler that comes with Windows.

The checks are in `test`: `real.js` runs the real app against a made-up site, and the rest are run by `run.sh` and `node`.

## Parts by others

[Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/), and the fonts Inter and Barlow Condensed. Their licences are in `src/assets`.
