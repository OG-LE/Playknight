<p align="center"><img src="pictures/launch-animation.gif" width="600" alt="Playknight's launch animation"></p>

# Playknight

All your PC games in one place: Steam, Epic, Xbox, Amazon and more. Playknight is an unofficial makeover of [Playnite](https://playnite.link), the free, open source game library.

- **Home**: carry on where you left off, or let it pick something to play
- **Tidy library**: one entry per game; repeats and add-ons are tucked away, never deleted
- **Free games**: finds games that are free to keep. Steam and Amazon Prime games are claimed for you once you sign in (new, and not yet proven on many giveaways). Epic and Xbox only let people claim, so their pages open for you
- **Storage**: see which games take up the most space

![Free games](pictures/free-games.png)

## Install (Windows 10 or 11)

1. [Download Playknight.zip](../../raw/main/download/Playknight.zip), right-click it and choose **Extract All**.
2. Double-click **Install Playknight** in the extracted folder. If you don't have Playnite yet, it gets that for you too (about 160 MB, from Playnite's own release page).
3. Open Playknight from your desktop. The first time, a short welcome lets you pick your game stores and sign in to them.

Already use Playnite? Exit it first: right-click its icon by the clock and choose Exit. Your library and settings stay, and a backup is made.

Windows may warn you because this is a homemade app without a paid signature. If you trust whoever sent it to you, choose **More info**, then **Run anyway**. All the code is here to read.

## Good to know

- You sign in to each store yourself. Playknight never asks for or sees your passwords.
- On its first start it hides repeats and add-ons in your library. The Aura Tidy menu brings them back.
- Auto-claim is on. Turn it off under Playknight > Free games. Stores may restrict automated claiming, so use it at your own choice.
- **To remove it:** exit Playknight, open `%LOCALAPPDATA%\Playknight` and run **Undo Playknight**. Plain Playnite stays, the way it was. You can remove that too in Windows Settings > Apps.

## Build it yourself

`build.ps1` builds everything with the compiler that comes with Windows and makes the zip. Playnite must be installed.

## Credits

Built on [Playnite](https://github.com/JosefNemec/Playnite) by Josef Nemec and contributors (MIT license). Not affiliated with or endorsed by Playnite or any store. Extra giveaways are found through [GamerPower](https://www.gamerpower.com). [free-games-claimer](https://github.com/vogler/free-games-claimer) by vogler was studied for how store pages work. The helmet was made in [Blender](https://www.blender.org).
