<#
.SYNOPSIS
Restores ONE restore point of a coai backup by hand (D16 of todo/PLAN_data_folder_backup.md), without coai-mcp.

.DESCRIPTION
restore-by-hand.ps1 -BackupHome <folder with coai-backup.json> -Id <dated folder, like 2026-12-11T04-12-08Z> -To <new or empty folder>

Reads the manifest of that restore point and copies exactly the files it names, each from <home>/<in>/data/<path>, into a staging folder (beside a target that does not exist
yet, INSIDE one that exists and is empty, so the target itself is never renamed or removed), checks every SHA-256, unpacks coai.db.gz, and only then puts the files in the
target. Nothing else is copied, so a file that was deleted before that backup is not restored. It refuses what the manifest rules of D19 refuse: a path with .. or an absolute
path or a drive, one under keys/ or servers/ (in any letter case), an id that is not a dated folder's, a link or reparse point anywhere on the way to a source file, a target
that is a link, and a destination that is not below the staging folder. The staging folder has a name nobody chose and is made by this run or the run stops: a folder that was
already there is never taken for ours and never removed. The unpacked database may not grow past the size the manifest declares for it (a stream that expands further is
stopped). Progress goes to stderr about every 1000 files or every 10 seconds (COAI_RESTORE_PROGRESS_SECONDS changes the seconds). After it: if coai-mcp is on the path the
script brings the history up to date with "coai-mcp --backup-restore --repair-rounds <folder>" (rounds of the session files that the database snapshot did not hold);
otherwise it prints that line for you to run. Then point coai at the folder ("Change where your data lives..."), and press "Continue this series here".
#>
param(
    [Parameter(Mandatory = $true)][string]$BackupHome,
    [Parameter(Mandatory = $true)][string]$Id,
    [Parameter(Mandatory = $true)][string]$To
)
$ErrorActionPreference = 'Stop'
$datedFolder = '^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}-[0-9]{2}-[0-9]{2}Z$'
$sha256Text = '^[0-9a-f]{64}$'
$progressFiles = 1000
$progressSeconds = 10
if ($env:COAI_RESTORE_PROGRESS_SECONDS -cmatch '^[0-9]+$') { $progressSeconds = [int]$env:COAI_RESTORE_PROGRESS_SECONDS }

function Stop-Restore([string]$why) {
    [Console]::Error.WriteLine("restore-by-hand: $why")
    exit 74
}

function Get-Sha([string]$file) { (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant() }

function Test-Link([string]$path) {
    $item = Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
    return ($null -ne $item) -and (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0)
}

# Copies at most $limit + 1 bytes of $from to $to and says how many it wrote: a stream that expands past $limit is stopped at the first byte over, whatever it would have grown to.
function Copy-Within([IO.Stream]$from, [IO.Stream]$to, [long]$limit) {
    $buffer = New-Object byte[] 81920
    [long]$written = 0
    while (($read = $from.Read($buffer, 0, $buffer.Length)) -gt 0) {
        [long]$take = [Math]::Min([long]$read, $limit + 1 - $written)
        $to.Write($buffer, 0, [int]$take)
        $written += $take
        if ($written -gt $limit) { break }
    }
    return $written
}

if ($Id -cnotmatch $datedFolder) { Stop-Restore "'$Id' is not the name of a dated folder (like 2026-12-11T04-12-08Z)" }
if (-not (Test-Path -LiteralPath $BackupHome -PathType Container)) { Stop-Restore "$BackupHome is not a folder" }
$home_ = (Resolve-Path -LiteralPath $BackupHome).ProviderPath.TrimEnd('\', '/')
$marker = Join-Path $home_ 'coai-backup.json'
if (-not (Test-Path -LiteralPath $marker -PathType Leaf) -or (Test-Link $marker)) { Stop-Restore "$BackupHome is not a coai backup home (no coai-backup.json)" }
$folder = Join-Path $home_ $Id
if (-not (Test-Path -LiteralPath $folder -PathType Container) -or (Test-Link $folder)) { Stop-Restore "$Id is not a restore point folder of $BackupHome" }
foreach ($name in 'manifest.json', 'complete.json') {
    $file = Join-Path $folder $name
    if (-not (Test-Path -LiteralPath $file -PathType Leaf) -or (Test-Link $file)) { Stop-Restore "$Id has no $name, so it is not a complete restore point" }
}
$manifestText = [IO.File]::ReadAllText((Join-Path $folder 'manifest.json'), [Text.UTF8Encoding]::new($false))
$complete = [IO.File]::ReadAllText((Join-Path $folder 'complete.json'), [Text.UTF8Encoding]::new($false)) | ConvertFrom-Json
$manifestHash = [BitConverter]::ToString([Security.Cryptography.SHA256]::HashData([Text.UTF8Encoding]::new($false).GetBytes($manifestText))).Replace('-', '').ToLowerInvariant()
if ($complete.manifestSha256 -ne $manifestHash) { Stop-Restore "the manifest of $Id does not hash to what complete.json says" }
$manifest = $manifestText | ConvertFrom-Json
if ($manifest.id -ne $Id) { Stop-Restore 'the manifest is not the manifest of this restore point' }
$entries = @($manifest.files)

$target = [IO.Path]::GetFullPath($To)
if (Test-Link $target) { Stop-Restore "$target is a link; name the folder itself, not a link to it" }
$inside = Test-Path -LiteralPath $target
if ($inside) {
    if (-not (Test-Path -LiteralPath $target -PathType Container)) { Stop-Restore "$target is a file" }
    if (@(Get-ChildItem -LiteralPath $target -Force).Count -gt 0) { Stop-Restore "$target is not empty; restore into a new or empty folder" }
    $stageRoot = $target
}
else {
    $stageRoot = Split-Path -Parent $target
    if (-not (Test-Path -LiteralPath $stageRoot -PathType Container)) { Stop-Restore "the folder $stageRoot, beside the target, is not there" }
}

# The name is random and the folder is made WITHOUT -Force, which fails on a folder that is already there: only a folder this run made is ever removed ($created).
$stage = Join-Path $stageRoot (".coai-restore-hand." + [IO.Path]::GetRandomFileName().Replace('.', ''))
$created = $false
$done = $false
$moved = @()
try {
    try { New-Item -ItemType Directory -Path $stage -ErrorAction Stop | Out-Null; $created = $true }
    catch { Stop-Restore "cannot make a staging folder in $stageRoot; restore into an existing empty folder you can write to, or a new folder in a parent you can write to" }
    $stageFull = [IO.Path]::GetFullPath($stage).TrimEnd('\', '/')
    $count = 0
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $lastReport = 0.0
    foreach ($entry in $entries) {
        $path = [string]$entry.path
        if ($path -match '[\x00-\x1f\x7f]') { Stop-Restore 'refused: a path has a control character' }
        if ($path -match '(^|/)(\.{0,2})(/|$)') { Stop-Restore "refused: the path '$path' has an empty, . or .. part" }
        if ($path -match '[\\:]') { Stop-Restore "refused: the path '$path' has a backslash or a colon" }
        if ($path -imatch '^(keys|servers)(/|$)') { Stop-Restore "refused: the path '$path' is under keys/ or servers/, which a backup never holds" }
        $from = [string]$entry.in
        if ($from -cnotmatch $datedFolder) { Stop-Restore "refused: '$path' names a folder '$from' that is not a dated folder" }
        if ([string]$entry.sha256 -cnotmatch $sha256Text) { Stop-Restore "refused: '$path' has a hash that is not a SHA-256" }
        $encoding = $entry.encoding
        $stored = $path
        $plainSize = [long]0
        if ($null -ne $encoding) {
            if (($encoding -cne 'gzip') -or ($path -cne 'coai.db') -or ([string]$entry.plainSha256 -cnotmatch $sha256Text)) { Stop-Restore "refused: '$path' has an encoding this script does not accept" }
            if (($null -eq $entry.plainSize) -or ([long]$entry.plainSize -lt 0)) { Stop-Restore 'refused: coai.db has no plain size' }
            $plainSize = [long]$entry.plainSize
            $stored = "$path.gz"
        }

        $sourceDir = Join-Path (Join-Path $home_ $from) 'data'
        $source = Join-Path $sourceDir ($stored -replace '/', [IO.Path]::DirectorySeparatorChar)
        if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { Stop-Restore "the backup has no ${path}: $from/data/$stored is not there" }
        $walk = $source
        while ($walk.Length -gt $home_.Length) {
            if (Test-Link $walk) { Stop-Restore "refused: a link stands in the way of $path in the backup" }
            $walk = Split-Path -Parent $walk
        }

        $destination = Join-Path $stage ($path -replace '/', [IO.Path]::DirectorySeparatorChar)
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
        $full = [IO.Path]::GetFullPath($destination)
        if (-not $full.StartsWith($stageFull + [IO.Path]::DirectorySeparatorChar, [StringComparison]::Ordinal)) { Stop-Restore "refused: the destination of $path is not below the staging folder" }
        $walk = Split-Path -Parent $full
        while ($walk.Length -gt $stageFull.Length) {
            if (Test-Link $walk) { Stop-Restore "refused: a link stands in the way of the destination of $path" }
            $walk = Split-Path -Parent $walk
        }

        if (Test-Link $destination) { Stop-Restore "refused: the destination of $path is a link" }
        if ($null -eq $encoding) {
            Copy-Item -LiteralPath $source -Destination $destination
            if ((Get-Sha $destination) -ne [string]$entry.sha256) { Stop-Restore "$path in the backup is damaged: its hash is not the one that was stored" }
        }
        else {
            if ((Get-Sha $source) -ne [string]$entry.sha256) { Stop-Restore "$path in the backup is damaged: its hash is not the one that was stored" }
            $reader = [IO.File]::OpenRead($source)
            [long]$written = 0
            try {
                $zip = [IO.Compression.GZipStream]::new($reader, [IO.Compression.CompressionMode]::Decompress)
                $output = [IO.File]::Create($destination)
                try { $written = Copy-Within $zip $output $plainSize } finally { $output.Dispose(); $zip.Dispose() }
            }
            finally { $reader.Dispose() }
            if ($written -gt $plainSize) { Stop-Restore "$path in the backup unpacks to more than the $plainSize bytes its manifest declares; stopped" }
            if ($written -ne $plainSize) { Stop-Restore "$path in the backup does not unpack: it gives $written bytes, not the $plainSize declared" }
            if ((Get-Sha $destination) -ne [string]$entry.plainSha256) { Stop-Restore "$path in the backup is damaged: it unpacks to bytes that are not the ones that were packed" }
        }
        $count++
        if (($count % $progressFiles -eq 0) -or (($watch.Elapsed.TotalSeconds - $lastReport) -ge $progressSeconds)) {
            [Console]::Error.WriteLine("restore-by-hand: $count of $($entries.Count) files: $path")
            $lastReport = $watch.Elapsed.TotalSeconds
        }
    }

    if ($count -eq 0) { Stop-Restore 'the manifest names no file' }
    if ($inside) {
        foreach ($entry in @(Get-ChildItem -LiteralPath $stage -Force)) {
            Move-Item -LiteralPath $entry.FullName -Destination (Join-Path $target $entry.Name)
            $moved += $entry.Name
        }

        Remove-Item -LiteralPath $stage
    }
    else {
        Move-Item -LiteralPath $stage -Destination $target
    }

    $done = $true
    Write-Output "restored $count files of $Id into $target"
}
finally {
    if (-not $done -and $created) {
        foreach ($name in $moved) { Remove-Item -LiteralPath (Join-Path $target $name) -Recurse -Force -ErrorAction SilentlyContinue }
        if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    }
}

$coai = Get-Command coai-mcp -ErrorAction SilentlyContinue
if ($coai) {
    & $coai.Source --backup-restore --repair-rounds $target
    if ($LASTEXITCODE -ne 0) { Stop-Restore "the files are restored, but the history could not be brought up to date; run: coai-mcp --backup-restore --repair-rounds `"$target`"" }
}
else {
    Write-Output "Next, bring the history up to date (rounds the database snapshot did not hold): coai-mcp --backup-restore --repair-rounds `"$target`""
}
