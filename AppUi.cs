using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WPath = System.Windows.Shapes.Path;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace IpSwitcher
{
    public class OctetRow
    {
        public TextBox[] Boxes;

        public bool Empty { get { return Boxes.All(b => b.Text.Length == 0); } }
        public bool Complete { get { return Boxes.All(b => b.Text.Length > 0); } }
        public string Value { get { return Empty ? "" : string.Join(".", Boxes.Select(b => b.Text)); } }
    }

    public class AppUi
    {
        const string NewItem = "+ New profile...";

        Window _win;
        ComboBox _cmbAdapter;
        ComboBox _cmbProfile;
        TextBox _tbName;
        CheckBox _chkDhcp;
        OctetRow _ip, _mask, _gw, _dns;
        TextBlock _lblProfile, _txtStatus;
        Button _btnSave, _btnApply, _btnDelete;
        ToggleButton _tglDark;
        WPath _icoSun, _icoMoon;
        WinForms.NotifyIcon _tray;
        ContextMenu _menu;
        DispatcherTimer _menuWatch;
        List<AdapterInfo> _adapters = new List<AdapterInfo>();
        readonly Dictionary<TextBox, OctetRow> _map = new Dictionary<TextBox, OctetRow>();

        bool _suppress;
        bool _newMode;
        bool _exiting;
        bool _dark;
        string _currentProfile;
        string _cancelBack;

        public void Build(bool headless)
        {
            string xaml;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("IPSwitcher.UI.xaml"))
            using (var reader = new StreamReader(stream))
            {
                xaml = reader.ReadToEnd();
            }
            _win = (Window)XamlReader.Parse(xaml);
            _win.Icon = MakeIconSource();
            _win.Closing += WindowClosing;
            if (headless) { _win.Left = 60; _win.Top = 60; _win.Topmost = true; }
            if (headless && Store.Data.Profiles.Count == 0)
            {
                Store.Data.Profiles.Add(new Profile { Name = "Example LAN", Ip = "192.168.10.20", Mask = "255.255.255.0", Gateway = "192.168.10.1" });
            }

            _cmbAdapter = (ComboBox)_win.FindName("CmbAdapter");
            _cmbProfile = (ComboBox)_win.FindName("CmbProfile");
            _tbName = (TextBox)_win.FindName("TbName");
            _chkDhcp = (CheckBox)_win.FindName("ChkDhcp");
            _lblProfile = (TextBlock)_win.FindName("LblProfile");
            _txtStatus = (TextBlock)_win.FindName("TxtStatus");
            _btnSave = (Button)_win.FindName("BtnSave");
            _btnApply = (Button)_win.FindName("BtnApply");
            _btnDelete = (Button)_win.FindName("BtnDelete");
            _tglDark = (ToggleButton)_win.FindName("TglDark");
            _icoSun = (WPath)_win.FindName("IcoSun");
            _icoMoon = (WPath)_win.FindName("IcoMoon");

            _ip = Row("Ip1", "Ip2", "Ip3", "Ip4");
            _mask = Row("Mk1", "Mk2", "Mk3", "Mk4");
            _gw = Row("Gw1", "Gw2", "Gw3", "Gw4");
            _dns = Row("Dn1", "Dn2", "Dn3", "Dn4");

            _cmbAdapter.SelectionChanged += AdapterChanged;
            _cmbProfile.SelectionChanged += ProfileChanged;
            _tbName.KeyDown += NameKeyDown;
            _chkDhcp.Checked += DhcpChanged;
            _chkDhcp.Unchecked += DhcpChanged;
            _btnSave.Click += SaveClicked;
            _btnApply.Click += ApplyClicked;
            _btnDelete.Click += DeleteClicked;
            _ip.Boxes[3].LostFocus += IpLeaving;

            _tglDark.Click += DarkToggled;
            _win.SourceInitialized += (s, e) => SetTitleBarDark(_dark);
            _win.ContentRendered += (s, e) => SetTitleBarDark(_dark);
            _win.Loaded += (s, e) =>
            {
                SetTitleBarDark(_dark);
                var timer = new DispatcherTimer();
                timer.Interval = TimeSpan.FromMilliseconds(600);
                timer.Tick += (t, a) => { timer.Stop(); SetTitleBarDark(_dark); };
                timer.Start();
            };
            ApplyTheme(Store.Data.Dark);

            CreateTray();
            FillAdapters(Store.Data.Adapter);
            RebuildProfiles(null);
            UpdateTrayMenu();
            UpdateTrayText();

            if (!headless && Store.Data.Profiles.Count == 0) ShowWindow();
        }

        public void AutoClose(int seconds)
        {
            var timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(seconds);
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                _exiting = true;
                Application.Current.Shutdown();
            };
            timer.Start();
        }

        OctetRow Row(params string[] names)
        {
            var row = new OctetRow();
            row.Boxes = names.Select(n => (TextBox)_win.FindName(n)).ToArray();
            for (int i = 0; i < row.Boxes.Length; i++)
            {
                var box = row.Boxes[i];
                _map[box] = row;
                box.TextChanged += BoxTextChanged;
                box.KeyDown += BoxKeyDown;
                box.GotFocus += (s, e) => ((TextBox)s).SelectAll();
            }
            return row;
        }

        // ---------- octet boxes ----------

        void BoxTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppress) return;
            var box = (TextBox)sender;
            var row = _map[box];
            int index = Array.IndexOf(row.Boxes, box);
            // ASCII digits only: char.IsDigit also accepts digits that int.Parse throws on.
            string clean = new string(box.Text.Where(c => c >= '0' && c <= '9').ToArray());
            if (clean.Length > 3) clean = clean.Substring(0, 3);
            if (clean != box.Text)
            {
                _suppress = true;
                box.Text = clean;
                box.CaretIndex = clean.Length;
                _suppress = false;
            }
            if (clean.Length == 3 && index < 3)
            {
                row.Boxes[index + 1].Focus();
                row.Boxes[index + 1].SelectAll();
            }
        }

        void BoxKeyDown(object sender, KeyEventArgs e)
        {
            var box = (TextBox)sender;
            var row = _map[box];
            int index = Array.IndexOf(row.Boxes, box);
            int last = row.Boxes.Length - 1;
            if (e.Key == Key.OemPeriod || e.Key == Key.Decimal)
            {
                e.Handled = true;
                if (index < last) row.Boxes[index + 1].Focus();
            }
            else if (e.Key == Key.Up) { e.Handled = true; Nudge(box, 1); }
            else if (e.Key == Key.Down) { e.Handled = true; Nudge(box, -1); }
            else if (e.Key == Key.Left && box.CaretIndex == 0 && index > 0) { e.Handled = true; row.Boxes[index - 1].Focus(); row.Boxes[index - 1].CaretIndex = row.Boxes[index - 1].Text.Length; }
            else if (e.Key == Key.Right && box.CaretIndex == box.Text.Length && index < last) { e.Handled = true; row.Boxes[index + 1].Focus(); }
            else if (e.Key == Key.Back && box.Text.Length == 0 && index > 0) { e.Handled = true; row.Boxes[index - 1].Focus(); }
        }

        void Nudge(TextBox box, int delta)
        {
            int value = 0;
            int.TryParse(box.Text, out value);
            value = Math.Min(255, Math.Max(0, value + delta));
            _suppress = true;
            box.Text = value.ToString();
            box.CaretIndex = box.Text.Length;
            _suppress = false;
        }

        void SetRow(OctetRow row, string value)
        {
            string[] parts = string.IsNullOrEmpty(value) ? new string[0] : value.Split('.');
            _suppress = true;
            for (int i = 0; i < row.Boxes.Length; i++)
                row.Boxes[i].Text = i < parts.Length ? parts[i] : "";
            _suppress = false;
        }

        void ClearRows()
        {
            SetRow(_ip, ""); SetRow(_mask, ""); SetRow(_gw, ""); SetRow(_dns, "");
        }

        void IpLeaving(object sender, RoutedEventArgs e)
        {
            FillDefaultMask();
        }

        void FillDefaultMask()
        {
            if (_chkDhcp.IsChecked == true) return;
            if (!_mask.Empty || !_ip.Complete) return;
            SetRow(_mask, "255.255.255.0");
        }

        // ---------- adapters and profiles ----------

        void FillAdapters(string selectName)
        {
            _adapters = Net.Adapters();
            _suppress = true;
            _cmbAdapter.Items.Clear();
            foreach (var adapter in _adapters) _cmbAdapter.Items.Add(adapter.Display);
            int index = _adapters.FindIndex(a => a.Name == selectName);
            if (index < 0) index = _adapters.FindIndex(a => a.Status == "Up");
            if (index < 0 && _adapters.Count > 0) index = 0;
            if (index >= 0)
            {
                _cmbAdapter.SelectedIndex = index;
                Store.Data.Adapter = _adapters[index].Name;
            }
            _suppress = false;
        }

        void AdapterChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppress || _cmbAdapter.SelectedIndex < 0) return;
            Store.Data.Adapter = _adapters[_cmbAdapter.SelectedIndex].Name;
            Store.Save();
            UpdateTrayText();
            UpdateTrayMenu();
        }

        void RebuildProfiles(string selectName)
        {
            _suppress = true;
            _cmbProfile.Items.Clear();
            foreach (var profile in Store.Data.Profiles) _cmbProfile.Items.Add(profile.Name);
            _cmbProfile.Items.Add(NewItem);
            int index = string.IsNullOrEmpty(selectName) ? -1 : Store.Data.Profiles.FindIndex(p => p.Name == selectName);
            if (index < 0 && Store.Data.Profiles.Count > 0) index = 0;
            if (index >= 0) _cmbProfile.SelectedIndex = index;
            _suppress = false;

            if (index >= 0) ShowProfile(Store.Data.Profiles[index].Name);
            else if (Store.Data.Profiles.Count == 0) EnterNewMode();
        }

        void ProfileChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppress) return;
            string item = _cmbProfile.SelectedItem as string;
            if (string.IsNullOrEmpty(item)) return;
            if (item == NewItem)
            {
                _suppress = true;
                _cmbProfile.SelectedIndex = Store.Data.Profiles.FindIndex(p => p.Name == _currentProfile);
                _suppress = false;
                EnterNewMode();
                return;
            }
            ShowProfile(item);
        }

        void ShowProfile(string name)
        {
            var profile = Store.Data.Profiles.FirstOrDefault(p => p.Name == name);
            if (profile == null) return;
            _currentProfile = profile.Name;
            _suppress = true;
            _chkDhcp.IsChecked = profile.Dhcp;
            SetRow(_ip, profile.Ip); SetRow(_mask, profile.Mask);
            SetRow(_gw, profile.Gateway); SetRow(_dns, profile.Dns);
            _suppress = false;
            SetFieldsEnabled(!profile.Dhcp);
            _btnApply.IsEnabled = true;
            Status("Profile '" + profile.Name + "' loaded.", "Subtle");
        }

        void EnterNewMode()
        {
            _newMode = true;
            _cancelBack = _currentProfile;
            _currentProfile = null;
            _lblProfile.Text = "NEW PROFILE NAME";
            _cmbProfile.Visibility = Visibility.Collapsed;
            _tbName.Text = "";
            _tbName.Visibility = Visibility.Visible;
            _tbName.Focus();
            _chkDhcp.IsChecked = false;
            ClearRows();
            _btnDelete.Content = "Cancel";
            _btnApply.IsEnabled = false;
            Status("Type a name, fill the address, then Save.", "Subtle");
        }

        void ExitNewMode()
        {
            _newMode = false;
            _tbName.Visibility = Visibility.Collapsed;
            _cmbProfile.Visibility = Visibility.Visible;
            _lblProfile.Text = "PROFILE";
            _btnDelete.Content = "Delete profile";
            _btnApply.IsEnabled = _currentProfile != null;
        }

        void CancelNewMode()
        {
            string back = _cancelBack;
            ExitNewMode();
            _currentProfile = null;
            RebuildProfiles(back);
        }

        void NameKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; CancelNewMode(); }
        }

        void DhcpChanged(object sender, RoutedEventArgs e)
        {
            if (_suppress) return;
            SetFieldsEnabled(_chkDhcp.IsChecked != true);
        }

        void SetFieldsEnabled(bool enabled)
        {
            foreach (var row in new[] { _ip, _mask, _gw, _dns })
                foreach (var box in row.Boxes) box.IsEnabled = enabled;
        }

        // ---------- save / apply / delete ----------

        Profile Editor()
        {
            var p = new Profile();
            p.Name = _newMode ? _tbName.Text.Trim() : _currentProfile;
            p.Dhcp = _chkDhcp.IsChecked == true;
            if (!p.Dhcp)
            {
                p.Ip = _ip.Value; p.Mask = _mask.Value; p.Gateway = _gw.Value; p.Dns = _dns.Value;
            }
            return p;
        }

        bool Valid(Profile p)
        {
            if (p.Dhcp) return true;
            if (!MaskUtil.IsQuad(p.Ip))
            { MessageBox.Show("Enter a complete IP address (four numbers).", "IP address", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
            if (!MaskUtil.IsQuad(p.Mask) || MaskUtil.ToPrefix(p.Mask) < 0)
            { MessageBox.Show("Enter a valid subnet mask, for example 255.255.255.0.", "Subnet mask", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
            if (!string.IsNullOrEmpty(p.Gateway) && !MaskUtil.IsQuad(p.Gateway))
            { MessageBox.Show("Gateway is incomplete. Fill all four boxes or leave it empty.", "Gateway", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
            if (!string.IsNullOrEmpty(p.Dns) && !MaskUtil.IsQuad(p.Dns))
            { MessageBox.Show("DNS is incomplete. Fill all four boxes or leave it empty.", "DNS", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
            return true;
        }

        void SaveClicked(object sender, RoutedEventArgs e)
        {
            FillDefaultMask();
            var p = Editor();
            if (_newMode)
            {
                if (string.IsNullOrEmpty(p.Name))
                {
                    _tbName.Focus();
                    System.Media.SystemSounds.Beep.Play();
                    Status("Give the profile a name first.", "Error");
                    return;
                }
                if (!Valid(p)) return;
                var existing = Store.Data.Profiles.FirstOrDefault(x => x.Name == p.Name);
                if (existing != null)
                {
                    var answer = MessageBox.Show("A profile named '" + p.Name + "' already exists. Replace it?",
                        "Replace profile", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (answer != MessageBoxResult.Yes) return;
                    Store.Data.Profiles.Remove(existing);
                }
                Store.Data.Profiles.Add(p);
                Store.Save();
                ExitNewMode();
                RebuildProfiles(p.Name);
                Status("Saved '" + p.Name + "'.", "Success");
                UpdateTrayMenu();
                UpdateTrayText();
                return;
            }
            if (string.IsNullOrEmpty(_currentProfile)) return;
            if (!Valid(p)) return;
            CopyValues(p);
            Store.Save();
            Status("Saved '" + p.Name + "'.", "Success");
            UpdateTrayMenu();
        }

        void ApplyClicked(object sender, RoutedEventArgs e)
        {
            if (_newMode || string.IsNullOrEmpty(_currentProfile)) return;
            FillDefaultMask();
            var p = Editor();
            if (!Valid(p)) return;
            try
            {
                Net.Apply(p, Store.Data.Adapter);
                CopyValues(p);
                Store.Save();
                Status("Applied '" + p.Name + "' to " + Store.Data.Adapter + ".", "Success");
                UpdateTrayMenu();
                UpdateTrayText();
            }
            catch (Exception ex)
            {
                Status(ex.Message, "Error");
                MessageBox.Show(ex.Message, "Apply failed", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        void CopyValues(Profile source)
        {
            var target = Store.Data.Profiles.FirstOrDefault(p => p.Name == source.Name);
            if (target == null) return;
            target.Dhcp = source.Dhcp; target.Ip = source.Ip; target.Mask = source.Mask;
            target.Gateway = source.Gateway; target.Dns = source.Dns;
        }

        void DeleteClicked(object sender, RoutedEventArgs e)
        {
            if (_newMode) { CancelNewMode(); return; }
            if (string.IsNullOrEmpty(_currentProfile)) return;
            var answer = MessageBox.Show("Delete profile '" + _currentProfile + "'?", "Delete profile",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
            Store.Data.Profiles.RemoveAll(p => p.Name == _currentProfile);
            Store.Save();
            _currentProfile = null;
            RebuildProfiles(null);
            UpdateTrayMenu();
            Status("Profile deleted.", "Subtle");
        }

        void Status(string text, string tone)
        {
            _txtStatus.Text = text;
            _txtStatus.SetResourceReference(TextBlock.ForegroundProperty, tone);
        }

        // ---------- theme ----------

        void DarkToggled(object sender, RoutedEventArgs e)
        {
            bool dark = _tglDark.IsChecked == true;
            ApplyTheme(dark);
            Store.Data.Dark = dark;
            Store.Save();
        }

        void ApplyTheme(bool dark)
        {
            _dark = dark;
            var res = _win.Resources;
            Theme(res, "WindowBg", dark ? "#1E1F22" : "#F4F5F7");
            Theme(res, "Text", dark ? "#E8E8EA" : "#1B1B1F");
            Theme(res, "Subtle", dark ? "#A6A6AC" : "#6B6B6B");
            Theme(res, "Label", dark ? "#9B9BA1" : "#616161");
            Theme(res, "CardBg", dark ? "#26272B" : "#FFFFFF");
            Theme(res, "CardBorder", dark ? "#35363B" : "#E4E5E7");
            Theme(res, "Border", dark ? "#3C3D42" : "#DCDCDC");
            Theme(res, "BorderHover", dark ? "#56575D" : "#B9B9B9");
            Theme(res, "InputBg", dark ? "#202124" : "#FFFFFF");
            Theme(res, "InputDisabledBg", dark ? "#2B2C30" : "#F0F1F3");
            Theme(res, "InputDisabledText", dark ? "#6F7076" : "#9A9A9A");
            Theme(res, "Focus", dark ? "#4CA0E0" : "#0F6CBD");
            Theme(res, "Accent", dark ? "#2B88D8" : "#0F6CBD");
            Theme(res, "AccentHover", dark ? "#3C96E6" : "#115EA3");
            Theme(res, "AccentPressed", dark ? "#1F6FB2" : "#0C4C85");
            Theme(res, "ButtonBg", dark ? "#2C2D31" : "#FFFFFF");
            Theme(res, "ButtonText", dark ? "#E8E8EA" : "#1B1B1F");
            Theme(res, "ButtonBorder", dark ? "#3C3D42" : "#DADADA");
            Theme(res, "ButtonHover", dark ? "#35363B" : "#F1F2F4");
            Theme(res, "ButtonPressed", dark ? "#3E3F45" : "#E7E9EC");
            Theme(res, "Link", dark ? "#A6A6AC" : "#5F6368");
            Theme(res, "LinkHover", dark ? "#60CDFF" : "#0F6CBD");
            Theme(res, "ItemHover", dark ? "#303136" : "#EEF4FB");
            Theme(res, "ItemSelected", dark ? "#383A40" : "#E2EEFA");
            Theme(res, "Dot", dark ? "#74757B" : "#8A8A8A");
            Theme(res, "PopupBg", dark ? "#26272B" : "#FFFFFF");
            Theme(res, "Success", dark ? "#6CCB5F" : "#107C10");
            Theme(res, "Error", dark ? "#FF7B72" : "#C42B1C");
            _icoSun.Visibility = dark ? Visibility.Visible : Visibility.Collapsed;
            _icoMoon.Visibility = dark ? Visibility.Collapsed : Visibility.Visible;
            _tglDark.ToolTip = dark ? "Light mode" : "Dark mode";
            _tglDark.IsChecked = dark;
            SetTitleBarDark(dark);
            ApplyMenuTheme();
        }

        static void Theme(ResourceDictionary res, string key, string hex)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze();
            res[key] = brush;
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out POINT point);

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int key);

        void SetTitleBarDark(bool dark)
        {
            var handle = new WindowInteropHelper(_win).Handle;
            if (handle == IntPtr.Zero) return;
            int caption = dark ? ColorRef(0x1E, 0x1F, 0x22) : ColorRef(0xF4, 0xF5, 0xF7);
            int text = dark ? ColorRef(0xE8, 0xE8, 0xEA) : ColorRef(0x1B, 0x1B, 0x1F);
            int border = dark ? ColorRef(0x35, 0x36, 0x3B) : ColorRef(0xDC, 0xDC, 0xDC);
            if (DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int)) == 0)
            {
                DwmSetWindowAttribute(handle, 36, ref text, sizeof(int));
                DwmSetWindowAttribute(handle, 34, ref border, sizeof(int));
            }
            else
            {
                int value = dark ? 1 : 0;
                if (DwmSetWindowAttribute(handle, 20, ref value, sizeof(int)) != 0)
                    DwmSetWindowAttribute(handle, 19, ref value, sizeof(int));
            }
        }

        static int ColorRef(int r, int g, int b)
        {
            return r | (g << 8) | (b << 16);
        }

        // ---------- tray ----------

        void CreateTray()
        {
            _tray = new WinForms.NotifyIcon();
            _tray.Icon = MakeIcon();
            _tray.Text = "IP Switcher";

            // A WPF ContextMenu closes by itself when you click elsewhere; the WinForms
            // one expects a WinForms message loop and stays open in this app.
            _menu = new ContextMenu();
            _menu.Style = (Style)_win.Resources["TrayMenu"];
            _menu.Placement = PlacementMode.MousePoint;
            ApplyMenuTheme();

            _tray.MouseClick += (s, e) =>
            {
                if (e.Button != WinForms.MouseButtons.Left && e.Button != WinForms.MouseButtons.Right) return;
                UpdateTrayMenu();
                _menu.IsOpen = false;   // re-open at the cursor even when already shown
                _menu.IsOpen = true;
                WatchMenuDismiss();
            };
            _tray.Visible = true;
        }

        // With no owner window the popup never learns that the click went elsewhere,
        // so the outside click is watched here and the menu closes on it.
        void WatchMenuDismiss()
        {
            if (_menuWatch != null) { _menuWatch.Stop(); _menuWatch = null; }
            // The click that opened the menu is still "pending" in the key state;
            // forget it, otherwise the menu closes on the click that opened it.
            GetAsyncKeyState(0x01);
            GetAsyncKeyState(0x02);
            _menuWatch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            _menuWatch.Tick += (s, e) =>
            {
                if (!_menu.IsOpen) { _menuWatch.Stop(); return; }
                if (_menu.ActualWidth <= 0 || _menu.ActualHeight <= 0) return;   // still laying out
                // Low bit catches a press that started and ended between two ticks.
                if ((GetAsyncKeyState(0x01) & 0x8001) == 0 && (GetAsyncKeyState(0x02) & 0x8001) == 0) return;
                POINT cursor;
                if (!GetCursorPos(out cursor)) return;
                var origin = _menu.PointToScreen(new Point(0, 0));
                // PointToScreen and GetCursorPos are device pixels, ActualWidth is DIPs.
                double scaleX = 1, scaleY = 1;
                var source = PresentationSource.FromVisual(_menu);
                if (source != null && source.CompositionTarget != null)
                {
                    scaleX = source.CompositionTarget.TransformToDevice.M11;
                    scaleY = source.CompositionTarget.TransformToDevice.M22;
                }
                var bounds = new Rect(origin, new Size(_menu.ActualWidth * scaleX, _menu.ActualHeight * scaleY));
                if (!bounds.Contains(new Point(cursor.X, cursor.Y))) _menu.IsOpen = false;
            };
            _menuWatch.Start();
        }

        void ApplyMenuTheme()
        {
            if (_menu == null) return;
            var res = _menu.Resources;
            Theme(res, "PopupBg", _dark ? "#26272B" : "#FFFFFF");
            Theme(res, "CardBorder", _dark ? "#35363B" : "#E4E5E7");
            Theme(res, "Text", _dark ? "#E8E8EA" : "#1B1B1F");
            Theme(res, "ItemHover", _dark ? "#303136" : "#EEF4FB");
            Theme(res, "InputDisabledText", _dark ? "#6F7076" : "#9A9A9A");
            Theme(res, "Accent", _dark ? "#2B88D8" : "#0F6CBD");
        }

        static System.Drawing.Icon MakeIcon()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
            {
                if (stream != null) return new System.Drawing.Icon(stream);
            }
            return System.Drawing.SystemIcons.Application;
        }

        static ImageSource MakeIconSource()
        {
            using (var icon = MakeIcon())
                return Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        }

        void UpdateTrayMenu()
        {
            if (_menu == null) return;
            _menu.Items.Clear();
            var itemStyle = (Style)_win.Resources["TrayMenuItem"];
            string current = Net.CurrentAddress(Store.Data.Adapter);
            bool dhcp = Net.IsDhcp(Store.Data.Adapter);
            foreach (var profile in Store.Data.Profiles)
            {
                var item = new MenuItem();
                item.Header = profile.Name;
                item.Style = itemStyle;
                item.IsChecked = profile.Dhcp ? dhcp : (!string.IsNullOrEmpty(current) && profile.Ip == current);
                item.Tag = profile.Name;
                item.ToolTip = profile.Dhcp ? "Automatic (DHCP)" : profile.Ip + " / " + profile.Mask;
                item.Click += (s, e) => ApplyFromTray((string)((MenuItem)s).Tag);
                _menu.Items.Add(item);
            }
            _menu.Items.Add(new Separator { Style = (Style)_win.Resources["TraySeparator"] });
            var manage = new MenuItem();
            manage.Header = "Manage / new profile...";
            manage.Style = itemStyle;
            manage.Click += (s, e) => ShowWindow();
            _menu.Items.Add(manage);
            var exit = new MenuItem();
            exit.Header = "Exit";
            exit.Style = itemStyle;
            exit.Click += (s, e) => ExitApp();
            _menu.Items.Add(exit);
        }

        void UpdateTrayText()
        {
            string address = Net.CurrentAddress(Store.Data.Adapter);
            string text = "IP Switcher - " + (string.IsNullOrEmpty(address) ? "no address" : address);
            if (!string.IsNullOrEmpty(Store.Data.Adapter)) text += " (" + Store.Data.Adapter + ")";
            if (text.Length > 63) text = text.Substring(0, 63);
            _tray.Text = text;
        }

        void ApplyFromTray(string name)
        {
            var profile = Store.Data.Profiles.FirstOrDefault(p => p.Name == name);
            if (profile == null) return;
            try
            {
                Net.Apply(profile, Store.Data.Adapter);
                _currentProfile = name;
                if (_newMode) ExitNewMode();
                RebuildProfiles(name);
                UpdateTrayMenu();
                UpdateTrayText();
                _tray.ShowBalloonTip(2000, "IP Switcher", "Applied '" + name + "'.", WinForms.ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Could not apply '" + name + "'", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        public void ShowWindow()
        {
            if (!_win.Dispatcher.CheckAccess())
            {
                _win.Dispatcher.BeginInvoke(new Action(ShowWindow));
                return;
            }
            _win.Show();
            _win.Activate();
            _win.Topmost = true;
            _win.Topmost = false;
        }

        void ExitApp()
        {
            _exiting = true;
            _tray.Visible = false;
            _tray.Dispose();
            Application.Current.Shutdown();
        }

        void WindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_exiting) return;
            e.Cancel = true;
            _win.Hide();
        }
    }
}
