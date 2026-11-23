param([string]$DataRoot=(Join-Path (Split-Path -Parent $PSScriptRoot) 'data'))
$ErrorActionPreference='Stop'
if($env:OS -ne 'Windows_NT'){return}
$identity=[Security.Principal.WindowsIdentity]::GetCurrent().User
$allowed=@($identity.Value,'S-1-5-18')
$targets=@($DataRoot,(Join-Path $DataRoot 'postgres-local'),(Join-Path $DataRoot 'postgres'))
foreach($target in $targets){
 if(!(Test-Path -LiteralPath $target)){continue}
 # icacls updates only DACLs; PowerShell5 Set-Acl may request unavailable audit privileges.
 & icacls.exe $target /grant:r ('*'+$identity.Value+':(OI)(CI)F') '*S-1-5-18:(OI)(CI)F' /Q | Out-Null
 if($LASTEXITCODE -ne 0){throw 'Could not grant the current owner access to game data.'}
 & icacls.exe $target /inheritance:r /Q | Out-Null
 if($LASTEXITCODE -ne 0){throw 'Could not protect game data inheritance.'}
 foreach($rule in @((Get-Acl -LiteralPath $target).Access)){
  $sid=$rule.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value
  if($rule.AccessControlType -eq 'Allow' -and $sid -notin $allowed){
   & icacls.exe $target /remove:g ('*'+$sid) /Q | Out-Null
   if($LASTEXITCODE -ne 0){throw 'Could not remove unrelated data access.'}
  }
 }
 $acl=Get-Acl -LiteralPath $target
 if(!$acl.AreAccessRulesProtected){throw 'Local game data permissions are not protected.'}
 foreach($rule in $acl.Access){if($rule.AccessControlType -eq 'Allow' -and $rule.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value -notin $allowed){throw 'Unexpected access remains on game data.'}}
}
