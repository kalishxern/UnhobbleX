$ErrorActionPreference = 'Stop'
$app = Join-Path $env:ProgramFiles 'UnhobbleX'
$pp = Get-PackageParameters

# A newer package unzips over the older files, so UnhobbleX-data stays.
Install-ChocolateyZipPackage `
  -PackageName $env:ChocolateyPackageName `
  -Url '@URL@' `
  -UnzipLocation $app `
  -Checksum '@SHA256@' `
  -ChecksumType 'sha256'

$exe = Join-Path $app 'UnhobbleX.exe'
$menu = [Environment]::GetFolderPath('CommonPrograms')
Install-ChocolateyShortcut -ShortcutFilePath (Join-Path $menu 'UnhobbleX.lnk') -TargetPath $exe

# The install step changes a game only when the person asks with the package parameter /SetupAll.
if ($pp['SetupAll']) {
  $run = Start-Process -FilePath $exe -ArgumentList '--setup-all' -Wait -PassThru
  switch ($run.ExitCode) {
    0 { Write-Host 'UnhobbleX set up the games that it found.' }
    3 { Write-Warning 'UnhobbleX found no supported game. Add one in the panel with Browse for Game Folder.' }
    default { Write-Warning "UnhobbleX did not set up every game. Read $app\UnhobbleX-data\setup.log." }
  }
} else {
  Write-Host 'UnhobbleX changed no game. Set up or update your games in the UnhobbleX panel, from the Start menu.'
  Write-Host "To set up each supported game with Chocolatey, run: choco install $env:ChocolateyPackageName --force --params `"'/SetupAll'`""
}
