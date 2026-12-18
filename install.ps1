# winterssh one-line installer:
#   irm https://raw.githubusercontent.com/define-struct-union/winterssh/main/install.ps1 | iex
# Downloads the source, builds it with the .NET 8 SDK, installs winterssh for your user and adds the ssh function
# to your PowerShell profile. Nothing needs admin rights. Running it again updates an existing install.

& {
    $ErrorActionPreference = 'Stop'
    $zipUrl = if ($env:WINTERSSH_ZIP_URL) { $env:WINTERSSH_ZIP_URL } else { 'https://github.com/define-struct-union/winterssh/archive/refs/heads/main.zip' }

    function Ask([string] $question) {
        # Read-Host fails in non-interactive shells; treat that as "no answer".
        try { return Read-Host $question } catch { return '' }
    }

    function Test-DotNet8Sdk {
        if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { return $false }
        return [bool] (dotnet --list-sdks 2>$null | Where-Object { $_ -match '^8\.' })
    }

    if (-not (Get-Command ssh.exe -ErrorAction SilentlyContinue)) {
        Write-Host 'The OpenSSH client (ssh.exe) was not found. Add it under Settings > System > Optional features, then run this again.' -ForegroundColor Yellow
        return
    }

    if (-not (Test-DotNet8Sdk)) {
        Write-Host 'winterssh is built from source and needs the .NET 8 SDK, which is not installed.' -ForegroundColor Yellow
        if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
            Write-Host 'Install it from https://dotnet.microsoft.com/download/dotnet/8.0, then run this again.'
            return
        }
        if ((Ask 'Install it now with winget (Microsoft.DotNet.SDK.8)? [y/N]') -notmatch '^\s*y') {
            Write-Host 'Cancelled. Install the .NET 8 SDK, then run this again.'
            return
        }
        winget install --id Microsoft.DotNet.SDK.8 --exact --source winget --accept-package-agreements --accept-source-agreements
        # winget changes PATH for new shells only; pick it up here too.
        $env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
        if (-not (Test-DotNet8Sdk)) {
            Write-Host 'The .NET 8 SDK is still not available. Open a new terminal and run this again.' -ForegroundColor Yellow
            return
        }
    }

    $work = Join-Path ([IO.Path]::GetTempPath()) ('winterssh-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
    New-Item -ItemType Directory -Path $work | Out-Null
    try {
        Write-Host 'Downloading winterssh...'
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        $zip = Join-Path $work 'source.zip'
        $progress = $ProgressPreference
        $ProgressPreference = 'SilentlyContinue' # the progress bar makes Invoke-WebRequest very slow in Windows PowerShell
        try { Invoke-WebRequest -Uri $zipUrl -OutFile $zip -UseBasicParsing } finally { $ProgressPreference = $progress }
        Expand-Archive -Path $zip -DestinationPath $work
        $project = Get-ChildItem -Path $work -Recurse -Filter 'WinterSsh.csproj' | Select-Object -First 1
        if (-not $project) { throw 'WinterSsh.csproj not found in the download.' }

        Write-Host 'Building...'
        $out = Join-Path $work 'publish'
        dotnet publish $project.FullName -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o $out -nologo -v q
        if ($LASTEXITCODE -ne 0) { throw "Build failed (dotnet exit code $LASTEXITCODE)." }

        & (Join-Path $out 'winterssh.exe') --install
        if ($LASTEXITCODE -ne 0) { throw "Installation failed (exit code $LASTEXITCODE)." }
    }
    catch {
        Write-Host "winterssh: $($_.Exception.Message)" -ForegroundColor Red
        return
    }
    finally {
        Remove-Item -Path $work -Recurse -Force -ErrorAction SilentlyContinue
    }

    $installed = Join-Path $env:LOCALAPPDATA 'winterssh\winterssh.exe'
    while ($true) {
        $server = (Ask 'Set up a server now (host name, Enter to finish)').Trim()
        if (-not $server) { break }
        & $installed --install-remote $server
    }
    Write-Host 'Done. Open a NEW terminal tab and use ssh as usual.' -ForegroundColor Green
}
