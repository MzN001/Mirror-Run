# Generates every voice line with Piper (free, open source, offline) into the game's Voice folder.
# Setup (once): put piper.exe and the two voice files in C:\Users\abdul\withu\Tools\piper  (see VOICE_HOWTO in chat)
$root  = $PSScriptRoot
$piper = Join-Path $root "Tools\piper\piper.exe"
$mina  = Join-Path $root "Tools\piper\en_US-amy-medium.onnx"
$eli   = Join-Path $root "Tools\piper\en_US-ryan-medium.onnx"
$out   = Join-Path $root "Assets\MirrorRun\Resources\Voice"
if (-not (Test-Path $piper)) { Write-Host "piper.exe not found in Tools\piper" -ForegroundColor Red; Read-Host "Press Enter"; exit }
Get-Content (Join-Path $root "VOICE_SCRIPT.txt") | ForEach-Object {
    if ($_ -match '^(\w+)\.wav\s+(MINA|ELI):\s+(.*)$') {
        $id = $Matches[1]; $model = if ($Matches[2] -eq "MINA") { $mina } else { $eli }
        $Matches[3] | & $piper -m $model -f (Join-Path $out "$id.wav") --length_scale 1.05 2>$null
        Write-Host "made $id.wav"
    }
}
Write-Host "Done! Tell Claude: rebuild" -ForegroundColor Green
Read-Host "Press Enter to close"
