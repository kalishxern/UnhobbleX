$ErrorActionPreference = 'Stop'
$app = Join-Path $env:ProgramFiles 'UnhobbleX'
$exe = Join-Path $app 'UnhobbleX.exe'

# Put the original game files back before the program goes.
if (Test-Path -LiteralPath $exe) {
  $run = Start-Process -FilePath $exe -ArgumentList '--remove-all' -Wait -PassThru
  if ($run.ExitCode -ne 0) {
    throw "UnhobbleX did not restore every game. Close your games and uninstall again. Read $app\UnhobbleX-data\setup.log."
  }
}

$menu = [Environment]::GetFolderPath('CommonPrograms')
Remove-Item -LiteralPath (Join-Path $menu 'UnhobbleX.lnk') -Force -ErrorAction SilentlyContinue

# Keep UnhobbleX-data. It holds the settings and the list of game folders.
if (Test-Path -LiteralPath $app) {
  Get-ChildItem -LiteralPath $app -Force | Where-Object { $_.Name -ne 'UnhobbleX-data' } | Remove-Item -Recurse -Force
}
