$ErrorActionPreference = 'Stop'

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$script = Join-Path $here 'ac-traceability.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) "ac-traceability-test-$([guid]::NewGuid())"
$failures = 0
$cases = 0

function New-File([string]$relative, [string]$content) {
    $path = Join-Path $work $relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $path) -Force | Out-Null
    Set-Content -Path $path -Value $content
}

function Invoke-Report {
    $summary = Join-Path $work "$([guid]::NewGuid()).md"
    $global:LASTEXITCODE = 0
    $text = & $script -PrdRoot (Join-Path $work 'prd') -TestRoots @((Join-Path $work 'Tests'), (Join-Path $work 'web')) -SummaryPath $summary 6>&1 2>&1 | Out-String
    return [pscustomobject]@{
        Exit    = $LASTEXITCODE
        Text    = $text.Trim()
        Summary = if (Test-Path $summary) { Get-Content $summary -Raw } else { '' }
    }
}

function Check([string]$name, [bool]$condition, $result) {
    $script:cases++
    if (-not $condition) {
        $script:failures++
        Write-Host "FAIL ${name}: exit=$($result.Exit) text=$($result.Text) summary=$($result.Summary)"
    }
}

New-File 'prd/P90-prd-alpha/prd-alpha.md' @'
# Alpha
- [ ] **P90-F01-alpha-01** unticked, traced by a Trait
- [x] **P90-F01-alpha-02** ticked, traced by a web title
- [ ] **P90-F01-alpha-03** untraced
- [ ] **P90-CF-cross-feature-01** cross-feature, traced by a Trait
- [ ] not an id'd criterion
'@
New-File 'prd/P91-prd-beta/prd-beta.md' @'
# Beta
- [ ] first criterion without an id
- [x] second criterion without an id
'@
New-File 'prd/P92-prd-gamma/prd-gamma.md' @'
# Gamma

> **Withdrawn 2026-12-06.** The feature was removed.

- [x] **P92-F01-gamma-01** withdrawn, untraced
- [ ] **P92-F01-gamma-02** withdrawn, untraced
'@
New-File 'Tests/Acceptance/AlphaTests.cs' @'
[Trait("AC", "P90-F01-alpha-01")]
public void Works() { }
[Trait("AC", "P99-F01-ghost-01")]
public void Ghost() { }
[Trait("AC", "P90-CF-cross-feature-01")]
public void Across() { }
[Trait("AC", "P92-F01-gamma-01")]
public void Withdrawn() { }
'@
New-File 'Tests/bin/Debug/Stale.cs' '[Trait("AC", "P90-F01-alpha-03")]'
New-File 'web/components/Alpha.test.tsx' "it('[AC P90-F01-alpha-02] shows the value', () => {})"
New-File 'web/components/Beta.test.tsx' "it('P90-F01-alpha-03: shows the other value', () => {})"

$result = Invoke-Report
Check 'an id with a Trait tag is traced' ($result.Summary -notmatch 'P90-F01-alpha-01') $result
Check 'an id with a web test title is traced' ($result.Summary -notmatch 'P90-F01-alpha-02') $result
Check 'an id with no tag is listed under its PRD' ($result.Summary -match 'P90-prd-alpha\*\*: 1 of 4 untraced' -and $result.Summary -match 'P90-F01-alpha-03') $result
Check 'a cross-feature id is read from the PRD and traced' ($result.Summary -notmatch '- `P90-CF-cross-feature-01`') $result
Check 'an id written outside an AC tag is reported as malformed' ($result.Summary -match 'Malformed tags[^
]*: 1' -and $result.Summary -match 'Beta.test.tsx: P90-F01-alpha-03') $result
Check 'tags under bin are ignored' ($result.Summary -match 'P90-F01-alpha-03') $result
Check 'a PRD without ids yields one line with its criteria count' ($result.Summary -match 'P91-prd-beta: 2 criteria, no ids' -and $result.Summary -match '1 PRDs have no criterion ids') $result
Check 'a tag naming an unknown id is an orphan' ($result.Summary -match 'Orphan tags[^\n]*: 1' -and $result.Summary -match 'P99-F01-ghost-01') $result
Check 'the totals count ticked and unticked criteria' ($result.Summary -match '1 PRDs carry criterion ids: 1 of 4 criteria') $result
Check 'a withdrawn PRD is left out of the counts and untraced list' ($result.Summary -notmatch 'P92-F01-gamma' -and $result.Summary -notmatch 'P92-prd-gamma\*\*') $result
Check 'a tag naming a withdrawn PRD id is not an orphan' ($result.Summary -notmatch 'P92-F01-gamma-01') $result
Check 'a withdrawn PRD is listed by name in its own section' ($result.Summary -match '1 withdrawn PRDs are not traced' -and $result.Summary -match '- P92-prd-gamma') $result
Check 'the run exits 0 when criteria are untraced' ($result.Exit -eq 0) $result

Remove-Item -Recurse -Force $work
Write-Host "ac-traceability.test.ps1: $cases cases, $failures failures"
if ($failures -gt 0) { exit 1 }
