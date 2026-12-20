using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;

namespace IpSwitcher
{
    [DataContract]
    public class Profile
    {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "dhcp")] public bool Dhcp;
        [DataMember(Name = "ip")] public string Ip;
        [DataMember(Name = "mask")] public string Mask;
        [DataMember(Name = "gateway")] public string Gateway;
        [DataMember(Name = "dns")] public string Dns;

        public Profile()
        {
            Name = ""; Ip = ""; Mask = ""; Gateway = ""; Dns = "";
        }
    }

    [DataContract]
    public class Settings
    {
        [DataMember(Name = "adapter")] public string Adapter;
        [DataMember(Name = "profiles")] public List<Profile> Profiles;
        [DataMember(Name = "dark")] public bool Dark;

        public Settings()
        {
            Adapter = "";
            Profiles = new List<Profile>();
        }
    }

    public class AdapterInfo
    {
        public string Name;
        public string Display;
        public string Status;
    }

    public static class Store
    {
        public static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IPSwitcher");
        public static readonly string FilePath = Path.Combine(Dir, "profiles.json");
        public static Settings Data = new Settings();

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                string raw = File.ReadAllText(FilePath, Encoding.UTF8);
                if (raw.Trim().Length == 0) return;
                using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(raw)))
                {
                    var serializer = new DataContractJsonSerializer(typeof(Settings));
                    var loaded = (Settings)serializer.ReadObject(ms);
                    if (loaded != null)
                    {
                        if (loaded.Profiles == null) loaded.Profiles = new List<Profile>();
                        // A null entry in the file used to crash the app at logon.
                        loaded.Profiles.RemoveAll(p => p == null);
                        Data = loaded;
                    }
                }
            }
            catch
            {
                try { File.Copy(FilePath, FilePath + ".bad", true); } catch { }
                Data = new Settings();
            }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var serializer = new DataContractJsonSerializer(typeof(Settings));
                using (var ms = new MemoryStream())
                {
                    serializer.WriteObject(ms, Data);
                    string text = Encoding.UTF8.GetString(ms.ToArray());
                    // Write beside the real file, then swap: a power cut cannot leave
                    // profiles.json half written.
                    string temp = FilePath + ".tmp";
                    File.WriteAllText(temp, text, Encoding.UTF8);
                    try
                    {
                        File.Replace(temp, FilePath, null);
                    }
                    catch (Exception)
                    {
                        File.Copy(temp, FilePath, true);
                        File.Delete(temp);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save profiles: " + ex.Message, "IP Switcher",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    public static class MaskUtil
    {
        public static bool IsQuad(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            if (!Regex.IsMatch(value, @"^[0-9]{1,3}(\.[0-9]{1,3}){3}$")) return false;
            foreach (string part in value.Split('.'))
            {
                if (int.Parse(part) > 255) return false;
            }
            return true;
        }

        public static int ToPrefix(string mask)
        {
            if (!IsQuad(mask)) return -1;
            var binary = new StringBuilder();
            foreach (string part in mask.Split('.'))
            {
                binary.Append(Convert.ToString(int.Parse(part), 2).PadLeft(8, '0'));
            }
            string bits = binary.ToString();
            if (!Regex.IsMatch(bits, "^1*0*$")) return -1;
            return bits.Count(c => c == '1');
        }

        public static string FromPrefix(int prefix)
        {
            if (prefix < 0 || prefix > 32) return "";
            var binary = new string('1', prefix).PadRight(32, '0');
            var parts = new string[4];
            for (int i = 0; i < 4; i++) parts[i] = Convert.ToInt32(binary.Substring(i * 8, 8), 2).ToString();
            return string.Join(".", parts);
        }
    }

    public static class Program
    {
        static Mutex _mutex;

        [STAThread]
        public static void Main()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args.Length > 1 && args[1] == "/selftest")
            {
                bool ok = MaskUtil.IsQuad("255.255.255.0")
                    && MaskUtil.ToPrefix("255.255.255.0") == 24
                    && MaskUtil.ToPrefix("255.255.255.128") == 25
                    && MaskUtil.ToPrefix("255.0.255.0") == -1
                    && MaskUtil.ToPrefix("255.255.255.255") == 32
                    && MaskUtil.FromPrefix(24) == "255.255.255.0"
                    && MaskUtil.FromPrefix(0) == "0.0.0.0"
                    && !MaskUtil.IsQuad("192.168.1.256")
                    && MaskUtil.IsQuad("0.0.0.0")
                    // Non-ASCII digits must be rejected, not thrown on.
                    && !MaskUtil.IsQuad("\u0661.\u0662.\u0663.\u0664");
                Environment.Exit(ok ? 0 : 1);
            }
            if (args.Length > 1 && (args[1] == "/buildtest" || args[1] == "/uitest" || args[1] == "/uitestdark"))
            {
                try
                {
                    var testApp = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    Store.Load();
                    if (args[1] == "/uitestdark") Store.Data.Dark = true;
                    var testUi = new AppUi();
                    testUi.Build(true);
                    if (args[1] != "/buildtest")
                    {
                        testUi.ShowWindow();
                        testUi.AutoClose(20);
                        testApp.Run();
                    }
                }
                catch (Exception ex)
                {
                    try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test.err"), ex.ToString()); } catch { }
                    Environment.Exit(2);
                }
                return;
            }

            if (!IsAdmin())
            {
                StartElevatedCopy();
                return;
            }

            bool created;
            _mutex = new Mutex(true, @"Local\IpSwitcher.Wpf", out created);
            if (!created)
            {
                SignalRunningInstance();
                return;
            }

            Store.Load();
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
            {
                var ui = new AppUi();
                ui.Build(false);
                // A second launch (shortcut, task, Start menu) asks the running copy
                // to show its window instead of doing nothing.
                var listener = new Thread(() =>
                {
                    try { while (show.WaitOne()) ui.ShowWindow(); }
                    catch { }
                });
                listener.IsBackground = true;
                listener.Start();
                app.Run();
            }
        }

        const string ShowEventName = @"Local\IpSwitcher.Show";

        static bool SignalRunningInstance()
        {
            try
            {
                using (var signal = EventWaitHandle.OpenExisting(ShowEventName))
                {
                    signal.Set();
                    return true;
                }
            }
            catch { return false; }
        }

        static void StartElevatedCopy()
        {
            // Already running: just bring its window back.
            if (SignalRunningInstance()) return;
            // The installed startup task already runs with full rights, so asking it to
            // start gives an elevated app with no UAC prompt.
            if (IsInstalledCopy())
            {
                try
                {
                    var info = new ProcessStartInfo("schtasks.exe", "/run /tn \"IP Switcher\"");
                    info.UseShellExecute = false;
                    info.CreateNoWindow = true;
                    info.WindowStyle = ProcessWindowStyle.Hidden;
                    using (var run = Process.Start(info))
                    {
                        if (run.WaitForExit(3000) && run.ExitCode == 0) return;
                    }
                }
                catch { }
            }
            try
            {
                var start = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location);
                start.UseShellExecute = true;
                start.Verb = "runas";
                Process.Start(start);
            }
            catch { }
        }

        static bool IsInstalledCopy()
        {
            string installed = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "IP Switcher");
            string here = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            return string.Equals(here, installed, StringComparison.OrdinalIgnoreCase);
        }

        static bool IsAdmin()
        {
            var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    public static class Net
    {
        public static List<AdapterInfo> Adapters()
        {
            var result = new List<AdapterInfo>();
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                if (ni.OperationalStatus == OperationalStatus.NotPresent) continue;
                var info = new AdapterInfo();
                info.Name = ni.Name;
                info.Display = ni.Name + " - " + ni.Description;
                info.Status = ni.OperationalStatus.ToString();
                result.Add(info);
            }
            result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        static string FirstIPv4(NetworkInterface ni)
        {
            try
            {
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string text = ua.Address.ToString();
                    if (text.StartsWith("169.254.")) continue;
                    return text;
                }
            }
            catch { }
            return "";
        }

        public static void Apply(Profile profile, string adapter)
        {
            if (string.IsNullOrEmpty(adapter)) throw new InvalidOperationException("No network card selected.");
            string output;
            if (profile.Dhcp)
            {
                output = RunNetsh("interface ipv4 set address name=\"" + adapter + "\" source=dhcp");
                if (output != null) throw new Exception(output);
                output = RunNetsh("interface ipv4 set dnsservers name=\"" + adapter + "\" source=dhcp");
                if (output != null) throw new Exception(output);
                return;
            }
            string args = "interface ipv4 set address name=\"" + adapter + "\" source=static address=" + profile.Ip +
                          " mask=" + profile.Mask + (string.IsNullOrEmpty(profile.Gateway) ? " gateway=none" : " gateway=" + profile.Gateway);
            output = RunNetsh(args);
            if (output != null) throw new Exception(output);
            if (!string.IsNullOrEmpty(profile.Dns))
                output = RunNetsh("interface ipv4 set dnsservers name=\"" + adapter + "\" static " + profile.Dns + " primary");
            else
                output = RunNetsh("interface ipv4 set dnsservers name=\"" + adapter + "\" source=dhcp");
            if (output != null) throw new Exception(output);
        }

        static string RunNetsh(string arguments)
        {
            var psi = new ProcessStartInfo("netsh.exe", arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var process = Process.Start(psi))
            {
                // Read both pipes while netsh runs: reading after a timeout could block.
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(15000))
                {
                    try { process.Kill(); } catch { }
                    return "netsh did not answer within 15 seconds.";
                }
                string text = (stdout.Result + stderr.Result).Trim();
                if (process.ExitCode == 0) return null;
                return text.Length > 0 ? text : "netsh failed with exit code " + process.ExitCode + ".";
            }
        }

        public static bool IsDhcp(string adapter)
        {
            if (string.IsNullOrEmpty(adapter)) return false;
            var ni = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Name == adapter);
            if (ni == null) return false;
            try
            {
                var v4 = ni.GetIPProperties().GetIPv4Properties();
                return v4 != null && v4.IsDhcpEnabled;
            }
            catch { return false; }
        }

        public static string CurrentAddress(string adapter)
        {
            if (string.IsNullOrEmpty(adapter)) return "";
            var ni = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Name == adapter);
            return ni == null ? "" : FirstIPv4(ni);
        }
    }
}
