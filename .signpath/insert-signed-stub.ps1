# Called by "vpk pack --signTemplate" for every unsigned binary. Velopack generates the
# launcher stub while packing, so its SignPath-signed copy has to be inserted at this point.
# All other files are left unchanged.
param([Parameter(Mandatory)][string]$Path)

$ErrorActionPreference = 'Stop'
if ((Split-Path $Path -Leaf) -eq 'MonitorRotator_ExecutionStub.exe') {
    $signed = Join-Path (Split-Path $PSScriptRoot -Parent) 'signed-app\MonitorRotator_ExecutionStub.exe'
    Copy-Item -LiteralPath $signed -Destination $Path -Force
}
