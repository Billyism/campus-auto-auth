@echo off
rem Build with built-in .NET Framework csc (no SDK needed)
rem Step 1: kill running instance (exe would be locked)
rem Step 2: compile exe with icon
rem Step 3: inject Win32 version resource (company/copyright), csc alone cannot do this
taskkill /im RuijieAuth.exe /f >nul 2>&1
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /win32icon:"%~dp0app.ico" /out:"%~dp0RuijieAuth.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "%~dp0RuijieAuth.cs"
if not %errorlevel%==0 (echo BUILD FAILED & exit /b 1)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0add-versioninfo.ps1" -ExePath "%~dp0RuijieAuth.exe"
if not %errorlevel%==0 (echo VERSIONINFO FAILED & exit /b 1)
echo BUILD OK: %~dp0RuijieAuth.exe
