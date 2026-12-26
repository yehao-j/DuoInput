# Run in Windows PowerShell 5.1. Mock PnP queries, never change a device or trust store.
$ErrorActionPreference = 'Stop'
function Get-WindowsDriver([switch]$Online) { return $null }
function Get-CimInstance($class, $filter) {
    if ($class -ne 'Win32_PnPEntity') { throw "Unexpected class $class" }
    if ($filter -like '*ROOT*') { return $roots }
    if ($filter -like '*Mouse*') { return $mice }
    throw "Unexpected filter $filter"
}
function Invoke-CimMethod($InputObject, $MethodName, $Arguments) {
    if ($MethodName -ne 'GetDeviceProperties' -or $Arguments.devicePropertyKeys[0] -ne 'DEVPKEY_Device_Parent') {
        throw 'Unexpected device property'
    }
    return @{ ReturnValue = 0; deviceProperties = @{ Data = $InputObject.Parent } }
}
function Check-Status($test, $expected) {
    & "$PSScriptRoot\manage.ps1" -Action Status -App
    if ($LASTEXITCODE -ne $expected) { throw "$test expected $expected got $LASTEXITCODE" }
    Write-Output "OK $test"
}
$root = [pscustomobject]@{ HardwareID = @('ROOT\DuoInputMouse'); DeviceID = 'ROOT\HIDCLASS\0000'; Status = 'OK' }
$hid = [pscustomobject]@{ HardwareID = @('HID\DuoInputMouse','HID_DEVICE'); Parent = $root.DeviceID; Status = 'OK' }
$usb = [pscustomobject]@{ HardwareID = @('HID\USBMouse'); Parent = 'USB\Other'; Status = 'OK' }
$roots = @([pscustomobject]@{ HardwareID = @('ROOT\Other'); Status = 'OK' })
$mice = @($usb)
Check-Status 'physical mouse only' 10
$roots += $root
Check-Status 'missing HID child' 11
$mice += $hid
Check-Status 'physical and virtual' 0
$mice = @($hid)
Check-Status 'virtual only' 0
$hid.Parent = 'ROOT\Other'
Check-Status 'wrong parent' 11
$hid.Parent = $root.DeviceID
$hid.Status = 'Error'
Check-Status 'disabled child' 11
$hid.Status = 'OK'
$root.Status = 'Error'
Check-Status 'disabled parent' 11
$root.Status = 'OK'
$roots += $root
Check-Status 'duplicates' 11
