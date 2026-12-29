# Claude의 미리보기용 로컬 서버. 그냥 플레이할 때는 index.html을 더블클릭하면 된다.
$root = (Resolve-Path "$PSScriptRoot\..").Path
$types = @{ '.html' = 'text/html; charset=utf-8'; '.js' = 'text/javascript; charset=utf-8'; '.css' = 'text/css; charset=utf-8'; '.wav' = 'audio/wav' }
$server = New-Object System.Net.HttpListener
$server.Prefixes.Add('http://localhost:8123/')
$server.Start()
Write-Host 'http://localhost:8123/Prototype/index.html'
while ($server.IsListening) {
  $context = $server.GetContext(); $response = $context.Response
  try {
    $file = [IO.Path]::GetFullPath((Join-Path $root ([Uri]::UnescapeDataString($context.Request.Url.AbsolutePath).TrimStart('/'))))
    $type = $types[[IO.Path]::GetExtension($file)]
    if ($type -and $file.StartsWith("$root\") -and [IO.File]::Exists($file)) {
      $bytes = [IO.File]::ReadAllBytes($file)
      $response.ContentType = $type; $response.Headers.Add('Cache-Control', 'no-store'); $response.ContentLength64 = $bytes.Length
      $response.OutputStream.Write($bytes, 0, $bytes.Length)
    } else { $response.StatusCode = 404 }
  } catch { } finally { try { $response.Close() } catch { } }
}
