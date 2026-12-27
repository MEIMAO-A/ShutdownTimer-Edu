using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using ShutdownTimer.Services;
using Windows.Devices.Enumeration;
using Windows.Graphics.Imaging;
using Windows.Media;
using Windows.Media.Capture;

namespace ShutdownTimer.Pages
{
    /// <summary>
    /// 摄像头页：枚举可用摄像头、选择要查看的摄像头并实时预览。
    /// 预览使用 MediaCapture.GetPreviewFrameAsync() → SoftwareBitmap → SoftwareBitmapSource（WinUI 3 无 CaptureElement）。
    /// </summary>
    public sealed partial class CameraPage : Page
    {
        private readonly List<DeviceInformation> _cameras = new();
        private MediaCapture? _capture;
        private SoftwareBitmapSource? _bitmapSource;
        private SoftwareBitmap? _lastFrame;
        private CancellationTokenSource? _previewCts;
        private bool _loading;
        private Microsoft.UI.Dispatching.DispatcherQueueTimer? _captureTimer;
        private bool _motionEnabled;
        private byte[]? _motionPrevGrid;
        private DateTime _motionLastEval = DateTime.MinValue;
        private DateTime _motionLastSaved = DateTime.MinValue;

        public CameraPage()
        {
            this.InitializeComponent();
            Localizer.ApplyOnLoaded(Content as FrameworkElement);
            Loaded += CameraPage_Loaded;
            Unloaded += CameraPage_Unloaded;
        }

        private async void CameraPage_Loaded(object sender, RoutedEventArgs e) => await RefreshCamerasAsync();

        private void CameraPage_Unloaded(object sender, RoutedEventArgs e) => StopPreview();

        private async Task RefreshCamerasAsync()
        {
            _loading = true;
            try
            {
                CameraStatusText.Text = Loc.T("正在查找摄像头…");
                var devices = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
                _cameras.Clear();
                _cameras.AddRange(devices);
                CameraBox.Items.Clear();
                foreach (var d in _cameras)
                    CameraBox.Items.Add(string.IsNullOrWhiteSpace(d.Name) ? Loc.T("摄像头") : d.Name);

                if (_cameras.Count > 0)
                {
                    CameraBox.SelectedIndex = 0;
                    CameraStatusText.Text = string.Format(Loc.T("找到 {0} 个摄像头。"), _cameras.Count);
                }
                else
                {
                    CameraStatusText.Text = Loc.T("未找到摄像头设备。请检查摄像头是否连接、被禁用，以及 Windows 隐私设置是否允许访问摄像头。");
                }
            }
            catch (Exception ex)
            {
                CameraStatusText.Text = Loc.T("查找摄像头失败：") + ex.Message;
            }
            finally
            {
                _loading = false;
            }
        }

        private async void RefreshCameras_Click(object sender, RoutedEventArgs e)
        {
            StopPreview();
            await RefreshCamerasAsync();
        }

        private DeviceInformation? SelectedCamera =>
            CameraBox.SelectedIndex >= 0 && CameraBox.SelectedIndex < _cameras.Count
                ? _cameras[CameraBox.SelectedIndex] : null;

        private async void StartCamera_Click(object sender, RoutedEventArgs e) => await StartPreviewAsync();

        private void StopCamera_Click(object sender, RoutedEventArgs e)
        {
            StopPreview();
            CameraStatusText.Text = Loc.T("预览已停止。");
        }

        private async void CameraBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (_capture != null) await StartPreviewAsync();
        }

        private async Task StartPreviewAsync()
        {
            DeviceInformation? camera = SelectedCamera;
            if (camera == null)
            {
                CameraStatusText.Text = Loc.T("请先选择一个摄像头。");
                return;
            }

            StopPreview();
            try
            {
                CameraStatusText.Text = string.Format(Loc.T("正在启动摄像头：{0}…"), camera.Name);
                var capture = new MediaCapture();
                var settings = new MediaCaptureInitializationSettings
                {
                    VideoDeviceId = camera.Id,
                    StreamingCaptureMode = StreamingCaptureMode.Video,
                    MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                    SharingMode = MediaCaptureSharingMode.SharedReadOnly
                };
                await capture.InitializeAsync(settings);
                _capture = capture;

                _bitmapSource = new SoftwareBitmapSource();
                PreviewImage.Source = _bitmapSource;
                PreviewPlaceholder.Visibility = Visibility.Collapsed;

                _previewCts = new CancellationTokenSource();
                _ = PreviewLoopAsync(capture, _bitmapSource, _previewCts.Token);

                CameraStatusText.Text = string.Format(Loc.T("正在预览：{0}"), camera.Name);
            }
            catch (Exception ex)
            {
                CameraStatusText.Text = Loc.T("启动摄像头失败：") + ex.Message +
                    "\n" + Loc.T("请检查 Windows 设置 → 隐私和安全性 → 摄像头，确认已允许桌面应用访问摄像头。");
                try { _capture?.Dispose(); } catch { }
                _capture = null;
            }
        }

        /// <summary>预览循环：取预览帧 → 转 BGRA8 → 更新 SoftwareBitmapSource。</summary>
        private async Task PreviewLoopAsync(MediaCapture capture, SoftwareBitmapSource source, CancellationToken ct)
        {
            int consecutiveErrors = 0;
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using (VideoFrame frame = await capture.GetPreviewFrameAsync())
                    {
                        SoftwareBitmap? bmp = frame?.SoftwareBitmap;
                        if (bmp != null)
                        {
                            bool convert = bmp.BitmapPixelFormat != BitmapPixelFormat.Bgra8 ||
                                           bmp.BitmapAlphaMode != BitmapAlphaMode.Premultiplied;
                            SoftwareBitmap display = convert
                                ? SoftwareBitmap.Convert(bmp, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied)
                                : bmp;
                            try
                            {
                                await source.SetBitmapAsync(display);
                                try { _lastFrame?.Dispose(); _lastFrame = SoftwareBitmap.Copy(display); } catch { }
                                try { EvaluateMotion(display); } catch { }
                            }
                            finally
                            {
                                if (convert) display.Dispose();
                            }
                            consecutiveErrors = 0;
                        }
                    }
                }
                catch (OperationCanceledException) { break; }
                catch (Exception)
                {
                    consecutiveErrors++;
                    if (consecutiveErrors >= 30) break;
                    await Task.Delay(50);
                }
                try { await Task.Delay(15, ct); } catch { break; }
            }
        }

        private async void Snapshot_Click(object sender, RoutedEventArgs e) => await SaveFrameAsync(true);

        private async Task SaveFrameAsync(bool notify)
        {
            if (_lastFrame == null)
            {
                if (notify) CameraStatusText.Text = Loc.T("请先开始预览再保存快照。");
                return;
            }
            SoftwareBitmap? frame = null;
            try { frame = SoftwareBitmap.Copy(_lastFrame); } catch { }
            if (frame == null) return;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ShutdownTimer");
                Directory.CreateDirectory(dir);
                string stamp = DateTime.Now.ToString(notify ? "yyyyMMdd_HHmmss" : "yyyyMMdd_HHmmss_fff");
                string path = Path.Combine(dir, "Camera_" + stamp + ".png");
                using (var ms = new Windows.Storage.Streams.InMemoryRandomAccessStream())
                {
                    var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, ms);
                    encoder.SetSoftwareBitmap(frame);
                    await encoder.FlushAsync();
                    ms.Seek(0);
                    var bytes = new byte[(int)ms.Size];
                    using (var dr = new Windows.Storage.Streams.DataReader(ms.GetInputStreamAt(0)))
                    {
                        await dr.LoadAsync((uint)ms.Size);
                        dr.ReadBytes(bytes);
                    }
                    File.WriteAllBytes(path, bytes);
                }
                CameraStatusText.Text = Loc.T("快照已保存：") + path;
                if (notify) NotificationService.Show(Loc.T("快照已保存"), path);
                else TimedCaptureStatusText.Text = Loc.T("已保存：") + path;
            }
            catch (Exception ex) { CameraStatusText.Text = Loc.T("保存快照失败：") + ex.Message; }
            finally { frame.Dispose(); }
        }

        // ==================== 定时抓拍 ====================

        private void TimedCaptureSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (TimedCaptureSwitch.IsOn) StartTimedCapture();
            else StopTimedCapture();
        }

        private void IntervalBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
        {
            if (TimedCaptureSwitch.IsOn) StartTimedCapture();
        }

        private void StartTimedCapture()
        {
            if (_lastFrame == null)
            {
                TimedCaptureSwitch.IsOn = false;
                TimedCaptureStatusText.Text = Loc.T("请先开始预览再开启定时抓拍。");
                return;
            }
            double v = IntervalBox.Value;
            int sec = double.IsNaN(v) ? 30 : (int)Math.Round(v);
            sec = Math.Clamp(sec, 5, 3600);
            try { _captureTimer?.Stop(); } catch { }
            _captureTimer = DispatcherQueue.CreateTimer();
            _captureTimer.Interval = TimeSpan.FromSeconds(sec);
            _captureTimer.IsRepeating = true;
            _captureTimer.Tick += async (_, _) => await SaveFrameAsync(false);
            _captureTimer.Start();
            TimedCaptureStatusText.Text = string.Format(Loc.T("定时抓拍已开启：每 {0} 秒保存一张。"), sec);
        }

        private void StopTimedCapture()
        {
            try { _captureTimer?.Stop(); } catch { }
            _captureTimer = null;
            if (TimedCaptureStatusText != null) TimedCaptureStatusText.Text = Loc.T("定时抓拍已关闭。");
        }

        // ==================== 运动检测抓拍 ====================

        private const int MotionGridW = 32;
        private const int MotionGridH = 18;
        private const double MotionThreshold = 10.0;

        private void MotionCaptureSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            _motionEnabled = MotionCaptureSwitch.IsOn;
            _motionPrevGrid = null;
            MotionStatusText.Text = _motionEnabled
                ? Loc.T("运动抓拍已开启：画面变化超过阈值时保存快照（至少间隔 3 秒）。")
                : Loc.T("运动抓拍已关闭。");
        }

        /// <summary>把当前帧缩成 32×18 的亮度网格，与上一帧比较；平均差超过阈值 → 保存快照。</summary>
        private void EvaluateMotion(SoftwareBitmap bmp)
        {
            if (!_motionEnabled) return;
            var now = DateTime.Now;
            if ((now - _motionLastEval).TotalMilliseconds < 500) return;
            _motionLastEval = now;

            int w = bmp.PixelWidth, h = bmp.PixelHeight;
            if (w <= 0 || h <= 0) return;
            byte[] buf = new byte[w * h * 4];
            bmp.CopyToBuffer(buf.AsBuffer());

            var grid = new byte[MotionGridW * MotionGridH];
            for (int gy = 0; gy < MotionGridH; gy++)
            {
                int y = (int)((gy + 0.5) * h / MotionGridH);
                for (int gx = 0; gx < MotionGridW; gx++)
                {
                    int x = (int)((gx + 0.5) * w / MotionGridW);
                    int o = (y * w + x) * 4;
                    int lum = (buf[o] * 114 + buf[o + 1] * 587 + buf[o + 2] * 299) / 1000;
                    grid[gy * MotionGridW + gx] = (byte)lum;
                }
            }

            if (_motionPrevGrid != null)
            {
                double sum = 0;
                for (int i = 0; i < grid.Length; i++) sum += Math.Abs(grid[i] - _motionPrevGrid[i]);
                double diff = sum / grid.Length;
                if (diff >= MotionThreshold && (now - _motionLastSaved).TotalSeconds >= 3)
                {
                    _motionLastSaved = now;
                    MotionStatusText.Text = Loc.T("检测到画面变化，已保存快照。") + " (Δ" + diff.ToString("F1") + ")";
                    _ = SaveFrameAsync(false);
                }
            }
            _motionPrevGrid = grid;
        }

        private void StopPreview()
        {
            StopTimedCapture();
            try { if (TimedCaptureSwitch != null && TimedCaptureSwitch.IsOn) TimedCaptureSwitch.IsOn = false; } catch { }
            _motionPrevGrid = null;
            try { if (MotionCaptureSwitch != null && MotionCaptureSwitch.IsOn) MotionCaptureSwitch.IsOn = false; } catch { }
            try { _previewCts?.Cancel(); } catch { }
            try { _previewCts?.Dispose(); } catch { }
            _previewCts = null;

            if (_capture != null)
            {
                try { _capture.Dispose(); } catch { }
                _capture = null;
            }

            try { PreviewImage.Source = null; } catch { }
            try { _lastFrame?.Dispose(); } catch { }
            _lastFrame = null;
            _bitmapSource = null;
            PreviewPlaceholder.Visibility = Visibility.Visible;
        }
    }
}
