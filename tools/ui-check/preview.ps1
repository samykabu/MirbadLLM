<#
.SYNOPSIS
  Builds the demo image from this checkout and starts it on 127.0.0.1:8090, in place of a running preview.
.DESCRIPTION
  The same steps as preview.sh, for PowerShell. The demo (deploy/Dockerfile, target "demo") is a master and two fake
  nodes in one container, no GPU. It runs in the Development environment with users whose password is public (signin.py): keep it on
  loopback.
.EXAMPLE
  tools/ui-check/preview.ps1
  tools/ui-check/preview.ps1 -Stop
  tools/ui-check/preview.ps1 -Port 8091 -Name mirbadllm-c-phase2
  tools/ui-check/preview.ps1 -States attention    # the states the calm fleet does not show (README.md here)
#>
param(
    [int]$Port = 8090,
    [string]$Name = 'mirbadllm-preview',
    [string]$Image = 'mirbadllm-demo:preview',
    [string]$States = $env:DEMO_STATES,
    [switch]$Stop
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path

function Stop-Preview {
    # Only containers of this product are stopped: anything else on the port is the user's and is left alone.
    foreach ($id in (docker ps -q --filter "publish=$Port")) {
        $held = (docker inspect -f '{{.Name}}' $id).TrimStart('/')
        if ($held -like 'mirbadllm-*') {
            Write-Host "==> stopping $held"
            docker stop $id | Out-Null
        } else {
            throw "Port $Port is held by the container '$held', which is not a MirbadLLM preview. Stop it or pass -Port."
        }
    }
    docker rm -f $Name 2>$null | Out-Null
    $global:LASTEXITCODE = 0
}

if ($Stop) { Stop-Preview; return }

# operate and updatefail show agents from another build than the master's, and a master compares builds only when it knows
# its commit; releases marks the release this build is. Those states' image is built with the commit. Without them it stays
# "unknown", so the agent bundles' build layers are reused.
$list = " $($States -replace ',', ' ') "
$revision = if (@('operate', 'releases', 'updatefail') | Where-Object { $list -like "* $_ *" }) { (git -C $root rev-parse --short=12 HEAD) } else { 'unknown' }
Write-Host "==> building $Image from $root"
docker build -f (Join-Path $root 'deploy/Dockerfile') --target demo --build-arg "SOURCE_REVISION=$revision" -t $Image $root
if ($LASTEXITCODE -ne 0) { throw 'The image did not build.' }
Stop-Preview
Write-Host "==> starting $Name on http://127.0.0.1:$Port"
$stateArgs = if ($States) { @('-e', "DEMO_STATES=$States") } else { @() }
docker run -d --rm --name $Name -p "127.0.0.1:${Port}:8080" @stateArgs $Image | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'The container did not start.' }

$deadline = (Get-Date).AddSeconds(630)
while ($true) {
    $state = docker inspect -f '{{.State.Health.Status}}' $Name 2>$null
    if ($LASTEXITCODE -ne 0) { $state = 'gone' }
    if ($state -eq 'healthy') { Write-Host "==> ready: http://127.0.0.1:$Port  (sample of the option C parts: /dev/kit)"; break }
    if ($state -in 'gone', 'unhealthy') { docker logs --tail 40 $Name; throw "The preview did not start (state: $state)." }
    if ((Get-Date) -gt $deadline) { docker logs --tail 40 $Name; throw 'Timed out waiting for the preview to be healthy.' }
    Start-Sleep -Seconds 2
}
