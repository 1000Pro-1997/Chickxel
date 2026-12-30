$ErrorActionPreference = 'Stop'
$command = @($args)
if ($command.Count -gt 1 -and $command[0] -eq '-Action') {
    $command = @($command | Select-Object -Skip 1)
}
if ($command.Count -eq 0) { $command = @('tui') }
$Action = $command[0]
$root = $PSScriptRoot
$project = Join-Path $root 'src\Chickxel.App\Chickxel.App.csproj'
$exe = Join-Path $root 'src\Chickxel.App\bin\Debug\net10.0\Chickxel.App.exe'
$cli = Join-Path (Split-Path -Parent $exe) 'Chickxel.App.dll'

if ($Action -in 'tui', 'export', 'pixelate', 'tools', 'call', 'batch', 'view', 'new', 'vfx-list', 'help', '--help', '-h', '--version') {
    $buildOutput = & dotnet build $project -c Debug --nologo -v q
    if ($LASTEXITCODE -ne 0) {
        $buildOutput | ForEach-Object { [Console]::Error.WriteLine($_) }
        exit $LASTEXITCODE
    }
    & dotnet $cli @command
    exit $LASTEXITCODE
}

if ($Action -notin 'start', 'restart', 'stop', 'close', 'status') {
    [Console]::Error.WriteLine('Usage: chickxel [tui | export | pixelate | tools | call | batch | view | new | vfx-list | start | restart | stop | close | status]')
    exit 2
}

function Get-DevProcesses {
    @(Get-Process -Name 'Chickxel.App' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe })
}

function Stop-DevProcesses {
    foreach ($process in Get-DevProcesses) {
        if (-not $process.CloseMainWindow()) {
            throw "PID $($process.Id): cannot close the window; close it manually and retry."
        }
        if (-not $process.WaitForExit(10000)) {
            throw "PID $($process.Id): still running (possibly waiting to save work); finish or cancel in the app and retry."
        }
        Write-Host "Stopped Chickxel PID $($process.Id)."
    }
}

try {
    switch ($Action) {
        'status' {
            $running = Get-DevProcesses
            if ($running.Count -eq 0) { Write-Host 'Local Debug Chickxel is not running.' }
            else { $running | ForEach-Object { Write-Host "Local Debug Chickxel PID $($_.Id) is running." } }
        }
        { $_ -in 'stop', 'close' } { Stop-DevProcesses }
        default {
            if ($Action -eq 'restart') { Stop-DevProcesses }
            elseif ((Get-DevProcesses).Count -gt 0) {
                Write-Host 'Local Debug Chickxel is already running. Use dev.bat restart to rebuild.'
                exit 0
            }

            & dotnet build $project -c Debug --nologo
            if ($LASTEXITCODE -ne 0) { throw 'Build failed; Chickxel was not started.' }
            $process = Start-Process -FilePath $exe -WorkingDirectory $root -PassThru
            if ($process.WaitForExit(1500)) { throw "Chickxel exited on startup (code $($process.ExitCode))." }
            Write-Host "Started local Debug Chickxel PID $($process.Id)."
        }
    }
} catch {
    Write-Error $_
    exit 1
}
