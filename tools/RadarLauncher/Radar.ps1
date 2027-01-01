param([ValidateSet('Install','Launch','Approve','Run','Remove','Check')]$Mode='Check',[string]$Digest,[string]$Owner)
$ErrorActionPreference='Stop'
$root='C:\Program Files\RadarLauncher'
$self="$root\Radar.ps1"
$base='D:\programs\POE2Radar-Build'
$name='POE2Radar.Overlay.exe'
$exe="$root\$name"
$task='RadarLauncher-508E91'
$ps="$PSHOME\powershell.exe"
$link='C:\Users\feiji\Desktop\radar.lnk'
$backup="$root\original.bin"
$id=[Security.Principal.WindowsIdentity]::GetCurrent()
$sid=$id.User.Value
$admin=([Security.Principal.WindowsPrincipal]$id).IsInRole('Administrators')
function Latest {
 $all=foreach($dir in Get-ChildItem -LiteralPath "$base\out" -Directory){
  if($dir.Name -match '^POE2Radar-v(\d+(?:\.\d+){1,3})-win-x64$'){
   $v=[version]$Matches[1]
   if(Test-Path -LiteralPath "$($dir.FullName)\$name" -PathType Leaf){[pscustomobject]@{Version=$v;Path=$dir.FullName}}
  }
 }
 $top=$all | Sort-Object Version -Descending | Select-Object -First 1
 if(!$top){throw 'No Radar release found.'}
 $top.Path
}
function HashOf($file){(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash}
function Elevate($action,$hash){
 $p=Start-Process -FilePath $ps -WorkingDirectory $PSHOME -Verb RunAs -Wait -PassThru -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Mode $action -Owner $sid -Digest $hash"
 if($p.ExitCode){throw 'Operation cancelled or failed.'}
}
function Idle {if(Get-Process -Name POE2Radar.Overlay -ErrorAction SilentlyContinue){throw 'Radar is running. Please try again after exiting Radar.'}}
try {
 if($Mode -eq 'Check'){ $d=Latest; $d; HashOf "$d\$name"; Idle; return }
 Idle
 if($Mode -eq 'Launch'){
  $d=Latest
  $h=HashOf "$d\$name"
  if($h -ne (HashOf $exe) -or $d -ne (Get-Content "$root\source.txt" -Raw).Trim()){Elevate Approve $h}
  & "$env:SystemRoot\System32\schtasks.exe" /Run /TN $task
  if($LASTEXITCODE){throw 'Cannot start Radar task.'}
  return
 }
 if($Mode -eq 'Run'){
  if(!$admin -or $PSCommandPath -ne $self){throw 'Invalid task context.'}
  $d=(Get-Content "$root\source.txt" -Raw).Trim()
  if((Latest) -ne $d -or (HashOf "$d\$name") -ne (HashOf $exe)){throw 'Release changed. Launch again.'}
  $env:POE2RADAR_CONFIG_DIR="$d\config"
  $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR="$root\bundle"
  Start-Process -FilePath $exe -WorkingDirectory $root
  return
 }
 if(!$admin){
  if($Mode -eq 'Remove'){Elevate Remove unused; return}
  if($Mode -ne 'Install'){throw 'Administrator required.'}
  $d=Latest
  Elevate Install (HashOf "$d\$name")
  return
 }
 if($Owner -and $Owner -ne $sid){throw 'Use the same Windows account.'}
 if($Mode -eq 'Install'){
  if((Test-Path $root) -or (Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue)){throw 'Already installed or name occupied.'}
  $shortcut=(New-Object -ComObject WScript.Shell).CreateShortcut($link)
  if($shortcut.Arguments -notlike "*$base\radar.ps1*"){throw 'Unexpected desktop shortcut.'}
  New-Item -ItemType Directory -Path $root | Out-Null
  $acl=New-Object System.Security.AccessControl.DirectorySecurity
  $acl.SetSecurityDescriptorSddlForm('O:BAG:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;GRGX;;;BU)')
  Set-Acl -LiteralPath $root -AclObject $acl
  [IO.File]::Copy($link,$backup)
  [IO.File]::Copy($PSCommandPath,$self)
 } elseif(!(Test-Path $backup) -or !(Test-Path $self)){throw 'Missing installation.'}
 if($Mode -eq 'Remove'){
  $existing=Get-ScheduledTask -TaskPath '\' -TaskName $task -ErrorAction SilentlyContinue
  if($existing){
   if(!$existing.Actions[0].Arguments.Contains($self)){throw 'Unexpected task.'}
   Unregister-ScheduledTask -TaskPath '\' -TaskName $task -Confirm:$false
  }
  if(!(Test-Path $link) -or (New-Object -ComObject WScript.Shell).CreateShortcut($link).Arguments.Contains($self)){[IO.File]::Copy($backup,$link,$true)}
  if((Resolve-Path -LiteralPath $root).Path -ne 'C:\Program Files\RadarLauncher' -or ((Get-Item $root).Attributes -band 1024)){throw 'Unexpected path.'}
  Remove-Item -LiteralPath $root -Recurse -Force
  return
 }
 $d=Latest
 if(!$Digest){$Digest=HashOf "$d\$name"}
 [IO.File]::Copy("$d\$name","$root\pending.bin",$true)
 if((HashOf "$root\pending.bin") -ne $Digest){throw 'Release changed during copy.'}
 if($Mode -eq 'Approve'){
  Add-Type -AssemblyName System.Windows.Forms
  if([Windows.Forms.MessageBox]::Show("Trust this unsigned release?`n$d`nSHA256 $Digest",'Radar',4,48,256) -ne 'Yes'){Remove-Item -LiteralPath "$root\pending.bin";exit 1}
 }
 Idle
 if(!(Test-Path "$root\icons")){New-Item -ItemType Directory "$root\icons" | Out-Null}
 Get-ChildItem -LiteralPath "$d\icons" -Filter '*.svg' -File | ForEach-Object {[IO.File]::Copy($_.FullName,"$root\icons\$($_.Name)",$true)}
 Move-Item -LiteralPath "$root\pending.bin" -Destination $exe -Force
 Set-Content -LiteralPath "$root\source.txt" -Value $d -Encoding UTF8
 if($Mode -eq 'Install'){
  $argsBase="-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$self`" -Mode"
  $a=New-ScheduledTaskAction -Execute $ps -Argument "$argsBase Run" -WorkingDirectory $root
  $u=New-ScheduledTaskPrincipal -UserId $id.Name -LogonType Interactive -RunLevel Highest
  $s=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([timespan]::Zero)
  Register-ScheduledTask -TaskName $task -Action $a -Principal $u -Settings $s | Out-Null
  $shortcut.TargetPath=$ps
  $shortcut.Arguments="$argsBase Launch"
  $shortcut.WorkingDirectory=$root
  $shortcut.Save()
 }
} catch {
 if($Mode -eq 'Check'){throw}
 (New-Object -ComObject WScript.Shell).Popup($_.Exception.Message,0,'Radar',16) | Out-Null
 exit 1
}

