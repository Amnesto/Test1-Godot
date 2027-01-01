# 从隔离的工程副本导出，原目录和共享资源只读。示例见 README。系统自带的 PowerShell 5.1 和 7 都能用。
param(
    [Parameter(Mandatory)][string]$Editor,
    [Parameter(Mandatory)][string]$Destination,
    [string]$OfflineSdk
)
$ErrorActionPreference = "Stop"
$src = Split-Path $PSScriptRoot
$Editor = (Resolve-Path -LiteralPath $Editor).Path
$previousPath = $env:PATH
$previousRoot = $env:DOTNET_ROOT
$out = [IO.Path]::GetFullPath($Destination)
if (Test-Path -LiteralPath $out) { throw "Use a new output folder: $out" }
$build = Join-Path $src ("export/build-" + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($build) | Out-Null
[IO.Directory]::CreateDirectory($out) | Out-Null
foreach ($item in "Game.csproj","project.godot","export_presets.cfg","scenes","shaders","src") {
    Copy-Item -LiteralPath (Join-Path $src $item) -Destination $build -Recurse
}
foreach ($f in Get-ChildItem -LiteralPath "$src/sim" -File -Recurse) {
    if ($f.Extension -notin '.cs','.csproj' -or $f.FullName -match '[\\/](obj|bin)[\\/]') { continue }
    $dest = Join-Path $build $f.FullName.Substring($src.Length + 1)
    [IO.Directory]::CreateDirectory((Split-Path $dest)) | Out-Null
    Copy-Item -LiteralPath $f.FullName -Destination $dest
}
# 除入口脚本以外的 C# 文件只需由 MSBuild 编译。
foreach ($sub in @("$build/sim") + (Get-ChildItem -Directory "$build/src").FullName) {
    [IO.File]::WriteAllText("$sub/.gdignore","")
}
if ($OfflineSdk) {
    # 用已安装的 Windows .NET SDK 和缓存编译，不访问包源。
    $dotnet = Join-Path $OfflineSdk 'dotnet.exe'
    $version = (& $dotnet --list-runtimes | Where-Object { $_ -match '^Microsoft.NETCore.App 10[.]0[.]\d+ ' } | Select-Object -Last 1).Split(' ')[1]
    $shared = "$OfflineSdk/shared/Microsoft.NETCore.App/$version"
    if (!(Test-Path "$shared/coreclr.dll")) { throw 'Missing .NET 10 runtime' }
    [IO.File]::WriteAllText("$build/NuGet.Config",'<configuration><packageSources><clear /></packageSources></configuration>')
}
Push-Location $build
try {
    if ($OfflineSdk) {
        $env:DOTNET_ROOT = $OfflineSdk
        $env:PATH = "$OfflineSdk;$previousPath"
        # 在命令行直接使用 Godot 的资源打包器和官方发行模板，不启动编辑器。
        $template = Join-Path (Split-Path $Editor) 'editor_data/export_templates/4.8.stable.mono/windows_release_x86_64.exe'
        Copy-Item -LiteralPath $template -Destination "$out/Warfront.exe"
        Copy-Item -LiteralPath "$PSScriptRoot/pack.gd" -Destination $build
        [IO.File]::WriteAllText("$build/empty.txt", "`n")
        & $Editor --headless --path $build --script pack.gd -- "$out/Warfront.pck"
        if ($LASTEXITCODE) { throw 'PCK export failed' }
        & $dotnet publish Game.csproj -c ExportRelease -r win-x64 --no-self-contained -p:UseAppHost=false -p:DebugType=None --nologo -v minimal -o "$out/data_Game_windows_x86_64"
        if ($LASTEXITCODE) { throw 'Publish failed' }
    } else {
        & $Editor --headless --path $build --export-release 'Windows Desktop' "$out/Warfront.exe"
        if ($LASTEXITCODE) { throw 'Godot export failed' }
    }
} finally {
    $env:PATH = $previousPath
    $env:DOTNET_ROOT = $previousRoot
    Pop-Location
}
$managed = (Get-ChildItem -LiteralPath $out -Recurse -File -Filter Game.dll | Select-Object -First 1).DirectoryName
if (!$managed) { throw 'Game.dll missing' }
if ($OfflineSdk) {
    # 合并当前 SDK 的本地运行时清单，发布包无需另装共享框架。
    # 用 PSCustomObject 增删属性，5.1 的 ConvertFrom-Json 给不出字典。
    $cfg = Get-Content -Raw -Encoding UTF8 -LiteralPath "$managed/Game.runtimeconfig.json" | ConvertFrom-Json
    $cfg.runtimeOptions.PSObject.Properties.Remove("framework")
    $cfg.runtimeOptions.PSObject.Properties.Remove("rollForward")
    $cfg.runtimeOptions | Add-Member -Force -NotePropertyName includedFrameworks -NotePropertyValue @([pscustomobject]@{ name = 'Microsoft.NETCore.App'; version = $version })
    [IO.File]::WriteAllText("$managed/Game.runtimeconfig.json", ($cfg | ConvertTo-Json -Depth 16))
    $deps = Get-Content -Raw -Encoding UTF8 -LiteralPath "$managed/Game.deps.json" | ConvertFrom-Json
    $runtime = Get-Content -Raw -Encoding UTF8 -LiteralPath "$shared/Microsoft.NETCore.App.deps.json" | ConvertFrom-Json
    $id = $deps.runtimeTarget.name
    if ($id -ne $runtime.runtimeTarget.name) { throw "Runtime mismatch: $id" }
    foreach ($entry in $runtime.targets.$id.PSObject.Properties) {
        $key = $entry.Name
        $deps.targets.$id | Add-Member -Force -NotePropertyName $key -NotePropertyValue $entry.Value
        $deps.libraries | Add-Member -Force -NotePropertyName $key -NotePropertyValue $runtime.libraries.$key
    }
    [IO.File]::WriteAllText("$managed/Game.deps.json", ($deps | ConvertTo-Json -Depth 20))
    foreach ($f in Get-ChildItem -LiteralPath $shared -File -Filter '*.dll') { Copy-Item -LiteralPath $f.FullName -Destination $managed }
    Copy-Item -LiteralPath "$OfflineSdk/host/fxr/$version/hostfxr.dll" -Destination $managed
    foreach ($f in 'LICENSE.txt','ThirdPartyNotices.txt') { Copy-Item -LiteralPath "$OfflineSdk/$f" -Destination $managed }
}
[IO.Directory]::CreateDirectory("$out/data") | Out-Null
foreach ($name in 'anim','db','land','lang','proc','tex','units','fine') {
    Copy-Item -LiteralPath "$src/data/$name" -Destination "$out/data" -Recurse
}
[IO.Directory]::CreateDirectory("$out/phys") | Out-Null
Get-ChildItem -LiteralPath "$src/phys" -File -Filter '*.json' | Copy-Item -Destination "$out/phys"
Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter '*.txt' | Copy-Item -Destination $out
# 海战资料：只带正式要用的，烘焙的中间文件不带。缺一样就停下，免得发布版点开海战才报错
$sea = "$src/data/sea"
if ((Test-Path -LiteralPath $sea) -or (Test-Path -LiteralPath "$src/phys/sea")) {
    foreach ($f in 'data/sea/db.json','data/sea/maps.json','phys/sea/gun.json') {
        if (!(Test-Path -LiteralPath "$src/$f")) { throw "Missing naval data: $f" }
    }
    if (!(Get-ChildItem -LiteralPath "$sea/ship" -File -Filter '*.prc' -ErrorAction SilentlyContinue)) { throw 'Missing naval data: data/sea/ship/*.prc' }
    [IO.Directory]::CreateDirectory("$out/data/sea") | Out-Null
    [IO.Directory]::CreateDirectory("$out/phys/sea") | Out-Null
    Get-ChildItem -LiteralPath $sea -File -Filter '*.json' | Copy-Item -Destination "$out/data/sea"
    foreach ($name in 'ship','air','tex') {
        if (Test-Path -LiteralPath "$sea/$name") { Copy-Item -LiteralPath "$sea/$name" -Destination "$out/data/sea" -Recurse }
    }
    Get-ChildItem -LiteralPath "$src/phys/sea" -File -Filter '*.json' | Copy-Item -Destination "$out/phys/sea"
} else { Write-Warning 'No naval data (data/sea, phys/sea): this build cannot play naval battles.' }
if (!(Test-Path "$out/data/db/game.json") -or !(Test-Path "$out/phys/kinds.json")) { throw 'Missing battle data' }
Write-Output "$out/Warfront.exe"
