$ErrorActionPreference = 'Stop'
$roles = '白龙娘','工科龙娘','冬日龙娘','白大褂科研龙娘','黑龙娘','白金圣龙娘'
$places = '星轨天文台','日光车间','雪山小屋','潮汐实验室','绯月古堡','浮空云殿'
$lines = Join-Path $PSScriptRoot '语录.txt'
if (!(Test-Path -LiteralPath $lines)) {
    throw '请先按照 README 准备本地语录.txt、角色和四时目录。'
}
$quotes = @(Get-Content -LiteralPath $lines -Encoding UTF8 | Where-Object { $_.Contains('|') })
if ($quotes.Count -ne 6) {throw '语录.txt 需要六行，每行对应一套衣装。'}
for ($i = 0; $i -lt 6; $i++) {
    $parts = $quotes[$i].Split('|')
    if ($parts[0] -ne $roles[$i] -or $parts.Count -lt 3 -or ($parts -contains '')) {
        throw "请核对 $($roles[$i]) 的名称和顺序，并填写至少两条非空语录。"
    }
    $paths = @("角色/$($roles[$i]).png")
    foreach ($phase in '晨曦','白昼','暮色','夜晚') {
        $paths += "四时/$($places[$i])-$phase.png"
    }
    foreach ($item in $paths) {
        if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot $item) -PathType Leaf)) {
            throw "缺少文件 $item"
        }
    }
}
