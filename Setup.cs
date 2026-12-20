using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace IpSwitcherSetup
{
    static class Program
    {
        static readonly string InstallDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "IP Switcher");
        static readonly string AppExe = Path.Combine(InstallDir, "IPSwitcher.exe");
        static readonly string SetupExe = Path.Combine(InstallDir, "IPSwitcher-Setup.exe");
        static readonly string LinkPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), @"Programs\IP Switcher.lnk");
        const string TaskName = "IP Switcher";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\IpSwitcher";

        static Form _form;
        static Label _status;
        static Button _action;
        static bool _uninstall;
        static bool _finished;

        [STAThread]
        static void Main(string[] args)
        {
            _uninstall = args.Length > 0 && args[0].Equals("/uninstall", StringComparison.OrdinalIgnoreCase);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            BuildUi();
            Application.Run(_form);
        }

        static void BuildUi()
        {
            _form = new Form();
            _form.Text = _uninstall ? "Remove IP Switcher" : "IP Switcher Setup";
            _form.ClientSize = new Size(470, 300);
            _form.FormBorderStyle = FormBorderStyle.FixedSingle;
            _form.MaximizeBox = false;
            _form.MinimizeBox = false;
            _form.StartPosition = FormStartPosition.CenterScreen;
            _form.BackColor = Color.FromArgb(244, 245, 247);
            _form.Font = new Font("Segoe UI", 9f);
            try { _form.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var title = new Label();
            title.Text = _uninstall ? "Remove IP Switcher" : "IP Switcher";
            title.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(27, 27, 31);
            title.AutoSize = true;
            title.Location = new Point(26, 22);
            _form.Controls.Add(title);

            var sub = new Label();
            sub.Text = _uninstall
                ? "Removes the app, its Start menu shortcut\nand its Windows startup entry."
                : "Installs for all users.\nStarts with Windows for this user; rights are needed once, now.";
            sub.ForeColor = Color.FromArgb(107, 107, 107);
            sub.AutoSize = false;
            sub.Location = new Point(28, 60);
            sub.Size = new Size(414, 40);
            _form.Controls.Add(sub);

            var card = new Panel();
            card.Location = new Point(26, 116);
            card.Size = new Size(418, 76);
            card.BackColor = Color.White;
            card.BorderStyle = BorderStyle.FixedSingle;
            _form.Controls.Add(card);

            var line1 = new Label();
            line1.Text = _uninstall
                ? "Your profiles stay in %APPDATA%\\IPSwitcher."
                : "Folder:  " + InstallDir;
            line1.Location = new Point(12, 12);
            line1.AutoSize = true;
            line1.ForeColor = Color.FromArgb(55, 55, 60);
            card.Controls.Add(line1);

            var line2 = new Label();
            line2.Text = _uninstall
                ? "The app stops and will not start with Windows anymore."
                : "Starts with Windows, already elevated: no prompt at logon.";
            line2.Location = new Point(12, 40);
            line2.AutoSize = true;
            line2.ForeColor = Color.FromArgb(107, 107, 107);
            card.Controls.Add(line2);

            _status = new Label();
            _status.Location = new Point(28, 206);
            _status.Size = new Size(414, 36);
            _status.ForeColor = Color.FromArgb(107, 107, 107);
            _form.Controls.Add(_status);

            _action = new Button();
            _action.Text = _uninstall ? "Remove" : "Install";
            _action.Size = new Size(112, 34);
            _action.Location = new Point(332, 246);
            _action.FlatStyle = FlatStyle.Flat;
            _action.FlatAppearance.BorderSize = 0;
            _action.BackColor = Color.FromArgb(15, 108, 189);
            _action.ForeColor = Color.White;
            _action.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _action.Cursor = Cursors.Hand;
            _action.Click += ActionClicked;
            _action.MouseEnter += delegate { if (_action.Enabled) _action.BackColor = Color.FromArgb(17, 94, 163); };
            _action.MouseLeave += delegate { _action.BackColor = Color.FromArgb(15, 108, 189); };
            _form.Controls.Add(_action);
            _form.AcceptButton = _action;
        }

        static void ActionClicked(object sender, EventArgs e)
        {
            if (_finished)
            {
                _form.Close();
                return;
            }
            _action.Enabled = false;
            _status.ForeColor = Color.FromArgb(107, 107, 107);
            _status.Text = _uninstall ? "Removing..." : "Installing...";
            Application.DoEvents();
            try
            {
                if (_uninstall)
                {
                    Remove();
                    _status.ForeColor = Color.FromArgb(16, 124, 16);
                    _status.Text = "Removed. This window can be closed.";
                }
                else
                {
                    Install();
                    _status.ForeColor = Color.FromArgb(16, 124, 16);
                    _status.Text = "Installed. IP Switcher is in the notification area.";
                }
                _finished = true;
                _action.Text = "Close";
                _action.Enabled = true;
            }
            catch (Exception ex)
            {
                _status.ForeColor = Color.FromArgb(196, 43, 28);
                _status.Text = "Failed. See the message.";
                _action.Text = "Try again";
                _action.Enabled = true;
                MessageBox.Show(_form, ex.Message, "IP Switcher Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        static void Install()
        {
            KillApp();
            Directory.CreateDirectory(InstallDir);
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.exe"))
            {
                if (source == null) throw new Exception("The application payload is missing.");
                using (var target = File.Create(AppExe)) { source.CopyTo(target); }
            }
            if (!PathsEqual(Application.ExecutablePath, SetupExe))
                File.Copy(Application.ExecutablePath, SetupExe, true);
            CreateShortcut();
            RegisterUninstallEntry();
            RegisterStartupTask();
            Run("schtasks.exe", "/run /tn \"" + TaskName + "\"");
        }

        // `schtasks /create` inherits "don't start on battery", so on a laptop the task
        // silently never runs at logon. Registering the XML keeps it power-agnostic.
        static void RegisterStartupTask()
        {
            string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Description>Starts IP Switcher with administrator rights at logon.</Description></RegistrationInfo>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId>" +
                "<LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>" +
                "<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
                "<StartWhenAvailable>true</StartWhenAvailable>" +
                "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>" +
                "<AllowStartOnDemand>true</AllowStartOnDemand>" +
                "<RunOnlyIfIdle>false</RunOnlyIfIdle>" +
                "<Enabled>true</Enabled></Settings>\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><Delay>PT10S</Delay></LogonTrigger></Triggers>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>\"" + AppExe + "\"</Command></Exec></Actions>\r\n" +
                "</Task>";
            string path = Path.Combine(Path.GetTempPath(), "ipswitcher-task.xml");
            File.WriteAllText(path, xml, System.Text.Encoding.Unicode);
            var created = Run("schtasks.exe", "/create /tn \"" + TaskName + "\" /xml \"" + path + "\" /f");
            try { File.Delete(path); } catch { }
            if (created.Code != 0)
                throw new Exception("Could not register the Windows startup task. schtasks said:\n\n" + created.Output);
        }

        static void Remove()
        {
            KillApp();
            Run("schtasks.exe", "/delete /tn \"" + TaskName + "\" /f");
            try { File.Delete(LinkPath); } catch { }
            try { Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false); } catch { }
            if (Directory.Exists(InstallDir))
            {
                foreach (string file in Directory.GetFiles(InstallDir))
                {
                    if (!PathsEqual(file, SetupExe)) { try { File.Delete(file); } catch { } }
                }
            }
            RemoveInstallDirLater();
        }

        // The uninstaller runs from this folder, so its own file stays locked while its
        // window is open. Retry instead of failing once: rmdir succeeds as soon as the
        // user closes it.
        static void RemoveInstallDirLater()
        {
            // A batch file instead of "cmd /c for ...": the one-line loop form is easy to
            // mis-quote and then exits without retrying at all.
            string path = Path.Combine(Path.GetTempPath(), "ipswitcher-uninstall.cmd");
            File.WriteAllText(path,
                "@echo off\r\n" +
                "set /a n=0\r\n" +
                ":loop\r\n" +
                "rmdir /s /q \"" + InstallDir + "\" 2>nul\r\n" +
                "if not exist \"" + InstallDir + "\" goto done\r\n" +
                "set /a n=n+1\r\n" +
                "if %n% geq 120 goto done\r\n" +
                "ping -n 2 127.0.0.1 >nul\r\n" +
                "goto loop\r\n" +
                ":done\r\n" +
                "exit /b 0\r\n",
                System.Text.Encoding.ASCII);
            RunShell("cmd.exe", "/c \"" + path + "\"");
        }

        static void KillApp()
        {
            Run("taskkill.exe", "/f /im IPSwitcher.exe");
        }

        static void CreateShortcut()
        {
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            object link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { LinkPath });
            link.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { AppExe });
            link.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { InstallDir });
            link.GetType().InvokeMember("IconLocation", BindingFlags.SetProperty, null, link, new object[] { AppExe + ",0" });
            link.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            if (Marshal.IsComObject(link)) Marshal.ReleaseComObject(link);
            if (Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
        }

        static void RegisterUninstallEntry()
        {
            using (var key = Registry.LocalMachine.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", "IP Switcher");
                key.SetValue("DisplayVersion", "1.0");
                key.SetValue("Publisher", "IP Switcher");
                key.SetValue("InstallLocation", InstallDir);
                key.SetValue("DisplayIcon", AppExe + ",0");
                key.SetValue("UninstallString", "\"" + SetupExe + "\" /uninstall");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", (int)(new FileInfo(AppExe).Length / 1024), RegistryValueKind.DWord);
            }
        }

        struct Result
        {
            public int Code;
            public string Output;
        }

        static Result Run(string file, string arguments)
        {
            var result = new Result();
            try
            {
                var info = new ProcessStartInfo(file, arguments);
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.RedirectStandardOutput = true;
                info.RedirectStandardError = true;
                using (var process = Process.Start(info))
                {
                    result.Output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
                    process.WaitForExit(20000);
                    result.Code = process.ExitCode;
                }
            }
            catch (Exception ex)
            {
                result.Code = -1;
                result.Output = ex.Message;
            }
            return result;
        }

        static void RunShell(string file, string arguments)
        {
            try
            {
                var info = new ProcessStartInfo(file, arguments);
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                Process.Start(info);
            }
            catch { }
        }

        static bool PathsEqual(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }
    }
}
