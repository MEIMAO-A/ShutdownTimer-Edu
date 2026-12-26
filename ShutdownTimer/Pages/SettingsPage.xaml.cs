using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media.Imaging;
using ShutdownTimer.Services;
using Windows.Storage.Pickers;

namespace ShutdownTimer.Pages
{
    public sealed partial class SettingsPage : Page
    {
        private bool _isLoading = false;

        public SettingsPage()
        {
            this.InitializeComponent();
            ShutdownTimer.Services.Localizer.ApplyOnLoaded(Content as Microsoft.UI.Xaml.FrameworkElement);
            LoadSettings();
        }

        private void LoadSettings()
        {
            _isLoading = true;
            try
            {
                var c = AppConfig.Load();

                // 用户信息
                LoadUserInfo(c);

                // 其它设置
                if (AlphaSlider != null) AlphaSlider.Value = c.WindowAlpha;
                if (AlphaValueText != null) AlphaValueText.Text = c.WindowAlpha.ToString();
                if (BackgroundSwitch != null) BackgroundSwitch.IsOn = c.ShowBackgroundImage;

                UpdatePathText(c.BackgroundImagePath);
                UpdatePreview(c.BackgroundImagePath);

                if (TraySwitch != null) TraySwitch.IsOn = c.ShowInTray;
                if (UserCardSwitch != null) UserCardSwitch.IsOn = c.ShowUserCard;
                if (SilentUpdateSwitch != null) SilentUpdateSwitch.IsOn = c.SilentUpdate;

                LoadDefaultPageBox(c.DefaultPage);
                LoadLanguageBox(c.Language);

                // 本地化标题 / 语言标签
                PageTitleText.Text = Loc.T("设置");
                LanguageTitle.Text = Loc.T("语言");
                LanguageDesc.Text = Loc.T("选择界面显示语言");

                // ★ 危险选项锁定状态
                if (LockShutdownSwitch != null) LockShutdownSwitch.IsOn = c.LockShutdown;
                if (LockTrayIconSwitch != null) LockTrayIconSwitch.IsOn = c.LockTrayIcon;
                if (LockUserInfoSwitch != null) LockUserInfoSwitch.IsOn = c.LockUserInfo;
                if (LockWindowOpacitySwitch != null) LockWindowOpacitySwitch.IsOn = c.LockWindowOpacity;
                if (LockBackgroundImageSwitch != null) LockBackgroundImageSwitch.IsOn = c.LockBackgroundImage;
                if (LockTutorialsSwitch != null) LockTutorialsSwitch.IsOn = c.LockTutorials;

                // ★ 应用锁定效果到本页控件
                ApplyLockState(c);
            }
            catch { }
            finally { _isLoading = false; }
        }

        // ==================== 锁定效果 ====================

        /// <summary>
        /// 根据锁定状态禁用本页对应控件
        /// </summary>
        private void ApplyLockState(AppConfig c)
        {
            try
            {
                // 用户信息
                EditNameButton.IsEnabled = !c.LockUserInfo;
                ChangeAvatarButton.IsEnabled = !c.LockUserInfo;
                UserInfoLockHint.Visibility = c.LockUserInfo ? Visibility.Visible : Visibility.Collapsed;

                // 透明度
                AlphaSlider.IsEnabled = !c.LockWindowOpacity;

                // 背景图
                BackgroundSwitch.IsEnabled = !c.LockBackgroundImage;
                ChooseBackgroundButton.IsEnabled = !c.LockBackgroundImage;
                ResetBackgroundButton.IsEnabled = !c.LockBackgroundImage;

                // 教程
                ResetTutorialsButton.IsEnabled = !c.LockTutorials;

                // 托盘
                TraySwitch.IsEnabled = !c.LockTrayIcon;
            }
            catch { }
        }

        // ==================== 用户信息 ====================

        private void LoadUserInfo(AppConfig c)
        {
            try
            {
                string name = string.IsNullOrWhiteSpace(c.UserName)
                    ? (Environment.UserName ?? "时序用户")
                    : c.UserName;
                SettingsUserName.Text = name;

                if (!string.IsNullOrWhiteSpace(c.AvatarPath)
                    && File.Exists(c.AvatarPath))
                {
                    try
                    {
                        var bitmap = new BitmapImage(new Uri(c.AvatarPath));
                        SettingsAvatar.Source = bitmap;
                        SettingsAvatar.Visibility = Visibility.Visible;
                        SettingsAvatarPlaceholder.Visibility = Visibility.Collapsed;
                    }
                    catch
                    {
                        SettingsAvatar.Visibility = Visibility.Collapsed;
                        SettingsAvatarPlaceholder.Visibility = Visibility.Visible;
                    }
                }
                else
                {
                    SettingsAvatar.Visibility = Visibility.Collapsed;
                    SettingsAvatarPlaceholder.Visibility = Visibility.Visible;
                }
            }
            catch { }
        }

        private async void EditName_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var c = AppConfig.Load();
                if (c.LockUserInfo) return;  // 双重保险

                var textBox = new TextBox
                {
                    Text = c.UserName ?? "",
                    PlaceholderText = Loc.T("请输入新的用户名（1-20 字）"),
                    MaxLength = 20,
                    SelectionStart = (c.UserName ?? "").Length
                };

                var dialog = new ContentDialog
                {
                    Title = Loc.T("编辑用户名"),
                    Content = textBox,
                    PrimaryButtonText = Loc.T("保存"),
                    CloseButtonText = Loc.T("取消"),
                    DefaultButton = ContentDialogButton.Primary,
                    XamlRoot = this.XamlRoot
                };

                var result = await dialog.ShowAsync();
                if (result != ContentDialogResult.Primary) return;

                string newName = textBox.Text.Trim();
                if (string.IsNullOrEmpty(newName))
                {
                    var errDialog = new ContentDialog
                    {
                        Title = Loc.T("用户名不能为空"),
                        Content = Loc.T("请重新输入用户名。"),
                        CloseButtonText = Loc.T("确定"),
                        XamlRoot = this.XamlRoot
                    };
                    await errDialog.ShowAsync();
                    return;
                }

                c = AppConfig.Load();
                c.UserName = newName;
                c.Save();

                SettingsUserName.Text = newName;
                MainWindow.MainWindowInstance?.RefreshUserInfo();
            }
            catch { }
        }

        private async void ChangeAvatar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var c = AppConfig.Load();
                if (c.LockUserInfo) return;

                var picker = new FileOpenPicker();
                picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
                picker.FileTypeFilter.Add(".png");
                picker.FileTypeFilter.Add(".jpg");
                picker.FileTypeFilter.Add(".jpeg");
                picker.FileTypeFilter.Add(".bmp");
                picker.FileTypeFilter.Add(".gif");

                var hwnd = WinRT.Interop.WindowNative
                    .GetWindowHandle(MainWindow.MainWindowInstance);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

                var file = await picker.PickSingleFileAsync();
                if (file == null) return;

                string savedPath = SaveAvatarToConfigDir(file.Path);

                c = AppConfig.Load();
                c.AvatarPath = savedPath;
                c.Save();

                LoadUserInfo(c);
                MainWindow.MainWindowInstance?.RefreshUserInfo();
            }
            catch { }
        }

        private static string SaveAvatarToConfigDir(string srcPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(srcPath) || !File.Exists(srcPath))
                    return srcPath;

                string configDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Chronos");
                Directory.CreateDirectory(configDir);

                string ext = Path.GetExtension(srcPath);
                if (string.IsNullOrEmpty(ext)) ext = ".png";

                string dst = Path.Combine(configDir, "avatar" + ext);

                if (string.Equals(Path.GetFullPath(srcPath),
                                  Path.GetFullPath(dst),
                                  StringComparison.OrdinalIgnoreCase))
                    return dst;

                File.Copy(srcPath, dst, overwrite: true);
                return dst;
            }
            catch
            {
                return srcPath;
            }
        }

        // ==================== 透明度 ====================

        private void AlphaSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (_isLoading) return;
            if (AlphaValueText == null) return;

            try
            {
                int alpha = (int)e.NewValue;
                AlphaValueText.Text = alpha.ToString();

                var c = AppConfig.Load();
                c.WindowAlpha = alpha;
                c.Save();

                if (!c.ShowBackgroundImage)
                    MainWindow.MainWindowInstance?.ApplyShowBackgroundImage(false);
            }
            catch { }
        }

        // ==================== 背景图 ====================

        private void BackgroundSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            if (BackgroundSwitch == null) return;
            if (MainWindow.MainWindowInstance == null) return;

            try
            {
                bool show = BackgroundSwitch.IsOn;
                MainWindow.MainWindowInstance.ApplyShowBackgroundImage(show);

                var c = AppConfig.Load();
                c.ShowBackgroundImage = show;
                c.Save();
            }
            catch { }
        }

        private async void ChooseBackground_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var c = AppConfig.Load();
                if (c.LockBackgroundImage) return;

                var picker = new FileOpenPicker();
                picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
                picker.FileTypeFilter.Add(".png");
                picker.FileTypeFilter.Add(".jpg");
                picker.FileTypeFilter.Add(".jpeg");
                picker.FileTypeFilter.Add(".bmp");

                var hwnd = WinRT.Interop.WindowNative
                    .GetWindowHandle(MainWindow.MainWindowInstance);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

                var file = await picker.PickSingleFileAsync();
                if (file == null) return;

                MainWindow.MainWindowInstance?.ApplyBackgroundImage(file.Path);
                UpdatePathText(file.Path);
                UpdatePreview(file.Path);

                c = AppConfig.Load();
                c.BackgroundImagePath = file.Path;
                c.Save();
            }
            catch { }
        }

        private void ResetBackground_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var c = AppConfig.Load();
                if (c.LockBackgroundImage) return;

                MainWindow.MainWindowInstance?.ApplyBackgroundImage("");
                UpdatePathText("");
                UpdatePreview("");

                c = AppConfig.Load();
                c.BackgroundImagePath = "";
                c.Save();
            }
            catch { }
        }

        private void UpdatePathText(string path)
        {
            if (BackgroundPathText == null) return;
            BackgroundPathText.Text =
                (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                    ? path
                    : $"默认：{AppConfig.GetDefaultBackgroundPath()}";
        }

        private void UpdatePreview(string path)
        {
            if (PreviewImage == null) return;

            try
            {
                string? p = null;
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) p = path;
                else
                {
                    var def = AppConfig.GetDefaultBackgroundPath();
                    if (File.Exists(def)) p = def;
                }

                if (p == null) { PreviewImage.Source = null; return; }
                PreviewImage.Source = new BitmapImage(new Uri(p));
            }
            catch { PreviewImage.Source = null; }
        }

        // ==================== 教程 ====================

        private async void ResetTutorials_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var c = AppConfig.Load();
                if (c.LockTutorials) return;

                var dlg = new ContentDialog
                {
                    Title = Loc.T("重看教程"),
                    Content = Loc.T("重置后，下次进入每个页面时会重新显示使用教程。"),
                    PrimaryButtonText = Loc.T("重置"),
                    CloseButtonText = Loc.T("取消"),
                    XamlRoot = this.XamlRoot
                };
                if (await dlg.ShowAsync() != ContentDialogResult.Primary) return;
                TutorialService.ResetAll();
            }
            catch { }
        }

        // ==================== 托盘 ====================

        private void TraySwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            if (TraySwitch == null) return;

            try
            {
                var c = AppConfig.Load();
                if (c.LockTrayIcon)
                {
                    // 被锁定 → 恢复原值
                    _isLoading = true;
                    TraySwitch.IsOn = c.ShowInTray;
                    _isLoading = false;
                    return;
                }

                c.ShowInTray = TraySwitch.IsOn;
                c.Save();
            }
            catch { }
        }

        // ==================== 用户卡片 / 静默更新 ====================

        private void UserCardSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            try
            {
                var c = AppConfig.Load();
                c.ShowUserCard = UserCardSwitch.IsOn;
                c.Save();

                global::ShutdownTimer.MainWindow.MainWindowInstance?.ApplyShowUserCard(UserCardSwitch.IsOn);
            }
            catch { }
        }

        private void SilentUpdateSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            try
            {
                var c = AppConfig.Load();
                c.SilentUpdate = SilentUpdateSwitch.IsOn;
                c.Save();

                // 静默更新依赖开机自启动（/silent）后的后台检查：开启静默更新时自动开启开机自启动
                if (SilentUpdateSwitch.IsOn && !StartupManager.IsEnabled())
                    StartupManager.Enable();
            }
            catch { }
        }

        // ==================== 默认启动页 ====================

        private static readonly (string tag, string name)[] PageOptions =
        {
            ("home", "主页"),
            ("general", "定时关机"),
            ("startup", "启动项"),
            ("apps", "应用"),
            ("sysstatus", "系统状态"),
            ("cleanup", "清理优化"),
            ("network", "网络连接"),
            ("monitoring", "系统监控"),
            ("tools", "常用工具"),
            ("security", "安全隐私"),
            ("automation", "自动化"),
            ("appearance", "外观体验"),
            ("update", "检查更新"),
            ("about", "关于")
        };

        private void LoadDefaultPageBox(string currentTag)
        {
            if (DefaultPageBox == null) return;

            DefaultPageBox.Items.Clear();
            foreach (var (tag, name) in PageOptions)
            {
                DefaultPageBox.Items.Add(new ComboBoxItem { Content = Loc.T(name), Tag = tag });
            }

            DefaultPageBox.SelectedIndex = 0;
            for (int i = 0; i < PageOptions.Length; i++)
            {
                if (PageOptions[i].tag == currentTag)
                {
                    DefaultPageBox.SelectedIndex = i;
                    break;
                }
            }
        }

        private void DefaultPageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoading) return;
            if (DefaultPageBox.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                var c = AppConfig.Load();
                c.DefaultPage = tag;
                c.Save();
            }
        }

        // ==================== 语言 ====================

        private void LoadLanguageBox(string currentLang)
        {
            if (LanguageBox == null) return;

            LanguageBox.Items.Clear();
            foreach (var code in Loc.Languages)
            {
                LanguageBox.Items.Add(new ComboBoxItem { Content = Loc.LanguageName(code), Tag = code });
            }

            LanguageBox.SelectedIndex = 0;
            for (int i = 0; i < Loc.Languages.Length; i++)
            {
                if (Loc.Languages[i] == currentLang)
                {
                    LanguageBox.SelectedIndex = i;
                    break;
                }
            }
        }

        private void LanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoading) return;
            if (LanguageBox.SelectedItem is ComboBoxItem item && item.Tag is string code)
            {
                var c = AppConfig.Load();
                c.Language = code;
                c.Save();

                MainWindow.MainWindowInstance?.RefreshLanguage();
            }
        }

        // ==================== ★ 危险选项（锁定开关）====================

        private void LockShutdown_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            try
            {
                var c = AppConfig.Load();
                c.LockShutdown = LockShutdownSwitch.IsOn;
                c.Save();
            }
            catch { }
        }

        private void LockTrayIcon_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            try
            {
                var c = AppConfig.Load();
                c.LockTrayIcon = LockTrayIconSwitch.IsOn;
                c.Save();

                // 立即应用锁定效果到本页托盘开关
                TraySwitch.IsEnabled = !c.LockTrayIcon;
            }
            catch { }
        }

        private void LockUserInfo_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            try
            {
                var c = AppConfig.Load();
                c.LockUserInfo = LockUserInfoSwitch.IsOn;
                c.Save();

                EditNameButton.IsEnabled = !c.LockUserInfo;
                ChangeAvatarButton.IsEnabled = !c.LockUserInfo;
                UserInfoLockHint.Visibility = c.LockUserInfo ? Visibility.Visible : Visibility.Collapsed;
            }
            catch { }
        }

        private void LockWindowOpacity_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            try
            {
                var c = AppConfig.Load();
                c.LockWindowOpacity = LockWindowOpacitySwitch.IsOn;
                c.Save();
                AlphaSlider.IsEnabled = !c.LockWindowOpacity;
            }
            catch { }
        }

        private void LockBackgroundImage_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            try
            {
                var c = AppConfig.Load();
                c.LockBackgroundImage = LockBackgroundImageSwitch.IsOn;
                c.Save();

                BackgroundSwitch.IsEnabled = !c.LockBackgroundImage;
                ChooseBackgroundButton.IsEnabled = !c.LockBackgroundImage;
                ResetBackgroundButton.IsEnabled = !c.LockBackgroundImage;
            }
            catch { }
        }

        private void LockTutorials_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            try
            {
                var c = AppConfig.Load();
                c.LockTutorials = LockTutorialsSwitch.IsOn;
                c.Save();
                ResetTutorialsButton.IsEnabled = !c.LockTutorials;
            }
            catch { }
        }

        // ==================== 配置导出 / 导入 / 诊断日志 ====================

        private async Task ShowInfoAsync(string message)
        {
            try
            {
                var dialog = new ContentDialog
                {
                    XamlRoot = this.XamlRoot,
                    Title = Loc.T("提示"),
                    Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                    CloseButtonText = Loc.T("确定")
                };
                await dialog.ShowAsync();
            }
            catch { }
        }

        private async void ExportSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var picker = new FileSavePicker();
                picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
                picker.SuggestedFileName = "ShutdownTimer-settings";
                picker.FileTypeChoices.Add("JSON", new List<string> { ".json" });
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(MainWindow.MainWindowInstance);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
                var file = await picker.PickSaveFileAsync();
                if (file is null) return;

                var cfg = AppConfig.Load();
                string json = System.Text.Json.JsonSerializer.Serialize(cfg,
                    new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                await Windows.Storage.FileIO.WriteTextAsync(file, json);
                await ShowInfoAsync(Loc.T("已导出设置：") + "\n" + file.Path);
            }
            catch (Exception ex) { await ShowInfoAsync(Loc.T("导出设置失败：") + ex.Message); }
        }

        private async void ImportSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var picker = new FileOpenPicker();
                picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
                picker.FileTypeFilter.Add(".json");
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(MainWindow.MainWindowInstance);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
                var file = await picker.PickSingleFileAsync();
                if (file is null) return;

                string json = await Windows.Storage.FileIO.ReadTextAsync(file);
                var cfg = System.Text.Json.JsonSerializer.Deserialize<AppConfig>(json);
                if (cfg is null) { await ShowInfoAsync(Loc.T("导入设置失败：文件格式不正确。")); return; }
                cfg.Save();
                await ShowInfoAsync(Loc.T("设置已导入，请重启程序使其生效。"));
            }
            catch (Exception ex) { await ShowInfoAsync(Loc.T("导入设置失败：") + ex.Message); }
        }

        private async void ExportDiagnostics_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string zip = Path.Combine(desktop,
                    "ShutdownTimer-diagnostics-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");

                var files = new List<string>();
                try { if (File.Exists(FolderGuard.Core.Log.FilePath)) files.Add(FolderGuard.Core.Log.FilePath); } catch { }
                try { if (File.Exists(FolderGuard.Core.AuditLog.FilePath)) files.Add(FolderGuard.Core.AuditLog.FilePath); } catch { }
                try { files.AddRange(Directory.GetFiles(desktop, "ShutdownTimer_*crash*.log")); } catch { }
                try { if (File.Exists(AppConfig.GetConfigPath())) files.Add(AppConfig.GetConfigPath()); } catch { }

                var list = files.Where(File.Exists).Distinct().ToList();
                if (list.Count == 0) { await ShowInfoAsync(Loc.T("没有可导出的诊断日志。")); return; }

                using (var zipStream = new FileStream(zip, FileMode.Create))
                using (var archive = new System.IO.Compression.ZipArchive(zipStream, System.IO.Compression.ZipArchiveMode.Create))
                {
                    foreach (var f in list)
                    {
                        try
                        {
                            string entryName = Path.GetFileName(f);
                            System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(archive, f, entryName);
                        }
                        catch { }
                    }
                }
                await ShowInfoAsync(Loc.T("诊断日志已导出：") + "\n" + zip);
            }
            catch (Exception ex) { await ShowInfoAsync(Loc.T("导出诊断日志失败：") + ex.Message); }
        }
    }
}