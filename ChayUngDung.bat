@echo off
chcp 65001 >nul
cd /d "%~dp0"

rem Lan dau (hoac sau khi xoa thu muc publish) se tu dong goi lai ung dung
if not exist "publish\ParkingApp\ParkingApp.exe" (
    echo Dang dong goi ung dung lan dau, vui long cho...
    dotnet publish src\Parking.WinForms -c Release -r win-x64 --self-contained -o publish\ParkingApp --nologo -v q
    if errorlevel 1 (
        echo Dong goi that bai. Kiem tra da cai .NET 8 SDK chua.
        pause
        exit /b 1
    )
)

start "" "publish\ParkingApp\ParkingApp.exe"
