Universal Server Selector v{VERSION}
===================================

Pick which server regions Deadlock can put you in (for example Europe only).
Free and open source: https://github.com/SwiftCS/universal-server-selector

HOW TO USE
1. Run UniversalServerSelector.exe and click Yes on the administrator prompt
   (it needs admin rights to add Windows Firewall rules).
2. Click More and pick a region (for example Europe), or switch regions off yourself.
3. Click Apply.
4. Restart Deadlock, then queue.

TO UNDO
Open the app and click "Unblock all". It only ever removes its own rules.

WINDOWS SMARTSCREEN
The exe isn't code-signed yet, so Windows may say "Windows protected your PC".
Click "More info", then "Run anyway".

WHICH ZIP DID I GET?
- win-x64.zip       Works on any Windows 10/11 PC. Nothing else to install.
- win-x64-lite.zip  Smaller, but needs the .NET 8 Desktop Runtime:
                    https://dotnet.microsoft.com/download/dotnet/8.0

GOOD TO KNOW
- By default the blocks only affect deadlock.exe, so other games keep every region.
  Change this in Settings.
- Blocking your closest region raises your ping, and queues can take longer.

Not affiliated with or endorsed by Valve. Deadlock and Steam are trademarks of
Valve Corporation. MIT License, see LICENSE.txt.
