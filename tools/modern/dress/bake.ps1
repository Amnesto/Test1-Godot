# 从固定的美术底稿重烘，避免重复加件。可在参数中只列要更新的模型键。
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
Push-Location $root
try {
    $work="$root/shots/inspect/uniform"
    $base="$work/original"
    $ref='522b01cd4e5f554f775aafda3554a9e855728e32'
    if (!(Test-Path "$base/$ref")) {
        [void][IO.Directory]::CreateDirectory($base)
        $files=git ls-tree -r --name-only $ref -- data/units data/fine | Where-Object {$_ -match '/(w[abdfiruw]|x[bcdfijru]|v[abrcn]|z[abrc]|u[abrc]|y[abrcpk])_.*\.u$'}
        if ($files.Count -ne 352) {throw "需要完整底稿 $ref"}
        git archive -0 --format=zip "--output=$work/source.zip" $ref -- @files
        if ($LASTEXITCODE) {throw 'git archive'}
        [IO.Compression.ZipFile]::ExtractToDirectory("$work/source.zip",$base,$true)
        [IO.File]::WriteAllText("$base/$ref",$ref)
    }
    dotnet build "$PSScriptRoot/Dress.csproj" -c Release --nologo -v q
    if ($LASTEXITCODE) { throw 'Dress build' }
    dotnet "$PSScriptRoot/bin/Release/net10.0/Dress.dll" "$base/data" @args
    if ($LASTEXITCODE) { throw 'Dress bake' }
} finally { Pop-Location }
