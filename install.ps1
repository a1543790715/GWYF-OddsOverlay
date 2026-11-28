# ============================================================================
#  Gamble With Your Friends - 赌场胜率悬浮窗 安装 / 卸载
#  兼容 Windows PowerShell 5.1 与 PowerShell 7
#
#  用法：
#    install.ps1                  自动查找 Steam 游戏目录并安装
#    install.ps1 -GameDir "D:\..." 指定游戏目录
#    install.ps1 -Uninstall        卸载（移除 DLL 并清理两个清单）
#
#  它只做三件事：
#    1. 复制 mod\GwyfOddsOverlay.dll 到 <游戏>_Data\Managed\
#    2. 在 ScriptingAssemblies.json 里登记该程序集
#    3. 在 RuntimeInitializeOnLoads.json 里登记启动钩子
#  首次修改前会把原始清单备份到 <游戏>\GWYF-OddsMod-Backup\
# ============================================================================
[CmdletBinding()]
param(
    [string]$GameDir,
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
$pkgRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$dllName = 'GwyfOddsOverlay.dll'
$asmName = 'GwyfOddsOverlay'
$ns      = 'GwyfOdds'
$cls     = 'Bootstrap'
$exeName = 'Gamble With Your Friends.exe'
$dataDirName = 'Gamble With Your Friends_Data'

function Write-Info($m) { Write-Host $m -ForegroundColor Cyan }
function Write-Ok($m)   { Write-Host $m -ForegroundColor Green }
function Write-Warn2($m){ Write-Host $m -ForegroundColor Yellow }
function Write-Err($m)  { Write-Host $m -ForegroundColor Red }

function Read-Utf8($path) { [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8) }
function Write-Utf8NoBom($path, $text) {
    $enc = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($path, $text, $enc)
}

function Get-SteamLibraries {
    $libs = New-Object System.Collections.Generic.List[string]
    $steamPath = $null
    try {
        $steamPath = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -Name SteamPath -ErrorAction SilentlyContinue).SteamPath
    } catch { }
    if (-not $steamPath) {
        foreach ($p in @('C:\Program Files (x86)\Steam', 'C:\Program Files\Steam')) {
            if (Test-Path (Join-Path $p 'steamapps')) { $steamPath = $p; break }
        }
    }
    if ($steamPath) {
        $libs.Add($steamPath)
        $vdf = Join-Path $steamPath 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            foreach ($line in Get-Content $vdf) {
                if ($line -match '"path"\s+"([^"]+)"') {
                    $path = $Matches[1].Replace('\\', '\')
                    if ($libs -notcontains $path) { $libs.Add($path) }
                }
            }
        }
    }
    return $libs
}

function Find-GameDir {
    $self = Split-Path -Parent $pkgRoot
    if (Test-Path (Join-Path $self $exeName)) { return $self }

    foreach ($lib in Get-SteamLibraries) {
        $candidate = Join-Path $lib 'steamapps\common\Gamble With Your Friends'
        if (Test-Path (Join-Path $candidate $exeName)) { return $candidate }
    }

    foreach ($c in @(
        'D:\SteamLibrary\steamapps\common\Gamble With Your Friends',
        'E:\SteamLibrary\steamapps\common\Gamble With Your Friends',
        'C:\SteamLibrary\steamapps\common\Gamble With Your Friends',
        'C:\Program Files (x86)\Steam\steamapps\common\Gamble With Your Friends')) {
        if (Test-Path (Join-Path $c $exeName)) { return $c }
    }
    return $null
}

# ------------------------------------------------------------------ 定位游戏
if (-not $GameDir) { $GameDir = Find-GameDir }
if (-not $GameDir -or -not (Test-Path -LiteralPath $GameDir)) {
    Write-Warn2 '没有自动找到游戏目录。'
    $GameDir = Read-Host '请粘贴游戏安装目录（包含 Gamble With Your Friends.exe 的文件夹）'
}
$GameDir = $GameDir.Trim('"').Trim()
if (-not (Test-Path -LiteralPath (Join-Path $GameDir $exeName))) {
    Write-Err "这个目录里没有 $exeName : $GameDir"
    exit 1
}

$dataDir  = Join-Path $GameDir $dataDirName
$managed  = Join-Path $dataDir 'Managed'
$asmJson  = Join-Path $dataDir 'ScriptingAssemblies.json'
$initJson = Join-Path $dataDir 'RuntimeInitializeOnLoads.json'
$dllDst   = Join-Path $managed $dllName
$backup   = Join-Path $GameDir 'GWYF-OddsMod-Backup'

Write-Info "游戏目录: $GameDir"

if (Get-Process -Name 'Gamble With Your Friends' -ErrorAction SilentlyContinue) {
    Write-Err '游戏正在运行，请先完全退出游戏。'
    exit 1
}

# ------------------------------------------------------------------ 卸载
if ($Uninstall) {
    if (-not (Test-Path -LiteralPath $asmJson) -or -not (Test-Path -LiteralPath $initJson)) {
        Write-Err "找不到 Unity 清单文件: $dataDir"
        exit 1
    }

    # 从程序集清单移除（保持 names / types 一一对应）
    $asm = (Read-Utf8 $asmJson) | ConvertFrom-Json
    $names = New-Object System.Collections.Generic.List[string]
    $types = New-Object System.Collections.Generic.List[int]
    for ($i = 0; $i -lt $asm.names.Count; $i++) {
        if ([string]$asm.names[$i] -eq $dllName) { continue }
        $names.Add([string]$asm.names[$i])
        if ($i -lt $asm.types.Count) { $types.Add([int]$asm.types[$i]) }
    }
    $asm.names = $names.ToArray()
    $asm.types = $types.ToArray()
    Write-Utf8NoBom $asmJson ($asm | ConvertTo-Json -Depth 10 -Compress)

    # 从启动清单移除
    $init = (Read-Utf8 $initJson) | ConvertFrom-Json
    $roots = New-Object System.Collections.Generic.List[object]
    foreach ($r in $init.root) {
        if ($r.assemblyName -eq $asmName -and $r.methodName -eq 'Init') { continue }
        $roots.Add($r)
    }
    $init.root = $roots.ToArray()
    Write-Utf8NoBom $initJson ($init | ConvertTo-Json -Depth 10 -Compress)

    if (Test-Path -LiteralPath $dllDst) { Remove-Item -LiteralPath $dllDst -Force }

    Write-Ok '已卸载：DLL 已删除，两个清单里的条目已清理。'
    Write-Host "原始清单备份仍保留在: $backup"
    exit 0
}

# ------------------------------------------------------------------ 安装
if (-not (Test-Path -LiteralPath $asmJson) -or -not (Test-Path -LiteralPath $initJson)) {
    Write-Err "找不到 Unity 清单文件，可能不是受支持的游戏版本: $dataDir"
    exit 1
}

$dllSrc = Join-Path $pkgRoot "mod\$dllName"
if (-not (Test-Path -LiteralPath $dllSrc)) {
    Write-Err "安装包不完整，缺少 mod\$dllName"
    exit 1
}

New-Item -ItemType Directory -Force -Path $backup | Out-Null

# 只有在清单还“干净”时才备份，避免用已改过的文件覆盖原始备份
function Backup-IfClean($path) {
    $name = Split-Path -Leaf $path
    $dst = Join-Path $backup $name
    if (Test-Path -LiteralPath $dst) { return }
    $text = Read-Utf8 $path
    if ($text -notmatch [regex]::Escape($dllName)) {
        Copy-Item -LiteralPath $path -Destination $dst -Force
    }
}
Backup-IfClean $asmJson
Backup-IfClean $initJson

try {
    Copy-Item -LiteralPath $dllSrc -Destination $dllDst -Force
} catch {
    Write-Err "复制 DLL 失败（可能需要管理员权限）: $($_.Exception.Message)"
    Write-Warn2 '请右键 安装.bat -> 以管理员身份运行。'
    exit 1
}

# --- ScriptingAssemblies.json ---
$asm = (Read-Utf8 $asmJson) | ConvertFrom-Json
$names = New-Object System.Collections.Generic.List[string]
foreach ($n in $asm.names) { $names.Add([string]$n) }
$types = New-Object System.Collections.Generic.List[int]
foreach ($t in $asm.types) { $types.Add([int]$t) }
if (-not $names.Contains($dllName)) {
    $names.Add($dllName)
    $types.Add(16)
}
$asm.names = $names.ToArray()
$asm.types = $types.ToArray()
Write-Utf8NoBom $asmJson ($asm | ConvertTo-Json -Depth 10 -Compress)

# --- RuntimeInitializeOnLoads.json ---
$init = (Read-Utf8 $initJson) | ConvertFrom-Json
$roots = New-Object System.Collections.Generic.List[object]
foreach ($r in $init.root) { $roots.Add($r) }
$exists = $false
foreach ($r in $roots) {
    if ($r.assemblyName -eq $asmName -and $r.methodName -eq 'Init') { $exists = $true }
}
if (-not $exists) {
    $roots.Add([pscustomobject]@{
        assemblyName = $asmName
        nameSpace    = $ns
        className    = $cls
        methodName   = 'Init'
        loadTypes    = 1
        isUnityClass = $false
    })
}
$init.root = $roots.ToArray()
Write-Utf8NoBom $initJson ($init | ConvertTo-Json -Depth 10 -Compress)

# --- 校验 ---
$checkAsm  = (Read-Utf8 $asmJson) | ConvertFrom-Json
$checkInit = (Read-Utf8 $initJson) | ConvertFrom-Json
$okAsm = ($checkAsm.names -contains $dllName) -and ($checkAsm.names.Count -eq $checkAsm.types.Count)
$okInit = $false
foreach ($r in $checkInit.root) { if ($r.assemblyName -eq $asmName -and $r.methodName -eq 'Init') { $okInit = $true } }

if (-not ($okAsm -and $okInit)) {
    Write-Err '写入后校验失败，正在恢复备份...'
    foreach ($pair in @(@($asmJson, 'ScriptingAssemblies.json'), @($initJson, 'RuntimeInitializeOnLoads.json'))) {
        $bak = Join-Path $backup $pair[1]
        if (Test-Path -LiteralPath $bak) { Copy-Item -LiteralPath $bak -Destination $pair[0] -Force }
    }
    Write-Err '安装失败，已回滚。'
    exit 1
}

Write-Ok ''
Write-Ok '  安装完成!'
Write-Ok ''
Write-Host '  进游戏后:'
Write-Host '    F8   显示 / 隐藏悬浮窗'
Write-Host '    F9   设置 (透明度 / 字号 / 位置 / 识别距离)'
Write-Host '    F10  把场景里的游戏机信息写进日志 (排查用)'
Write-Host ''
Write-Host '  日志: ' -NoNewline; Write-Host (Join-Path $GameDir 'GwyfOddsOverlay.log')
Write-Host '  卸载: 双击 卸载.bat'
Write-Host ''
Write-Warn2 '  提示: 预测功能需要你是房主 (主机)。'
Write-Warn2 '  提示: 在 Steam 里“验证游戏文件完整性”会移除 mod，需要重新安装。'
