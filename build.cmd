@echo off
rem Bouwt TS Overlay met de C#-compiler die in Windows zit (.NET Framework 4).
rem Resultaat: dist\TS Overlay Setup <versie>.exe en dist\TS Overlay <versie>.zip
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set REFS=/r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll

if not exist build mkdir build
if not exist dist mkdir dist
if not exist build\icon.ico (
  "%CSC%" /nologo /target:exe /out:build\icon-maker.exe %REFS% src\TsOverlay.cs || exit /b 1
  build\icon-maker.exe --make-icon build\icon.ico || exit /b 1
  del build\icon-maker.exe
)
"%CSC%" /nologo /optimize /target:winexe /win32icon:build\icon.ico /win32manifest:src\app.manifest /out:"build\TS Overlay.exe" %REFS% src\TsOverlay.cs || exit /b 1

for /f "usebackq delims=" %%v in (`powershell -NoProfile -Command "$v = (Get-Item 'build\TS Overlay.exe').VersionInfo; '{0}.{1}.{2}' -f $v.FileMajorPart, $v.FileMinorPart, $v.FileBuildPart"`) do set VER=%%v

copy /y "build\TS Overlay.exe" "dist\TS Overlay Setup %VER%.exe" >nul || exit /b 1
powershell -NoProfile -Command "Compress-Archive -Force -Path 'dist\TS Overlay Setup %VER%.exe','CHANGELOG.txt' -DestinationPath 'dist\TS Overlay %VER%.zip'" || exit /b 1
echo Klaar: dist\TS Overlay Setup %VER%.exe
