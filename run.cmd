@echo off
rem Starts the API and the frontend, each in its own window, then opens the app.
rem Close those two windows (or press Ctrl+C in them) to stop the app.
setlocal
cd /d "%~dp0"

for %%T in (dotnet npm) do (
    where %%T >nul 2>nul || (
        echo %%T was not found. See "Run it" in README.md for what to install.
        pause
        exit /b 1
    )
)

for %%P in (5263 5173) do (
    netstat -ano | findstr /R /C:":%%P .*LISTENING" >nul && (
        echo Port %%P is already in use. Is the app already running? Close it and try again.
        pause
        exit /b 1
    )
)

if not exist "client\node_modules" (
    echo Installing frontend packages...
    pushd client
    call npm ci || (popd & echo Package install failed. & pause & exit /b 1)
    popd
)

rem --strictPort: the API only accepts requests from port 5173, so fail rather than move.
start "TalentMatch API" /D "%~dp0src\TalentMatch.Api" cmd /k dotnet run --launch-profile http
start "TalentMatch Frontend" /D "%~dp0client" cmd /k npm run dev -- --strictPort

echo Waiting for both servers to start...
curl -s -o nul --retry 60 --retry-delay 1 --retry-connrefused http://localhost:5263/ || goto :failed
curl -s -o nul --retry 60 --retry-delay 1 --retry-connrefused http://localhost:5173/ || goto :failed

start "" http://localhost:5173
echo The app is running at http://localhost:5173
exit /b 0

:failed
echo A server did not start. Check the "TalentMatch API" and "TalentMatch Frontend" windows for errors.
pause
exit /b 1
