# Lists lines that a change adds and that match a known shortcut:
# suppressions, disabled tests, placeholders, blocking waits, platform
# branches and similar. It also counts removed test lines and names
# changed baseline or reference files.
#
#   pwsh architecture/work-items/tool/Find-Shortcuts.ps1 -Base develop          # on a feature branch
#   pwsh architecture/work-items/tool/Find-Shortcuts.ps1 -Base HEAD~1 -Head HEAD # on a merged commit
#   pwsh architecture/work-items/tool/Find-Shortcuts.ps1 -Base <base-sha> -Head <merge-sha>
#
# A finding is a question, not a verdict. The record of a work item
# states for each finding why it is in order, or the finding is fixed.
param([Parameter(Mandatory)][string]$Base, [string]$Head = 'HEAD')

$patterns = [ordered]@{
  'Warning suppressed'           = '#pragma\s+warning\s+disable|SuppressMessage|<NoWarn\b|severity\s*=\s*(none|silent|suggestion)'
  'Nullable turned off'          = '#nullable\s+disable|<Nullable>\s*(disable|annotations)'
  'Null-forgiving operator'      = '(\w|\)|\])!(\.|;|\)|,|\[|\s|$)|=\s*(null|default)!'
  'Test disabled'                = '\[(Ignore|Explicit)\b|Assert\.(Ignore|Inconclusive)|\[Category\("?Manual'
  'Placeholder'                  = 'NotImplementedException|\b(TODO|HACK|FIXME|XXX)\b'
  'Obsolete added'               = '\[Obsolete\b'
  'Empty or catch-all handler'   = '\bcatch\s*(\(\s*(System\.)?Exception(\s+\w+)?\s*\))?\s*\{|\bcatch\s*\{\s*\}'
  'Blocking wait'                = '\.Wait\(|\.Result\b|GetAwaiter\(\)\.GetResult\(\)|Thread\.Sleep\('
  'Async void'                   = '\basync\s+void\b'
  'Discarded task'               = '(^|\s)_\s*=\s*(Task\.Run|[\w.]+\w+Async\()'
  'Platform branch'              = '#if\s+!?(WINDOWS|NET\w*WINDOWS)|OperatingSystem\.Is(Windows|Linux)|RuntimeInformation\.IsOSPlatform'
  'Type reached by name'         = 'Type\.GetType\(|Assembly\.Load(From|File)?\(|\bdynamic\s+\w+'
  'Forced collection'            = 'GC\.Collect\(|AddMemoryPressure|LargeObjectHeapCompactionMode'
  'Direct UI access'             = 'Application\.Current|Dispatcher\.(Invoke|BeginInvoke)|\.FindResource\('
  'Conditional target or WPF'    = '<TargetFrameworks>|<TargetFramework>[^<]*-windows|<UseWPF>|<UseWindowsForms>|Condition=.*TargetFramework'
}
$extensions = '.cs', '.csproj', '.props', '.targets', '.xaml', '.editorconfig', '.globalconfig'
$dataFiles = '(?i)baseline|reference|expected|fingerprint|\.approved\.|PublicAPI'

$baseSha = (git rev-parse $Base).Trim()
$headSha = (git rev-parse $Head).Trim()
if ($LASTEXITCODE -ne 0) { throw "git rev-parse failed for $Base / $Head" }
if ($baseSha -eq $headSha) {
  Write-Warning "Base ($Base) and Head ($Head) resolve to the same commit ($headSha). For a merged commit on develop, pass -Base <parent-sha> -Head <merge-sha> (or -Base HEAD~1)."
}

$diff = git -c core.quotepath=false diff --unified=0 --no-color "$Base...$Head"
if ($LASTEXITCODE -ne 0) { throw "git diff failed for $Base...$Head" }

$findings = @(); $removedTests = 0; $addedTests = 0; $file = $null; $line = 0
foreach ($l in $diff) {
  if ($l -match '^\+\+\+ (?:b/(.+)|"b/(.+)"|/dev/null)$') { $file = if ($Matches[1]) { $Matches[1] } else { $Matches[2] }; continue }
  if ($l -match '^@@ -\d+(?:,\d+)? \+(\d+)') { $line = [int]$Matches[1]; continue }
  if ($l.StartsWith('---')) { continue }
  $isCode = $file -and ($extensions -contains [IO.Path]::GetExtension($file))
  if ($l.StartsWith('-')) {
    if ($isCode -and $l -match '\[(Test|TestCase|TestCaseSource|Theory|Fact)\b|\bAssert\.|\.Should\(\)') { $removedTests++ }
    continue
  }
  if (-not $l.StartsWith('+') -or -not $file) { continue }
  $text = $l.Substring(1)
  if ($isCode) {
    if ($text -match '\[(Test|TestCase|TestCaseSource|Theory|Fact)\b|\bAssert\.|\.Should\(\)') { $addedTests++ }
    foreach ($name in $patterns.Keys) {
      if ($text -match $patterns[$name]) {
        $findings += [pscustomobject]@{ Kind = $name; Where = "${file}:$line"; Text = $text.Trim() }
      }
    }
  }
  $line++
}

$changed = @(git -c core.quotepath=false diff --name-status "$Base...$Head")
$data = @($changed | Where-Object { $_ -match $dataFiles })
$deletedTests = @($changed | Where-Object { $_ -match '^D\s+.*Test.*\.cs$' })

"Change: $Base...$Head, $($changed.Count) files"
''
foreach ($g in $findings | Group-Object Kind) {
  "$($g.Name): $($g.Count)"
  foreach ($f in $g.Group) { '  {0}  {1}' -f $f.Where, $f.Text.Substring(0, [Math]::Min(110, $f.Text.Length)) }
}
if (-not $findings) { 'No added line matches a shortcut pattern.' }
''
"Test and assertion lines: $addedTests added, $removedTests removed"
if ($deletedTests) { "Deleted test files: $($deletedTests.Count)"; $deletedTests | ForEach-Object { "  $_" } }
if ($data) { "Changed baseline or reference files: $($data.Count)"; $data | ForEach-Object { "  $_" } }
''
"Findings: $($findings.Count). Each one needs a reason in the record of the work item, or a fix."
