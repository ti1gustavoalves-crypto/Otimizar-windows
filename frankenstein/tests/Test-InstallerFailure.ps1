param([string]$Installer)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
$fixture=Join-Path (Join-Path $PSScriptRoot '..\build') ('installer-ui-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Path $fixture | Out-Null
$blocked=Join-Path $fixture 'destination-is-a-file';[IO.File]::WriteAllText($blocked,'fixture')
$a=[Reflection.Assembly]::LoadFile([IO.Path]::GetFullPath($Installer));$setup=$a.GetType('FrankensteinSetup.Setup')
[Runtime.CompilerServices.RuntimeHelpers]::RunClassConstructor($setup.TypeHandle)
$setup.GetField('Root',[Reflection.BindingFlags]'Static,NonPublic').SetValue($null,[string]$blocked)
if($setup.GetField('Root',[Reflection.BindingFlags]'Static,NonPublic').GetValue($null) -ne $blocked){throw 'Destino de teste nao aplicado'}
$type=$a.GetType('FrankensteinSetup.SetupForm');$form=[Activator]::CreateInstance($type,[object[]]@([bool]$false))
try {
 $title=$type.GetField('title',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
 if($title.Text -match 'concluída|Instalada'){throw 'Tela inicial anuncia sucesso prematuro'}
 $form.ShowInTaskbar=$false;$form.StartPosition='Manual';$form.Location=New-Object Drawing.Point(-2000,-2000);$form.Show();[Windows.Forms.Application]::DoEvents()
 $task=$type.GetMethod('Run',[Reflection.BindingFlags]'Instance,NonPublic').Invoke($form,@());$clock=[Diagnostics.Stopwatch]::StartNew()
 while(!$task.IsCompleted -and $clock.Elapsed.TotalSeconds -lt 75){[Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 25}
 if(!$task.IsCompleted){throw 'Teste de falha excedeu limite'}
 $task.GetAwaiter().GetResult() | Out-Null;[Windows.Forms.Application]::DoEvents()
 $log=$type.GetField('logPath',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
 if($title.Text -ne 'Operação não concluída.' -or !$log -or !(Test-Path -LiteralPath $log)){throw 'Tela de falha ou registro nao produzidos'}
 $text=[IO.File]::ReadAllText($log);if(!$text.Contains($blocked) -or !$text.Contains('Etapa:')){throw 'Registro sem etapa ou destino'}
 $action=$type.GetField('action',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($form)
 if(!$action.Enabled -or $action.Text -ne 'Tentar novamente'){throw 'Nova tentativa indisponivel'}
 $logButton=$type.GetField('log',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($form); Write-Output ('LOG BUTTON: Visible='+$logButton.Visible+' Bounds='+$logButton.Bounds+' Text='+$logButton.Text); if(!$logButton.Visible){throw 'Botao de registro oculto'}; $form.Refresh();[Windows.Forms.Application]::DoEvents()
 $image=New-Object Drawing.Bitmap($form.Width,$form.Height);try{$form.DrawToBitmap($image,$form.ClientRectangle);$image.Save((Join-Path $fixture 'failure.png'))}finally{$image.Dispose()}
 Write-Output 'OK: falha real antes da troca em destino isolado; titulo correto, registro completo e nova tentativa.'
 Write-Output ('SCREENSHOT: '+(Join-Path $fixture 'failure.png'))
} finally {$form.Dispose()}
