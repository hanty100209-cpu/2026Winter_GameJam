# Makes both tracks: powershell -ExecutionPolicy Bypass -File make.ps1
$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $PSScriptRoot 'JazzMaker.cs')
$out = Join-Path $PSScriptRoot '..\..\4 Sound\Resources\Bgm'
foreach ($n in 'Sneak','Rush') {
  $wav = Join-Path ([IO.Path]::GetTempPath()) "Bgm_${n}_JCY.wav"
  [JazzMaker]::$n($wav)
  & ffmpeg -y -loglevel error -i $wav -c:a libvorbis -q:a 5 (Join-Path $out "Bgm_${n}_JCY.ogg")
  if ($LASTEXITCODE) { throw 'ffmpeg failed' }
  Remove-Item $wav
}
