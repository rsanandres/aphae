# Windows corner

The target is 64-bit Windows 10 version 1703 or later. Run these commands in
this directory on Windows with Visual Studio's x64 C++ tools installed.

    build.cmd

This builds Corner.exe with the static runtime. PowerShell extracts the
ordered vocabulary from ../Questions.h. CI puts the test fixture in a fresh
Player directory and runs test.exe on an interactive Windows desktop.
The test moves the cursor and sends mouse and keyboard input. Run it only
in a disposable desktop session. Never ship the fixture.

Build the Mono player separately using Aphae > Build > Windows (x64).
Package on the machine holding that build, using the host from the same
revision. The player argument is the Aphae folder containing Aphae.exe and
Aphae_Data. From this directory run

    python3 package.py Corner.exe ../../../Builds/staging/windows/Aphae/ Corner.zip

Extract the whole folder and run Corner.exe. The host uses two inherited
anonymous pipes with the Mac corner packet format. Only the renderer joins
the kill-on-close job. Open episode runs the regular player independently.
The host keeps placement, Room.log and the optional typed-line test log
under %LOCALAPPDATA%\Aphae Corner. Test logging starts off every launch.
