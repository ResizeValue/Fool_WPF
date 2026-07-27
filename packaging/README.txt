FOOL  -  version 2.0
=====================

A Durak card game. Single player against bots, or over the network.


RUNNING IT
----------
Unzip this folder anywhere you like and run Fool_WPF.exe.

Nothing needs installing. The .NET runtime is built into the executable, so
this works on a fresh Windows machine with nothing on it.

Put it somewhere you can write to - your Desktop, Documents, or a games
folder. Do NOT put it in "Program Files": the game saves settings, high
scores and save files next to the executable, and Windows blocks writes there
unless you run as administrator.

Windows may warn that the publisher is unknown, because the executable is not
code-signed. That is expected: More info -> Run anyway.


PLAYING OVER THE INTERNET
-------------------------
One player HOSTS, everyone else JOINS. Only the host needs to be reachable -
joining works fine from behind any router.

On the host machine:

  1. MULTIPLAYER -> HOST
  2. Wait a moment for the address to appear under "OVER THE INTERNET"
  3. Check the status line under it:

       green  - the router opened the port automatically, nothing to do
       red    - forward TCP 24700 to the LAN address shown, in your router
                settings, or switch UPnP on there

  4. Press COPY and send that address to the other players
  5. Choose deck size, seats and bot difficulty
  6. START MATCH once everyone is in - any empty seat is filled by a bot

On the joining machines:

  1. MULTIPLAYER -> JOIN
  2. Paste the address the host sent into "OR ENTER AN ADDRESS"
  3. CONNECT, then wait for the host to start

The first time you host, Windows Firewall will ask whether to allow Fool
through. You have to say yes, at least for private networks, or nobody can
connect to you.

On the same network you can skip all of this: press SCAN and the lobby will
show up by itself.

The host's public address usually changes when the router reconnects, so
re-copy it each session rather than saving it.


PLAYING
-------
  - Click a card to select it. Click again to deselect.
  - Several cards of the SAME RANK can be selected together for one attack.
  - Click the battle area to play them.
  - Defending: select a card, then click the attack it should beat. The
    attack glows green if your card beats it, red if it does not.
  - The button on the right is your other option - throw in, finish the
    attack, or take the table.
  - Menu, saving and settings are behind the MENU tab on the left edge.

Whoever is left holding cards when everyone else has run out is the fool.


WHAT IT KEEPS
-------------
  Settings.dat   options
  Records.dat    high scores
  Saves\         saved games

All next to the executable. Delete them to start fresh; copy them to carry
your scores to another machine.
