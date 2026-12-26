#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('Status','Install','Remove')] [string]$Action = 'Status',
    [string]$Package = "$PSScriptRoot\..\..\build\virtual-mouse",
    [string]$Tools = "$([Environment]::GetFolderPath('ProgramFilesX86'))\Windows Kits\10",
    [string]$KitVersion = '10.0.26100.0',
    [switch]$App
)
$ErrorActionPreference = 'Stop'
$hardware = 'ROOT\DuoInputMouse'
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

function Get-DuoDevice {
    # An interrupted installation can leave a root device with no class.
    Get-CimInstance Win32_PnPEntity -Filter "DeviceID LIKE 'ROOT%' AND Present = TRUE" |
        Where-Object { $_.HardwareID -contains $hardware }
}
function Get-DuoPackage {
    Get-WindowsDriver -Online | Where-Object {
        $_.ProviderName -eq 'DuoInput' -and (Split-Path $_.OriginalFileName -Leaf) -eq 'DuoMouse.inf'
    }
}
function Remove-DuoDevice {
    $pnp = "$([Environment]::SystemDirectory)\pnputil.exe"
    foreach ($device in Get-DuoDevice) {
        & $pnp /remove-device $device.DeviceID
        if ($LASTEXITCODE) { throw "Could not remove $($device.DeviceID): $LASTEXITCODE" }
    }
    foreach ($driver in Get-DuoPackage) {
        & $pnp /delete-driver $driver.Driver
        if ($LASTEXITCODE) { throw "Could not remove $($driver.Driver): $LASTEXITCODE" }
    }
    if ((Get-DuoDevice) -or (Get-DuoPackage)) { throw 'DuoMouse removal incomplete.' }
}
function Test-DuoMouse($parent) {
    if (@($parent).Count -ne 1 -or $parent.Status -ne 'OK') { return $false }
    foreach ($mouse in Get-CimInstance Win32_PnPEntity -Filter "PNPClass='Mouse' AND Present = TRUE") {
        if ($mouse.Status -ne 'OK') { continue }
        $owner = Invoke-CimMethod -InputObject $mouse -MethodName GetDeviceProperties -Arguments @{
            devicePropertyKeys = [string[]]@('DEVPKEY_Device_Parent')
        }
        if ($owner.ReturnValue -ne 0) { throw 'Could not read mouse parent.' }
        if ($owner.deviceProperties.Data -eq $parent.DeviceID) { return $true }
    }
    return $false
}

if ($Action -eq 'Status') {
    $device = @(Get-DuoDevice)
    $ready = Test-DuoMouse $device
    if ($App) {
        if ($ready) { exit 0 }
        if ($device.Count -or ($admin -and (Get-DuoPackage))) { exit 11 }
        exit 10
    }
    $device | Format-List Caption,DeviceID,Status,ConfigManagerErrorCode
    Write-Output "DuoInput HID mouse ready: $ready"
    return
}

function Install-DuoMouse {
    $device = @(Get-DuoDevice)
    if (Test-DuoMouse $device) { Write-Output 'DuoInput HID mouse is already installed.'; return }
    if ($device.Count -or (Get-DuoPackage)) {
        if ($App) { exit 11 }
        throw 'Existing DuoMouse installation found. Run Remove before reinstalling.'
    }
    $stage = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) ("DuoMouse-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stage | Out-Null
    try {
        Copy-Item -LiteralPath "$Package\DuoMouse.dll","$Package\DuoMouse.inf" -Destination $stage
        if ($App) {
            Copy-Item -LiteralPath "$Package\DuoMouse.cat" -Destination $stage
        } else {
            # Developer path: generate a new catalog for a freshly built DLL.
            $inf2cat = Join-Path $Tools "bin\$KitVersion\x86\Inf2Cat.exe"
            & $inf2cat /driver:"$stage" /os:10_X64
            if ($LASTEXITCODE) { throw 'Inf2Cat failed.' }
        }
        Add-Type -Path "$PSScriptRoot\Device.cs"
        $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=DuoInput Mouse Local $([guid]::NewGuid())" `
            -CertStoreLocation Cert:\LocalMachine\My -KeyExportPolicy NonExportable -KeyAlgorithm RSA `
            -HashAlgorithm SHA256 -KeyLength 2048 -NotAfter (Get-Date).AddDays(1)
        $id = $cert.Thumbprint
        try {
            $public = [Security.Cryptography.X509Certificates.X509Certificate2]::new($cert.RawData)
            $signed = Set-AuthenticodeSignature -FilePath "$stage\DuoMouse.cat" -Certificate $cert -HashAlgorithm SHA256
            if ($signed.SignerCertificate.Thumbprint -ne $id) { throw 'Catalog signing failed.' }
        } finally {
            # Never trust a certificate while the signing key still exists.
            Remove-Item -LiteralPath "Cert:\LocalMachine\My\$id" -DeleteKey -Force
        }
        $stores = @('Root','TrustedPublisher')
        $attempted = $false
        try {
            try {
                foreach ($name in $stores) {
                    $store = [Security.Cryptography.X509Certificates.X509Store]::new($name,'LocalMachine')
                    try { $store.Open('ReadWrite'); $store.Add($public) } finally { $store.Close() }
                }
                $signature = Get-AuthenticodeSignature "$stage\DuoMouse.cat"
                if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $id) {
                    throw 'Catalog verification failed.'
                }
                $attempted = $true
                $reboot = [DuoMouseDevice]::Install("$stage\DuoMouse.inf")
            } finally {
                foreach ($name in $stores) {
                    $path = "Cert:\LocalMachine\$name\$id"
                    if (Test-Path $path) { Remove-Item -LiteralPath $path -Force -ErrorAction Continue }
                }
                foreach ($name in $stores) {
                    if (Test-Path "Cert:\LocalMachine\$name\$id") { throw "Check temporary certificate $name/$id" }
                }
            }
            if ($reboot) {
                Write-Output 'Restart Windows to finish installing DuoMouse.'
                if ($App) { exit 12 }
                return
            }
            for ($i=0; $i -lt 6; $i++) {
                if (Test-DuoMouse @(Get-DuoDevice)) { Write-Output 'DuoInput HID mouse ready.'; return }
                Start-Sleep -Milliseconds 500
            }
            throw 'HID mouse failed to start.'
        } catch {
            if ($attempted) { Remove-DuoDevice }
            throw
        }
    } finally {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
if (!$admin) { throw 'Run as administrator.' }
if (![Environment]::Is64BitProcess -or [Environment]::OSVersion.Version.Build -lt 19041 -or $env:PROCESSOR_ARCHITECTURE -ne 'AMD64') {
    throw 'Requires x64 PowerShell and Windows 10 build 19041 or later.'
}
$lock = [Threading.Mutex]::new($false, 'Global\DuoInput-Mouse-Setup')
try {
    try { $owned = $lock.WaitOne(0) } catch [Threading.AbandonedMutexException] { $owned = $true }
    if (!$owned) { throw 'Another DuoMouse operation is in progress.' }
    if ($Action -eq 'Remove') { Remove-DuoDevice } else { Install-DuoMouse }
} finally {
    if ($owned) { $lock.ReleaseMutex() }
    $lock.Dispose()
}
