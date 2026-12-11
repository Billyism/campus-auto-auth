@echo off
rem Build with built-in .NET Framework csc (no SDK needed)
rem Kill running instance first (exe would be locked)
taskkill /im RuijieAuth.exe /f >nul 2>&1
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /win32icon:"%~dp0app.ico" /out:"%~dp0RuijieAuth.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "%~dp0RuijieAuth.cs"
if %errorlevel%==0 (echo BUILD OK: %~dp0RuijieAuth.exe) else (echo BUILD FAILED)