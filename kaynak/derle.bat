@echo off
rem ------------------------------------------------------------------
rem  Kolay Tik - Windows uzerinde derleme (ek program gerekmez).
rem  Windows ile gelen .NET Framework 4 derleyicisini (csc.exe) kullanir.
rem  Sonuc: ..\KolayTik\KolayTik.exe
rem ------------------------------------------------------------------
setlocal
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo HATA: .NET Framework 4 derleyicisi bulunamadi.
    echo Windows Update ile .NET Framework 4.x kurulu oldugundan emin olun.
    pause
    exit /b 1
)

if not exist "..\KolayTik" mkdir "..\KolayTik"

"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 /platform:anycpu ^
  /out:"..\KolayTik\KolayTik.exe" /win32icon:KolayTik.ico ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  AppData.cs AssemblyInfo.cs HotkeyDialog.cs Hotkeys.cs Input.cs MainForm.cs NameDialog.cs Native.cs Player.cs Program.cs Recorder.cs

if errorlevel 1 (
    echo.
    echo HATA: Derleme basarisiz oldu. Yukaridaki mesajlara bakin.
    pause
    exit /b 1
)

echo.
echo Tamam: ..\KolayTik\KolayTik.exe olusturuldu.
pause
