$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot 'check-assets.ps1')
Push-Location $PSScriptRoot
try {
  $fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
  & "$fx\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /out:DragonRoom.exe /r:System.Web.Extensions.dll "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" /r:System.Xaml.dll '源码\DragonRoom.cs' '源码\Winter.cs'
  if($LASTEXITCODE){throw 'Build failed'}
  & .\DragonRoom.exe --clock-test --images | Out-Null
  if($LASTEXITCODE){throw 'Wallpaper check failed'}
  $config=@{mcpServers=@{'dragon-room'=@{command=(Join-Path $PSScriptRoot 'DragonRoom.exe');args=@('--mcp')}}}
  [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'dragon-room\.mcp.json'),($config | ConvertTo-Json -Depth 6),[Text.UTF8Encoding]::new($false))
  Write-Output 'Dragon Room ready'
} finally { Pop-Location }
