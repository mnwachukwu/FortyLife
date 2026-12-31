@echo off
rem Builds and starts Forty Life's dev containers, which copy in this folder's code each time they
rem start, and opens the site.
cd /d "%~dp0"
set ADDRESS=https://localhost:6210/

docker info >nul 2>&1
if errorlevel 1 (
  echo Docker is not running. Start Docker Desktop, wait until it says Engine running, then run this again.
  pause
  exit /b 1
)

call :password
echo Building and starting the dev containers. The first build takes several minutes.
docker compose -f compose.dev.yaml --env-file .env.dev up --build --detach --wait --wait-timeout 900
if errorlevel 1 (
  echo.
  echo The dev containers did not start. The lines above say why. They take the ports Forty Life uses
  echo when it runs from the code, so stop that first.
  pause
  exit /b 1
)

call :trust
start "" %ADDRESS%
echo.
echo The site is at https://localhost:6210, the API at https://localhost:6211, its mail at
echo http://localhost:6212, and its MySQL answers on
echo 127.0.0.1:6213 for MySQL Workbench, as fortylife, with the password in .env.dev. To see saved
echo changes, restart a container, in Docker Desktop or with docker restart - that re-copies the
echo source and restores, so it covers a package or project file too. Run this again only after
echo changing compose.dev.yaml: the image holds no source or packages, so --build alone changes
echo nothing and leaves the container running.
echo Docker Desktop shows them under fortylife-dev, and can stop them.
pause
exit /b 0

rem Asks Windows to trust the authority Caddy made for the dev addresses, the first time it meets it.
:trust
set CERT=%TEMP%\fortylife-dev-root.crt
docker compose -f compose.dev.yaml --env-file .env.dev cp fortylife-caddy-dev:/data/caddy/pki/authorities/local/root.crt "%CERT%" >nul 2>&1
if errorlevel 1 (
  echo Could not read the dev containers' certificate authority, so the browser warns about their addresses.
  exit /b 0
)
powershell -NoProfile -Command "$c = New-Object Security.Cryptography.X509Certificates.X509Certificate2 $env:CERT; if (Test-Path ('Cert:\CurrentUser\Root\' + $c.Thumbprint)) { exit 0 }; Write-Host 'Windows asks once whether to trust the Forty Life dev containers. Choose Yes, and the browser trusts their addresses.'; certutil -user -addstore Root $env:CERT | Out-Null; exit $LASTEXITCODE"
if errorlevel 1 echo The dev containers' certificate authority is not trusted, so the browser warns about their addresses.
del "%CERT%" >nul 2>&1
exit /b 0

rem Makes the dev database's password the first time, in .env.dev, apart from the release containers' .env.
:password
if exist .env.dev exit /b 0
powershell -NoProfile -Command "$b = New-Object byte[] 24; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); $p = [Convert]::ToBase64String($b) -replace '[+/=]', ''; [IO.File]::WriteAllText((Join-Path (Get-Location) '.env.dev'), ('FORTYLIFE_DEV_DB_PASSWORD=' + $p + [char]10))"
exit /b 0
