# Makes the tracks: powershell -ExecutionPolicy Bypass -File make.ps1 Indie
param([string[]]$Names = @('Sneak', 'Rush', 'Indie'))
$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $PSScriptRoot 'JazzMaker.cs')
$out = Join-Path $PSScriptRoot '..\..\4 Sound\Resources\Bgm'
# "Inside a fridge" sound: tame loud highs, darken, short box echo
$fridge = 'acrossover=split=650:order=4th[lo][hi];[hi]acompressor=threshold=-24dB:ratio=4:attack=6:release=160:knee=6:makeup=1.25[hc];[lo][hc]amix=inputs=2:normalize=0,equalizer=f=1500:t=o:w=1.4:g=-1.5,equalizer=f=90:t=o:w=1.5:g=-2.5,lowpass=f=3000:p=2:w=0.6,aecho=1:1:19|31|47:0.14|0.1|0.06'
foreach ($n in $Names) {
  $wav = Join-Path ([IO.Path]::GetTempPath()) "Bgm_${n}_JCY.wav"
  $ogg = Join-Path $out "Bgm_${n}_JCY.ogg"
  [JazzMaker]::$n($wav)
  if ($n -eq 'Indie') {
    # Play two rounds and keep the second, so the echo wraps around the loop point
    $len = ((Get-Item $wav).Length - 44) / 4
    & ffmpeg -y -loglevel error -stream_loop 1 -i $wav -filter_complex "[0]$fridge,atrim=start_sample=${len}:end_sample=$(2 * $len),asetpts=N/SR/TB,volume=0.6dB" -c:a libvorbis -q:a 7 $ogg
  } else {
    & ffmpeg -y -loglevel error -i $wav -c:a libvorbis -q:a 5 $ogg
  }
  if ($LASTEXITCODE) { throw 'ffmpeg failed' }
  Remove-Item $wav
}
