@echo off
rem Builds winterssh, installs it for your user and adds the ssh function to your PowerShell profile.
rem Run it again after code changes. Afterwards: set up each server once (asked below).
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul || (
    echo .NET SDK not found. Install the .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0
    pause & exit /b 1
)

echo Building winterssh...
dotnet publish "WinterSsh\WinterSsh.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o "%~dp0publish" -nologo -v q || (
    echo Build failed - see the errors above.
    pause & exit /b 1
)

"%~dp0publish\winterssh.exe" --install || (pause & exit /b 1)

:servers
echo.
set "HOST="
set /p "HOST=Set up a server now (e.g. myserver, Enter to finish): "
if "%HOST%"=="" goto done
"%~dp0publish\winterssh.exe" --install-remote %HOST%
goto servers

:done
echo.
echo Done. Open a NEW terminal tab to use it.
pause
