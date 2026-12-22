$ErrorActionPreference = 'Stop'
$app = Join-Path $env:ProgramFiles 'UnhobbleX'

# A newer package unzips over the older files, so UnhobbleX-data stays.
Install-ChocolateyZipPackage `
  -PackageName $env:ChocolateyPackageName `
  -Url '@URL@' `
  -UnzipLocation $app `
  -Checksum '@SHA256@' `
  -ChecksumType 'sha256'

$exe = Join-Path $app 'UnhobbleX.exe'
$run = Start-Process -FilePath $exe -ArgumentList '--setup-all' -Wait -PassThru
switch ($run.ExitCode) {
  0 { Write-Host 'UnhobbleX set up the games that it found.' }
  3 { Write-Warning 'UnhobbleX found no supported game. Add one in the panel with Browse for Game Folder.' }
  default { Write-Warning "UnhobbleX did not set up every game. Read $app\UnhobbleX-data\setup.log." }
}

$menu = [Environment]::GetFolderPath('CommonPrograms')
Install-ChocolateyShortcut -ShortcutFilePath (Join-Path $menu 'UnhobbleX.lnk') -TargetPath $exe
