@echo off
setlocal
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%i"
call "%vs%\Common7\Tools\VsDevCmd.bat" -arch=x64 || exit /b 1
set "flags=/nologo /std:c++17 /utf-8 /EHsc /O2 /MT /W3 user32.lib gdi32.lib gdiplus.lib shell32.lib shcore.lib"
powershell -NoProfile -ExecutionPolicy RemoteSigned -File vocabulary.ps1 || exit /b 1
cl %flags% test.cpp || exit /b 1
cl %flags% main.cpp comctl32.lib wtsapi32.lib /Fe:Corner.exe /link /SUBSYSTEM:WINDOWS /MANIFEST:EMBED /MANIFESTINPUT:Corner.manifest || exit /b 1
if not exist Fixture mkdir Fixture
cl %flags% lifecycle.cpp /Fe:Fixture\Aphae.exe || exit /b 1
