#Requires -RunAsAdministrator
#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('Status','Install','Remove')] [string]$Action = 'Status',
    [string]$Package = "$PSScriptRoot\..\..\build\virtual-mouse",
    [string]$Tools = "$([Environment]::GetFolderPath('ProgramFilesX86'))\Windows Kits\10",
    [string]$KitVersion = '10.0.26100.0'
)
$ErrorActionPreference = 'Stop'
$hardware = 'ROOT\DuoInputMouse'
function Get-DuoDevice {
    Get-PnpDevice -PresentOnly -Class HIDClass | Where-Object { $_.HardwareID -contains $hardware }
}
function Get-DuoPackage {
    Get-WindowsDriver -Online | Where-Object {
        $_.ProviderName -eq 'DuoInput' -and (Split-Path $_.OriginalFileName -Leaf) -eq 'DuoMouse.inf'
    }
}
function Remove-DuoDevice {
    foreach ($device in Get-DuoDevice) {
        & pnputil.exe /remove-device $device.InstanceId
        if ($LASTEXITCODE) { throw "Could not remove $($device.InstanceId): $LASTEXITCODE" }
    }
    foreach ($driver in Get-DuoPackage) {
        & pnputil.exe /delete-driver $driver.Driver
        if ($LASTEXITCODE) { throw "Could not remove $($driver.Driver): $LASTEXITCODE" }
    }
}
function Test-DuoMouse {
    $parent = Get-DuoDevice
    if (!$parent -or $parent.Status -ne 'OK') { return $false }
    foreach ($mouse in Get-PnpDevice -Class Mouse -PresentOnly -ErrorAction SilentlyContinue) {
        $owner = Get-PnpDeviceProperty -InstanceId $mouse.InstanceId -KeyName DEVPKEY_Device_Parent
        if ($owner.Data -eq $parent.InstanceId -and $mouse.Status -eq 'OK') { return $true }
    }
    return $false
}
if ($Action -eq 'Status') {
    Get-DuoDevice | Format-List FriendlyName,InstanceId,Status,Problem
    Write-Output "DuoInput HID mouse ready: $(Test-DuoMouse)"
    return
}
if ($Action -eq 'Remove') { Remove-DuoDevice; return }
if (Test-DuoMouse) { Write-Output 'DuoInput HID mouse is already installed.'; return }
if ((Get-DuoDevice) -or (Get-DuoPackage)) { throw 'Existing DuoMouse installation found. Run Remove before reinstalling.' }
if (![Environment]::Is64BitProcess -or [Environment]::OSVersion.Version.Build -lt 19041) {
    throw 'Requires x64 PowerShell and Windows 10 build 19041 or later.'
}
$devcon = Join-Path $Tools "Tools\$KitVersion\x64\devcon.exe"
$inf2cat = Join-Path $Tools "bin\$KitVersion\x86\Inf2Cat.exe"
$signtool = Join-Path $Tools "bin\$KitVersion\x64\signtool.exe"
foreach ($file in @($devcon,$signtool,$inf2cat)) {
    if (!(Test-Path $file -PathType Leaf)) { throw "Missing $file" }
}
$stage = Join-Path $env:ProgramFiles ("DuoMouse-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    Copy-Item -LiteralPath "$Package\DuoMouse.dll","$Package\DuoMouse.inf" -Destination $stage
    & $inf2cat /driver:"$stage" /os:10_X64
    if ($LASTEXITCODE) { throw 'Inf2Cat failed.' }

    # One signing key per install. Delete the non-exportable key BEFORE adding
    # the public certificate to temporary machine trust for Plug and Play.
    $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=DuoInput Mouse Local $([guid]::NewGuid())" `
        -CertStoreLocation Cert:\LocalMachine\My -KeyExportPolicy NonExportable -KeyAlgorithm RSA `
        -HashAlgorithm SHA256 -KeyLength 2048 -NotAfter (Get-Date).AddDays(1)
    $id = $cert.Thumbprint
    try {
        $public = [Security.Cryptography.X509Certificates.X509Certificate2]::new($cert.RawData)
        & $signtool sign /sm /s My /sha1 $id /fd SHA256 "$stage\DuoMouse.cat"
        if ($LASTEXITCODE) { throw 'Catalog signing failed.' }
    } finally {
        Remove-Item -LiteralPath "Cert:\LocalMachine\My\$id" -DeleteKey -Force
    }
    $stores = @('Root','TrustedPublisher')
    try {
        foreach ($name in $stores) {
            $store = [Security.Cryptography.X509Certificates.X509Store]::new($name,'LocalMachine')
            try { $store.Open('ReadWrite'); $store.Add($public) } finally { $store.Close() }
        }
        $signature = Get-AuthenticodeSignature "$stage\DuoMouse.cat"
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $id) {
            throw "Catalog verification failed: $($signature.StatusMessage)"
        }
        & $devcon install "$stage\DuoMouse.inf" $hardware
        $result = $LASTEXITCODE
    } finally {
        foreach ($name in $stores) {
            $path = "Cert:\LocalMachine\$name\$id"
            if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force -ErrorAction Continue }
        }
        foreach ($name in @('My') + $stores) {
            if (Test-Path "Cert:\LocalMachine\$name\$id") { throw "Check temporary certificate $name/$id" }
        }
        Write-Output "Removed temporary certificate and key: $id"
    }
    if ($result -eq 0) {
        for ($i=0; $i -lt 6; $i++) {
            if (Test-DuoMouse) { Write-Output 'DuoInput HID mouse ready.'; return }
            Start-Sleep -Milliseconds 500
        }
    }
    Get-DuoDevice | Format-List Status,Problem,InstanceId
    Remove-DuoDevice
    throw "HID mouse failed to start (DevCon $result). Rolled back."
} finally {
    Remove-Item -LiteralPath $stage -Recurse -Force
}
