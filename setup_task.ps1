$scriptPath = Join-Path -Path $PSScriptRoot -ChildPath 'start.bat'
$action = New-ScheduledTaskAction -Execute $scriptPath
$trigger = New-ScheduledTaskTrigger -AtStartup
$principal = New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest
Register-ScheduledTask -TaskName 'TelegramSupportBot' -Action $action -Trigger $trigger -Principal $principal -Force
