<#
.SYNOPSIS
Sets an rpg-game issue's Status on the project board (https://github.com/users/tvomacka/projects/5).
Adds the issue to the board first if it isn't there. See "Issue workflow" in AGENTS.md.

.EXAMPLE
.\tools\Set-IssueStatus.ps1 -Issue 44 -Status 'In Review'
#>
param(
    [Parameter(Mandatory)][int]$Issue,
    [Parameter(Mandatory)][ValidateSet('Todo', 'In Progress', 'In Review', 'Done')][string]$Status
)

$ErrorActionPreference = 'Stop'

# The board's ids, in one place. Status options: Todo, In Progress, In Review, Done.
$owner = 'tvomacka'
$projectNumber = 5
$projectId = 'PVT_kwHOA_QUuc4BvXKv'
$statusFieldId = 'PVTSSF_lAHOA_QUuc4BvXKvzhtXq8s'
$statusOptions = @{
    'Todo'        = '4730104b'
    'In Progress' = '21482180'
    'In Review'   = '915f3f0f'
    'Done'        = '215daff9'
}

# item-add returns the existing item when the issue is already on the board.
$itemId = gh project item-add $projectNumber --owner $owner --url "https://github.com/tvomacka/rpg-game/issues/$Issue" --format json --jq .id
if ($LASTEXITCODE -ne 0 -or -not $itemId) { throw "Couldn't add issue #$Issue to the board (needs the 'project' scope: gh auth refresh -s project)." }

gh project item-edit --id $itemId --project-id $projectId --field-id $statusFieldId --single-select-option-id $statusOptions[$Status] | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Couldn't set issue #$Issue to $Status." }

"#$Issue is now $Status"
