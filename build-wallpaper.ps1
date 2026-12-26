param([string]$Destination=(Join-Path $PSScriptRoot 'dist\dragon-room'))
$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot 'check-assets.ps1')
if(Test-Path $Destination){if(!(Test-Path (Join-Path $Destination '.dragon-room'))){throw 'Choose an empty destination for dragon-room.'}}
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
Set-Content -Path (Join-Path $Destination '.dragon-room') -Value 'Dragon Room' -Encoding ascii
foreach($name in '角色','四时'){
 $target=Join-Path $Destination $name
 New-Item -ItemType Directory -Path $target -Force | Out-Null
 Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $name) -Filter *.png -File | Copy-Item -Destination $target -Force
}
foreach($name in 'index.html','style.css','world.js','project.json'){
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot "wallpaper\$name") -Destination $Destination -Force
}
$lines=Get-Content -LiteralPath (Join-Path $PSScriptRoot '语录.txt') -Encoding UTF8
$data=@(foreach($line in $lines){if($line.Contains('|')){,($line.Split('|'))}})
if($data.Count -ne 6){throw 'Missing quotes'}
$js='const quotes='+ (ConvertTo-Json -InputObject $data -Depth 3 -Compress)+';'
[IO.File]::WriteAllText((Join-Path $Destination 'quotes.js'),$js,[Text.UTF8Encoding]::new($false))

Get-Item (Join-Path $Destination 'project.json') | Select-Object -ExpandProperty FullName
