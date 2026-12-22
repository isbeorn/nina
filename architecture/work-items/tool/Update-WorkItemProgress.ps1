# Checks every work item note and rebuilds the generated tables:
# the item table of each ledger, the progress table of the index, the
# table of items per roadmap entry and the progress section of the
# public page version-4-roadmap.md, which is built from the board.
#
#   pwsh architecture/work-items/tool/Update-WorkItemProgress.ps1
#   pwsh architecture/work-items/tool/Update-WorkItemProgress.ps1 -Check
#
# -Check writes nothing and fails when a table is out of date.
# The exit code is 1 when a rule is broken or, with -Check, a table is stale.
param([switch]$Check)

$root = Split-Path $PSScriptRoot -Parent
$vault = Split-Path $root -Parent
$enc = New-Object System.Text.UTF8Encoding($false)
$states = 'Open', 'Started', 'Done', 'Verified', 'Dropped'
$problems = @()

$entries = @()
$seenEntries = @{}
$boardPath = Join-Path $vault 'roadmap\00-Roadmap-Index.md'
if (Test-Path $boardPath) {
  Select-String -Path $boardPath -Pattern '^\| ([PV]\d+[a-z]?) \|' | ForEach-Object {
    $eid = $_.Matches[0].Groups[1].Value
    if ($seenEntries.ContainsKey($eid)) { $problems += "roadmap index: duplicate entry '$eid'" }
    else { $seenEntries[$eid] = $true; $entries += $eid }
  }
}
Get-ChildItem (Join-Path $vault 'roadmap') -Filter '*.md' | Sort-Object Name | ForEach-Object {
  if ($_.Name -eq '00-Roadmap-Index.md') { return }
  Select-String -Path $_.FullName -Pattern '^### ([PV]\d+[a-z]?):' | ForEach-Object {
    $eid = $_.Matches[0].Groups[1].Value
    if (-not $seenEntries.ContainsKey($eid)) { $seenEntries[$eid] = $true; $entries += $eid }
  }
}

function Get-Field([string]$text, [string]$name) {
  $m = [regex]::Match($text, "(?m)^- \*\*$name\*\*: (.*?)\s*$")
  if ($m.Success) { return $m.Groups[1].Value }
  return $null
}

function Get-Section([string]$text, [string]$heading) {
  $m = [regex]::Match($text, "(?ms)^## $([regex]::Escape($heading))\s*\n(.*?)(?=^## |\z)")
  if ($m.Success) { return $m.Groups[1].Value }
  return $null
}

$items = @()
$seenIds = @{}
foreach ($f in Get-ChildItem $root -Recurse -Filter '*.md' | Sort-Object FullName) {
  if ($f.DirectoryName -eq $root -or $f.BaseName -like '*-work-items') { continue }
  if ($f.BaseName -notmatch '^[a-z]+\d*-\d\d-') { $problems += "$($f.Name): unexpected file name in work-items ledger folder"; continue }
  $text = [IO.File]::ReadAllText($f.FullName) -replace "`r`n", "`n"
  $h1 = [regex]::Match($text, '(?m)^# ([A-Z]+\d*-\d\d): (.+)$')
  if (-not $h1.Success) { $problems += "$($f.Name): no heading of the form '# ID: title'"; continue }
  $id = $h1.Groups[1].Value
  if ($seenIds.ContainsKey($id)) { $problems += "${id}: duplicate work item ID in $($f.Name)" }
  $seenIds[$id] = $true
  if (-not $f.BaseName.StartsWith($id.ToLower() + '-')) { $problems += "$($f.Name): file name does not start with $($id.ToLower())" }

  $lead = ($text -split '(?m)^## ')[0]
  $entry = [regex]::Match($lead, 'Roadmap entry ([PV]\d+[a-z]?)').Groups[1].Value
  if ($entries -notcontains $entry) { $problems += "${id}: roadmap entry '$entry' does not exist" }

  $scope = Get-Section $text 'Scope'
  $checks = Get-Section $text 'Complete when'
  $not = Get-Section $text 'Does not count as complete'
  $record = Get-Section $text 'Record'
  if ($null -eq $scope -or $null -eq $checks -or $null -eq $not -or $null -eq $record) { $problems += "${id}: one of the 4 sections is missing"; continue }

  $checkCount = [regex]::Matches($checks, '(?m)^\d+\. \S').Count
  if ($checkCount -eq 0) { $problems += "${id}: no check under 'Complete when'" }
  if ([regex]::Matches($not, '(?m)^- \S').Count -eq 0) { $problems += "${id}: nothing under 'Does not count as complete'" }

  $status = Get-Field $record 'Status'
  $pr = Get-Field $record 'Pull request'
  $verified = Get-Field $record 'Verified on'
  $scan = Get-Field $record 'Shortcut scan'
  $note = Get-Field $record 'Note'
  if ($states -notcontains $status) { $problems += "${id}: status '$status' is not one of $($states -join ', ')" }
  foreach ($pair in @(@('Pull request', $pr), @('Verified on', $verified), @('Shortcut scan', $scan), @('Note', $note))) {
    if ([string]::IsNullOrWhiteSpace($pair[1])) { $problems += "${id}: record field '$($pair[0])' is missing or empty; write none" }
  }

  $evMatch = [regex]::Match($record, '(?ms)^Evidence per check:\s*\n(.*)\z')
  if (-not $evMatch.Success) { $problems += "${id}: 'Evidence per check:' block is missing in Record"; $evidence = @() }
  else { $evidence = @([regex]::Matches($evMatch.Groups[1].Value, '(?m)^(\d+)\. (.*?)\s*$') | ForEach-Object { $_.Groups[2].Value }) }
  if ($evidence.Count -ne $checkCount) { $problems += "${id}: $checkCount checks but $($evidence.Count) evidence lines" }
  $open = @($evidence | Where-Object { $_ -eq 'none' -or -not $_ }).Count

  if ($status -in 'Done', 'Verified' -and $pr -eq 'none') { $problems += "${id}: status $status needs a pull request" }
  if ($status -eq 'Verified') {
    $parsedDate = [datetime]::MinValue
    if ($verified -notmatch '^\d{4}-\d{2}-\d{2}$' -or -not [datetime]::TryParseExact($verified, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::None, [ref]$parsedDate)) {
      $problems += "${id}: Verified needs a valid YYYY-MM-DD date in 'Verified on'"
    }
    if ($scan -eq 'none') { $problems += "${id}: Verified needs the result of the shortcut scan" }
    if ($open -gt 0) { $problems += "${id}: Verified, but $open of $checkCount checks have no evidence" }
  } elseif (-not [string]::IsNullOrWhiteSpace($verified) -and $verified -ne 'none') { $problems += "${id}: 'Verified on' is set, but the status is $status" }
  if ($status -eq 'Dropped' -and $note -eq 'none') { $problems += "${id}: Dropped needs the reason in 'Note'" }

  $items += [pscustomobject]@{ Id = $id; Ledger = $id.Split('-')[0]; Title = $h1.Groups[2].Value; Note = $f.BaseName
    Entry = $entry; Status = $status; Verified = $verified; Checks = $checkCount; Open = $open }
}

foreach ($e in $entries) { if (-not ($items | Where-Object Entry -eq $e)) { $problems += "roadmap entry $e has no work item" } }

$stale = @()
function Set-Generated([string]$path, [string]$marker, [string[]]$lines) {
  $text = [IO.File]::ReadAllText($path)
  $pattern = "(?s)(<!-- ${marker}:start -->).*?(<!-- ${marker}:end -->)"
  if ($text -notmatch $pattern) { $script:problems += "$(Split-Path $path -Leaf): markers for '$marker' are missing"; return }
  $body = "`r`n" + ($lines -join "`r`n") + "`r`n"
  $new = [regex]::Replace($text, $pattern, { param($m) $m.Groups[1].Value + $body + $m.Groups[2].Value })
  if ($new -ne $text) {
    $script:stale += (Split-Path $path -Leaf)
    if (-not $Check) { [IO.File]::WriteAllText($path, $new, $enc) }
  }
}

function Format-Date([string]$value) { if ($value -eq 'none') { '' } else { $value } }

$ledgers = $items | Group-Object Ledger
foreach ($g in $ledgers) {
  $path = Join-Path $root "$($g.Name.ToLower())\$($g.Name.ToLower())-work-items.md"
  if (-not (Test-Path $path)) { $problems += "ledger note for $($g.Name) is missing"; continue }
  $lines = @('| Item | Work item | Entry | Status | Verified on |', '| --- | --- | --- | --- | --- |')
  foreach ($i in $g.Group | Sort-Object Id) { $lines += "| [$($i.Note)]($($i.Note).md) | $($i.Title) | $($i.Entry) | $($i.Status) | $(Format-Date $i.Verified) |" }
  Set-Generated $path 'items' $lines
}

$order = { param($n) $rank = @{ 'M' = 1; 'H' = 2; 'C' = 3 }[$n.Substring(0, 1)]; '{0}{1}' -f $rank, $n }
$lines = @('| Ledger | Items | Open | Started | Done | Verified | Dropped |', '| --- | ---: | ---: | ---: | ---: | ---: | ---: |')
foreach ($g in $ledgers | Sort-Object { & $order $_.Name }) {
  $c = $states | ForEach-Object { $s = $_; @($g.Group | Where-Object Status -eq $s).Count }
  $lines += "| [$($g.Name.ToLower())-work-items]($($g.Name.ToLower())/$($g.Name.ToLower())-work-items.md) | $($g.Count) | $($c -join ' | ') |"
}
$c = $states | ForEach-Object { $s = $_; @($items | Where-Object Status -eq $s).Count }
$lines += "| **All** | $($items.Count) | $($c -join ' | ') |"
Set-Generated (Join-Path $root '00-Work-Items-Index.md') 'progress' $lines

$lines = @('| Entry | Items | Verified | Item notes |', '| --- | ---: | ---: | --- |')
foreach ($e in $entries) {
  $own = @($items | Where-Object Entry -eq $e | Sort-Object Id)
  $done = @($own | Where-Object Status -eq 'Verified').Count
  $lines += "| $e | $($own.Count) | $done | $(($own | ForEach-Object { "[$($_.Note)]($($_.Ledger.ToLower())/$($_.Note).md)" }) -join ', ') |"
}
Set-Generated (Join-Path $root 'work-items-by-roadmap-entry.md') 'entries' $lines

# The public page reads the board: one row per entry and per activity.
$parts = @(
  @{ File = 'v3-prework.md'; Name = 'Prework on 3.x' }
  @{ File = 'v4-stage-1-opening-the-line.md'; Name = 'Stage 1: open the line' }
  @{ File = 'v4-stage-2-foundation.md'; Name = 'Stage 2: foundation' }
  @{ File = 'v4-stage-3-middle-layers.md'; Name = 'Stage 3: images, devices, application' }
  @{ File = 'v4-stage-4-top-and-release.md'; Name = 'Stage 4: sequencer, plugins, release' }
)
$boardStates = 'Open', 'Started', 'In review', 'Merged', 'Dropped'
$closed = 'Merged', 'Done', 'Dropped'
$board = [ordered]@{}
foreach ($line in [IO.File]::ReadAllLines($boardPath)) {
  if ($line -notmatch '^\| ([PVA]\d+[a-z]?) \|') { continue }
  $cells = @($line.Trim().Trim('|').Split('|') | ForEach-Object { $_.Trim() })
  $id = $cells[0]
  if ($id[0] -eq 'A') { $board[$id] = @{ Title = $cells[1]; Status = $cells[4]; Deps = @() }; continue }
  if ($boardStates -notcontains $cells[4]) { $problems += "roadmap index: ${id} has the unknown status '$($cells[4])'" }
  $deps = @([regex]::Matches($cells[2], '[PVA]\d+[a-z]?') | ForEach-Object Value)
  $board[$id] = @{ Title = $cells[1]; Status = $cells[4]; Deps = $deps; Size = $cells[3]; Pr = $cells[5] }
}

function Get-EntryLink([string]$id) {
  $title = "${id}: $($board[$id].Title)"
  $slug = ($title.ToLowerInvariant() -replace '[^\p{L}\p{N} _-]', '') -replace ' ', '-'
  return "[$id](roadmap/$($board[$id].File)#$slug)"
}

$summary = @('| Part | State | Merged | In work | Open |', '| --- | --- | ---: | ---: | ---: |')
$details = @()
$total = @(0, 0, 0, 0)
foreach ($part in $parts) {
  $path = Join-Path $vault "roadmap\$($part.File)"
  $ids = @(Select-String -Path $path -Pattern '^### ([PV]\d+[a-z]?): (.+?)\s*$' | ForEach-Object {
    $eid = $_.Matches[0].Groups[1].Value
    if (-not $board.Contains($eid)) { $script:problems += "roadmap index: ${eid} has no row on the board" }
    else {
      if ($board[$eid].Title -ne $_.Matches[0].Groups[2].Value) { $script:problems += "${eid}: the title differs between the board and $($part.File)" }
      $board[$eid].File = $part.File
      $eid
    }
  })
  $live = @($ids | Where-Object { $board[$_].Status -ne 'Dropped' })
  $merged = @($live | Where-Object { $board[$_].Status -eq 'Merged' }).Count
  $work = @($live | Where-Object { $board[$_].Status -in 'Started', 'In review' }).Count
  $state = if ($live.Count -and $merged -eq $live.Count) { 'Done' } elseif ($merged + $work) { 'In progress' } else { 'Not started' }
  $summary += "| $($part.Name) | $state | $merged of $($live.Count) | $work | $($live.Count - $merged - $work) |"
  $total[0] += $merged; $total[1] += $live.Count; $total[2] += $work; $total[3] += $live.Count - $merged - $work
  $details += @('<details>', "<summary>$($part.Name): $merged of $($live.Count) merged</summary>", '', '| Entry | Title | Size | Status | Pull request |', '| --- | --- | --- | --- | --- |')
  $details += $ids | ForEach-Object { "| $(Get-EntryLink $_) | $($board[$_].Title) | $($board[$_].Size) | $($board[$_].Status) | $($board[$_].Pr) |" }
  $details += @('', '</details>', '')
}
$percent = if ($total[1]) { [math]::Floor(100 * $total[0] / $total[1]) } else { 0 }
$summary += "| **All** | **$percent%** | **$($total[0]) of $($total[1])** | **$($total[2])** | **$($total[3])** |"
$next = @($board.Keys | Where-Object {
  $e = $board[$_]
  $_[0] -ne 'A' -and $e.File -and $e.Status -eq 'Open' -and -not ($e.Deps | Where-Object { -not $board.Contains($_) -or $closed -notcontains $board[$_].Status })
})
$lines = @('') + $summary + @('', 'An entry is one pull request. The number of entries does not say how much time is left, because entries differ in size: M is up to about 50 files, L up to about 150 and XL more.', '', '### Next in line', '', 'These entries wait for no other entry. Whether work is open is stated at the top of the page:', '')
$lines += if ($next) { @('| Entry | Title | Size |', '| --- | --- | --- |') + ($next | ForEach-Object { "| $(Get-EntryLink $_) | $($board[$_].Title) | $($board[$_].Size) |" }) } else { 'None at the moment.' }
$lines += @('', '### All entries', '') + $details
Set-Generated (Join-Path $vault 'version-4-roadmap.md') 'roadmap' $lines

# Every relative link in the vault has to point to an existing file.
foreach ($f in Get-ChildItem $vault -Recurse -Filter '*.md') {
  $text = [IO.File]::ReadAllText($f.FullName)
  if ($text.Contains('[[')) { $problems += "$($f.Name): uses a wikilink; write a relative Markdown link" }
  foreach ($m in [regex]::Matches($text, '\]\(([^)\s#]+)(#[^)\s]*)?\)')) {
    $target = $m.Groups[1].Value
    if ($target -match '^[a-z]+:' -or $target -eq '../folder/note-name.md') { continue }
    if (-not (Test-Path -LiteralPath (Join-Path $f.DirectoryName $target))) { $problems += "$($f.Name): link to '$target' is broken" }
  }
}

"items: $($items.Count) in $(@($ledgers).Count) ledgers"
$states | ForEach-Object { $s = $_; '{0,-9} {1,4}' -f $s, @($items | Where-Object Status -eq $s).Count }
if ($stale) { "tables $(if ($Check) { 'out of date' } else { 'rewritten' }): $($stale -join ', ')" }
if ($problems) { "problems: $($problems.Count)"; $problems | ForEach-Object { "  $_" } } else { 'problems: 0' }
if ($problems -or ($Check -and $stale)) { exit 1 }
