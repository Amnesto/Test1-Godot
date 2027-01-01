# PowerShell 7，默认只检查成品，-Write 重制。可指定另一份数据库与输出目录隔离核对。
param(
    [switch]$Write,
    [ValidateSet('all','fr','iq','guns','air')][string]$Group='all',
    [string]$Db,
    [string]$Out
)
$ErrorActionPreference='Stop'
$base=(Resolve-Path "$PSScriptRoot/../../..").Path
$source="$base/data/proc"
if(!$Db){$Db="$base/data/db/game.json"}
if(!$Out){$Out=$source}
if(!$("ExtraArt" -as [type])){
    $code=@("$base/sim/Io/Pak.cs","$base/sim/Io/MeshCodec.cs") + (Get-ChildItem "$PSScriptRoot/Extra*.cs").FullName
    Add-Type -Path $code
}
[ExtraArt]::Run($source,$Db,$Out,$Group,$Write.IsPresent)
