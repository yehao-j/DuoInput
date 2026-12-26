using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace DuoInput
{
    internal static class VirtualMouse
    {
        // manage.ps1 -App only returns Ready after checking the parent and its HID mouse.
        internal const int Ready = 0, Missing = 10, Incomplete = 11, Restart = 12, Cancelled = 13, Unsupported = 14;

        internal static int Status()
        {
            if (Environment.OSVersion.Version.Build < 19041 ||
                Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") != "AMD64") return Unsupported;
            try { return Run("Status"); }
            catch (Exception e) { Log.W("虚拟鼠标检测失败：" + e.Message); return 1; }
        }

        // Confirm inside the elevated process, including direct command-line invocations.
        internal static int Change(bool install)
        {
            if (!SystemHelper.IsElevated()) return 1;
            string prompt = install
                ? "安装虚拟鼠标？断开最后一只物理鼠标后，Windows 仍可显示原生指针。退出 DuoInput 后设备仍会保留。\n\n这是本机签名的驱动。安装时会临时信任一次性证书，完成后移除。请仅在信任此版本来源时继续。"
                : "卸载 DuoInput 虚拟鼠标并移除驱动包？\n\n请先接回物理鼠标，否则 Windows 可能隐藏指针。";
            if (MessageBox.Show(prompt, "DuoInput 虚拟鼠标", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return Cancelled;
            try { return Run(install ? "Install" : "Remove"); }
            catch (Exception e) { MessageBox.Show(e.Message, "DuoInput 虚拟鼠标"); return 1; }
        }

        static void Extract(string dir, string name)
        {
            using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (FileStream file = new FileStream(Path.Combine(dir, name), FileMode.CreateNew, FileAccess.Write))
            {
                if (resource == null) throw new InvalidDataException("程序缺少 " + name);
                resource.CopyTo(file);
            }
        }

        static int Run(string action)
        {
            // Never run a script or install a driver found next to the downloaded EXE.
            bool admin = SystemHelper.IsElevated();
            string root = admin ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) : Path.GetTempPath();
            string dir = Path.Combine(root, "DuoMouse-" + Guid.NewGuid().ToString("N"));
            if (admin) Paths.EnsureSecureDir(dir);
            else Directory.CreateDirectory(dir);
            try
            {
                Extract(dir, "manage.ps1");
                if (action == "Install")
                    foreach (string name in new[] { "Device.cs", "DuoMouse.inf", "DuoMouse.dll", "DuoMouse.cat" }) Extract(dir, name);

                string psHome = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0");
                var start = new ProcessStartInfo(Path.Combine(psHome, "powershell.exe"),
                    "-NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File .\\manage.ps1 -Action " + action + " -Package . -App");
                start.WorkingDirectory = dir;
                start.UseShellExecute = false;
                start.CreateNoWindow = true;
                start.EnvironmentVariables["PSModulePath"] = Path.Combine(psHome, "Modules");
                start.RedirectStandardError = true;
                using (Process p = Process.Start(start))
                {
                    string error = p.StandardError.ReadToEnd().Trim();
                    p.WaitForExit();
                    if (action == "Status")
                    {
                        if (p.ExitCode != Ready && p.ExitCode != Missing && p.ExitCode != Incomplete)
                            Log.W("虚拟鼠标检测失败，退出码 " + p.ExitCode + " " + error);
                    }
                    else if (p.ExitCode != 0 && p.ExitCode != Incomplete && p.ExitCode != Restart)
                    {
                        string reason = action == "Install" ? "安装未完成。请检查系统是否允许安装本机签名驱动。" : "卸载未完成。请接回物理鼠标后重试。";
                        MessageBox.Show(reason + "\n\n" + error, "DuoInput 虚拟鼠标", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    return p.ExitCode;
                }
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
