<#
.SYNOPSIS
Restores ONE restore point of a coai backup by hand (D16 of research/PLAN_data_folder_backup.md), without coai-mcp.

.DESCRIPTION
restore-by-hand.ps1 -BackupHome <folder with coai-backup.json> -Id <dated folder, like 2026-12-11T04-12-08Z> -To <new or empty folder>

Reads the manifest of that restore point and copies exactly the files it names, each from <home>/<in>/data/<path>, into a staging folder (beside a target that does not exist
yet, INSIDE one that exists and is empty, so the target itself is never renamed or removed), checks every SHA-256, unpacks coai.db.gz, and only then puts the files in the
target. Nothing else is copied, so a file that was deleted before that backup is not restored. It refuses what the manifest rules of D19 refuse: a path with .. or an absolute
path or a drive, one under keys/ or servers/ (in any letter case), an id that is not a dated folder's, a link or reparse point anywhere on the way to a source file, a target
that is a link, and a destination that is not below the staging folder. The staging folder has a name nobody chose and is made by this run or the run stops: a folder that was
already there is never taken for ours and never removed. The unpacked database may not grow past the size the manifest declares for it (a stream that expands further is
stopped). Progress goes to stderr about every 1000 files or every 10 seconds (COAI_RESTORE_PROGRESS_SECONDS changes the seconds), and while ONE big file is copied, hashed or
unpacked (4 MiB or more; COAI_RESTORE_HEARTBEAT_BYTES changes that) a line "still working on <file>" every 10 seconds, from chunks of a megabyte, so a database of many gigabytes
on a slow share is never a silent hang. It never writes into the data folder in use: a target that is it, inside it or around it (COAI_DATA_DIR and COAI_DATA_SIDE, else the
default folder; real paths compared) is refused before anything is made. After it: if coai-mcp is on the path the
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
[long]$heartbeatBytes = 4194304
if ($env:COAI_RESTORE_HEARTBEAT_BYTES -cmatch '^[0-9]{1,15}$') { $heartbeatBytes = [long]$env:COAI_RESTORE_HEARTBEAT_BYTES }
$beatWatch = [Diagnostics.Stopwatch]::StartNew()
$script:beatEnabled = $false
$script:beatFile = ''
$script:beatBegan = 0.0
$script:beatLast = 0.0
$script:count = 0
$script:total = 0

function Stop-Restore([string]$why) {
    [Console]::Error.WriteLine("restore-by-hand: $why")
    exit 74
}

# One file's work begins (a file under the bound says nothing between the lines of the whole restore) and, in every chunk of it, a line when the interval has passed.
function Start-Beat([string]$path, [long]$bytes) {
    $script:beatEnabled = $bytes -ge $heartbeatBytes
    $script:beatFile = $path
    $script:beatBegan = $beatWatch.Elapsed.TotalSeconds
    $script:beatLast = $script:beatBegan
}

function Step-Beat {
    if (-not $script:beatEnabled) { return }
    $now = $beatWatch.Elapsed.TotalSeconds
    if (($now - $script:beatLast) -ge $progressSeconds) {
        [Console]::Error.WriteLine("restore-by-hand: still working on $($script:beatFile) ($([int]($now - $script:beatBegan)) s; $($script:count) of $($script:total) files done)")
        $script:beatLast = $now
    }
}

# One buffer of a megabyte for the whole run: allocated once here, reused by every hash and every copy (a restore of thousands of files does not allocate one per file).
$script:chunk = New-Object byte[] 1048576

# The SHA-256 of a file, read in chunks of a megabyte so that a big one can say it is alive.
function Get-Sha([string]$file) {
    $hash = [Security.Cryptography.IncrementalHash]::CreateHash([Security.Cryptography.HashAlgorithmName]::SHA256)
    $stream = [IO.File]::OpenRead($file)
    try {
        while (($read = $stream.Read($script:chunk, 0, $script:chunk.Length)) -gt 0) { $hash.AppendData($script:chunk, 0, $read); Step-Beat }
        return [BitConverter]::ToString($hash.GetHashAndReset()).Replace('-', '').ToLowerInvariant()
    }
    finally { $stream.Dispose(); $hash.Dispose() }
}

function Copy-Chunked([string]$from, [string]$to) {
    $reader = [IO.File]::OpenRead($from)
    try {
        $writer = [IO.File]::Create($to)
        try {
            while (($read = $reader.Read($script:chunk, 0, $script:chunk.Length)) -gt 0) { $writer.Write($script:chunk, 0, $read); Step-Beat }
        }
        finally { $writer.Dispose() }
    }
    finally { $reader.Dispose() }
}

# The data folder in use, as coai-mcp names it: COAI_DATA_DIR (with COAI_DATA_SIDE under it), else the default folder of the user. Empty when none can be told.
function Get-LiveDataFolder {
    $named = "$($env:COAI_DATA_DIR)".Trim()
    if ($named -eq '') {
        $base = [Environment]::GetFolderPath('LocalApplicationData')
        if ($base -eq '') { return '' }
        return (Join-Path $base 'coai-mcp')
    }
    $side = "$($env:COAI_DATA_SIDE)".Trim()
    if ($side -ne '') { return (Join-Path $named $side) }
    return $named
}

# The real path of a folder that may not be there yet: every part that exists is looked at, and a link in any of them is followed; the names below the last existing part stay as spelled.
function Get-RealPath([string]$path) {
    $full = [IO.Path]::GetFullPath($path)
    $root = [IO.Path]::GetPathRoot($full)
    $current = $root
    foreach ($part in $full.Substring($root.Length).Split([char[]]@('\', '/'), [StringSplitOptions]::RemoveEmptyEntries)) {
        $current = Join-Path $current $part
        if (Test-Path -LiteralPath $current) {
            $item = Get-Item -LiteralPath $current -Force
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                $resolved = $item.ResolveLinkTarget($true)
                if ($null -ne $resolved) { $current = $resolved.FullName }
            }
        }
    }
    return $current.TrimEnd('\', '/')
}

# Whether two real paths are the same folder, one is inside the other, or one holds the other, by whole path parts (/data-backup is not inside /data).
function Test-Overlap([string]$first, [string]$second) {
    $comparison = if ($IsWindows -or $IsMacOS) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    $x = $first.TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    $y = $second.TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    return $x.StartsWith($y, $comparison) -or $y.StartsWith($x, $comparison)
}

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
        Step-Beat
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
# Before anything is made: a restore never writes into the data folder in use, into one inside it, or around it (the same rule as coai-mcp --backup-restore).
$live = Get-LiveDataFolder
if ($live -ne '') {
    try { $targetReal = Get-RealPath $target; $liveReal = Get-RealPath $live }
    catch { Stop-Restore "$target or the data folder in use ($live) could not be resolved to a real path, so it cannot be told whether they overlap. Nothing was changed." }
    if (Test-Overlap $targetReal $liveReal) {
        Stop-Restore "$target is the data folder in use ($live), is inside it, or holds it. A restore never writes into a data folder: restore into a new folder, then point coai at it with `"Change where your data lives...`". Nothing was changed."
    }
}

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
    $script:total = $entries.Count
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
        $storedSize = if (($null -ne $entry.size) -and ($entry.size -is [ValueType])) { [long]$entry.size } else { [long]0 }
        Start-Beat $path ([Math]::Max($storedSize, $plainSize))
        if ($null -eq $encoding) {
            Copy-Chunked $source $destination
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
        $script:beatEnabled = $false
        $count++
        $script:count = $count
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
