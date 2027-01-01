# 从仓库根目录执行。只使用本机 .NET 10、Godot 和仓库里已有的兵种包。
param([string]$GodotPath = $GODOT, [string]$Only = '')
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path "$PSScriptRoot/../..").Path
$work = "$project/shots/inspect/gp/art-work"
$bin = "$project/shots/inspect/gp/art-bin"
if (!$GodotPath) {throw '需要 -GodotPath'}
[void](New-Item -ItemType Directory -Path $work -Force)
dotnet build "$PSScriptRoot/art/GpArt.csproj" -c Release --nologo -v q -o $bin
if ($LASTEXITCODE) {throw 'GpArt build'}
foreach ($stage in 'plan','decode','paint','encode','pack') {
    if ($stage -in 'decode','encode') {
        & $GodotPath --headless --path $work --log-file "$work/$stage.log" --script "$PSScriptRoot/art/webp.gd" -- $project $work $stage $Only
    } else {
        dotnet "$bin/GpArt.dll" $project $work $stage $Only
    }
    if ($LASTEXITCODE) {throw $stage}
}
