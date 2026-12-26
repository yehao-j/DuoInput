// The root-enumerated HID device needs a devnode before Windows can bind the INF.
// Keep the hardware ID fixed. No caller-supplied hardware IDs or install flags.
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

public static class DuoMouseDevice
{
    const string Hardware = @"ROOT\DuoInputMouse";
    const uint DICD_GENERATE_ID = 1, SPDRP_HARDWAREID = 1, DIF_REGISTERDEVICE = 0x19;
    const uint INSTALLFLAG_NONINTERACTIVE = 4;

    [StructLayout(LayoutKind.Sequential)]
    struct DeviceInfo
    {
        public int size;
        public Guid classGuid;
        public uint devInst;
        public IntPtr reserved;
    }

    [DllImport("setupapi.dll", SetLastError = true)]
    static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid cls, IntPtr parent);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiCreateDeviceInfo(IntPtr set, string name, ref Guid cls, string desc,
        IntPtr parent, uint flags, ref DeviceInfo info);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiSetDeviceRegistryProperty(IntPtr set, ref DeviceInfo info,
        uint property, byte[] data, int length);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiCallClassInstaller(uint function, IntPtr set, ref DeviceInfo info);
    [DllImport("setupapi.dll")]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("newdev.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool UpdateDriverForPlugAndPlayDevices(IntPtr parent, string id,
        string inf, uint flags, out bool reboot);

    public static bool Install(string inf)
    {
        Guid hid = new Guid("745a17a0-74d3-11d0-b6fe-00a0c90f57da");
        IntPtr set = SetupDiCreateDeviceInfoList(ref hid, IntPtr.Zero);
        if (set == new IntPtr(-1)) throw new Win32Exception();
        try
        {
            DeviceInfo info = new DeviceInfo();
            info.size = Marshal.SizeOf(typeof(DeviceInfo));
            if (!SetupDiCreateDeviceInfo(set, "HIDClass", ref hid, null, IntPtr.Zero, DICD_GENERATE_ID, ref info))
                throw new Win32Exception();
            byte[] ids = Encoding.Unicode.GetBytes(Hardware + "\0\0");
            if (!SetupDiSetDeviceRegistryProperty(set, ref info, SPDRP_HARDWAREID, ids, ids.Length))
                throw new Win32Exception();
            if (!SetupDiCallClassInstaller(DIF_REGISTERDEVICE, set, ref info)) throw new Win32Exception();
            bool reboot;
            if (!UpdateDriverForPlugAndPlayDevices(IntPtr.Zero, Hardware, inf, INSTALLFLAG_NONINTERACTIVE, out reboot))
                throw new Win32Exception();
            return reboot;
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }
}
