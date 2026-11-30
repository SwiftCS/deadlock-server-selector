Universal Server Selector v{VERSION}
===================================

A server selector for games that don't have a region select.
Choose which server regions the game can put you in (for example Europe only).
Supported games: Deadlock, Counter-Strike 2, Overwatch (new).
Free and open source: https://github.com/SwiftCS/universal-server-selector

HOW TO USE
1. Run UniversalServerSelector.exe and click Yes on the administrator prompt
   (it needs admin rights to add Windows Firewall rules).
2. Pick your game with the tabs at the top of the Servers page.
3. Click More and pick a region (for example Europe), or switch regions off yourself.
4. Click Apply.
5. Restart the game, then queue.

TO UNDO
Pick the game and click "Unblock all". It only ever removes its own rules.

WINDOWS SMARTSCREEN
The exe isn't code-signed yet, so Windows may say "Windows protected your PC".
Click "More info", then "Run anyway".

WHICH ZIP DID I GET?
- win-x64.zip       Works on any Windows 10/11 PC. Nothing else to install.
- win-x64-lite.zip  Smaller, but needs the .NET 8 Desktop Runtime:
                    https://dotnet.microsoft.com/download/dotnet/8.0

GOOD TO KNOW
- By default each game's blocks only affect that game's exe, so your other games
  and apps keep every region. Change this per game in Settings.
- Blocking your closest region raises your ping, and queues can take longer.

Not affiliated with or endorsed by Valve or Blizzard. Deadlock, Counter-Strike and
Steam are trademarks of Valve Corporation. Overwatch is a trademark of Blizzard
Entertainment. MIT License, see LICENSE.txt.
